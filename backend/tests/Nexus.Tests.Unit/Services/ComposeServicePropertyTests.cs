// Nexus.Tests.Unit/Services/ComposeServicePropertyTests.cs
// ComposeService 属性测试

using FsCheck;
using FsCheck.Fluent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Docker;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// ComposeService 属性测试
/// 使用 FsCheck 进行属性测试
/// </summary>
public class ComposeServicePropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 有效的项目名称列表
    /// </summary>
    private static readonly string[] ValidProjectNames = 
        ["web-app", "api-service", "database", "cache", "worker"];

    /// <summary>
    /// 有效的项目描述列表
    /// </summary>
    private static readonly string?[] ValidDescriptions = 
        ["Web 应用", "API 服务", "数据库服务", "缓存服务", null];

    /// <summary>
    /// 有效的 Compose 文件内容列表
    /// </summary>
    private static readonly string[] ValidComposeContents =
    [
        "services:\n  web:\n    image: nginx:latest",
        "services:\n  api:\n    image: node:20",
        "services:\n  db:\n    image: postgres:15",
        "services:\n  cache:\n    image: redis:7",
        "services:\n  worker:\n    image: alpine"
    ];

    public ComposeServicePropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        var envManagerLogger = Substitute.For<ILogger<EnvironmentManager>>();
        _envManager = new EnvironmentManager(new ComposeRepository(_dbContext), envManagerLogger);
        
        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 1: 项目 CRUD round-trip
    /// 创建项目后通过 ID 查询应返回与请求中完全一致的名称、描述和文件内容
    /// Feature: docker-compose-support, Property 1: 项目 CRUD round-trip
    /// Validates: Requirements 1.1, 1.2
    /// </summary>
    [Fact]
    public void CreateProject_ThenGet_ShouldReturnSameData()
    {
        // 构建生成器 - 使用嵌套 Zip 代替 Zip3
        var nameGen = Gen.Elements(ValidProjectNames);
        var descGen = Gen.Elements(ValidDescriptions);
        var contentGen = Gen.Elements(ValidComposeContents);
        var requestGen = Gen.Zip(Gen.Zip(nameGen, descGen), contentGen)
            .Select(t => (Name: t.Item1.Item1, Description: t.Item1.Item2, Content: t.Item2));
        var requestArb = Arb.From(requestGen);

        var property = Prop.ForAll(requestArb, tuple =>
        {
            var request = new CreateComposeProjectRequest(tuple.Name, tuple.Description, tuple.Content);

            // 创建项目
            var created = _service.CreateProjectAsync(request).GetAwaiter().GetResult();
            
            // 查询项目
            var retrieved = _service.GetProjectAsync(created.Id).GetAwaiter().GetResult();
            
            // 验证数据一致性
            if (retrieved == null)
                return Prop.Label(false, "查询返回 null");
            
            // 内容应该一致
            var contentMatch = retrieved.ComposeContent == request.ComposeContent;
            var descriptionMatch = retrieved.Description == request.Description;
            
            return Prop.Label(
                contentMatch && descriptionMatch,
                $"内容匹配={contentMatch}, 描述匹配={descriptionMatch}");
        });

        Check.One(nameof(CreateProject_ThenGet_ShouldReturnSameData), PbtConfig, property);
    }

    /// <summary>
    /// Property 1: 更新项目后查询应返回更新后的内容
    /// Feature: docker-compose-support, Property 1: 项目 CRUD round-trip
    /// Validates: Requirements 1.1, 1.2
    /// </summary>
    [Fact]
    public void UpdateProject_ThenGet_ShouldReturnUpdatedData()
    {
        // 构建创建请求生成器 - 使用嵌套 Zip
        var createNameGen = Gen.Elements(ValidProjectNames);
        var createDescGen = Gen.Elements(ValidDescriptions);
        var createContentGen = Gen.Elements(ValidComposeContents);
        var createGen = Gen.Zip(Gen.Zip(createNameGen, createDescGen), createContentGen)
            .Select(t => (Name: t.Item1.Item1, Desc: t.Item1.Item2, Content: t.Item2));
        
        // 构建更新请求生成器
        var updateDescGen = Gen.Elements(new[] { "更新后的描述", "新描述", null });
        var updateContentGen = Gen.Elements(new[] 
        { 
            "services:\n  updated:\n    image: nginx:alpine",
            "services:\n  new:\n    image: node:22",
            null 
        });
        var updateGen = Gen.Zip(updateDescGen, updateContentGen);

        var pairGen = Gen.Zip(createGen, updateGen);
        var pairArb = Arb.From(pairGen);

        var property = Prop.ForAll(pairArb, pair =>
        {
            var (create, update) = pair;
            
            var createRequest = new CreateComposeProjectRequest(create.Name, create.Desc, create.Content);
            var updateRequest = new UpdateComposeProjectRequest(null, update.Item1, update.Item2);

            // 创建项目
            var created = _service.CreateProjectAsync(createRequest).GetAwaiter().GetResult();
            var originalUpdatedAt = created.UpdatedAt;
            
            // 等待一小段时间确保时间戳不同
            Thread.Sleep(10);
            
            // 更新项目
            var updated = _service.UpdateProjectAsync(created.Id, updateRequest).GetAwaiter().GetResult();
            
            // 查询项目
            var retrieved = _service.GetProjectAsync(created.Id).GetAwaiter().GetResult();
            
            if (retrieved == null)
                return Prop.Label(false, "查询返回 null");
            
            // 验证更新后的内容
            var contentMatch = updateRequest.ComposeContent == null || 
                               retrieved.ComposeContent == updateRequest.ComposeContent;
            var descriptionMatch = updateRequest.Description == null || 
                                   retrieved.Description == updateRequest.Description;
            var timeUpdated = updated.UpdatedAt >= originalUpdatedAt;
            
            return Prop.Label(
                contentMatch && descriptionMatch && timeUpdated,
                $"内容匹配={contentMatch}, 描述匹配={descriptionMatch}, 时间更新={timeUpdated}");
        });

        Check.One(nameof(UpdateProject_ThenGet_ShouldReturnUpdatedData), PbtConfig, property);
    }
}

/// <summary>
/// Property 2: 删除运行中项目应被拒绝
/// Feature: docker-compose-support, Property 2: 删除运行中项目应被拒绝
/// Validates: Requirements 1.4
/// </summary>
public class ComposeServiceDeleteRunningPropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    public ComposeServiceDeleteRunningPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        var envManagerLogger = Substitute.For<ILogger<EnvironmentManager>>();
        _envManager = new EnvironmentManager(new ComposeRepository(_dbContext), envManagerLogger);
        
        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 2: 删除运行中项目应被拒绝
    /// 状态为 "running" 或 "partial" 的项目，删除操作应返回 Success=false
    /// Feature: docker-compose-support, Property 2: 删除运行中项目应被拒绝
    /// Validates: Requirements 1.4
    /// </summary>
    [Fact]
    public void DeleteRunningProject_ShouldBeRejected()
    {
        var statusArb = Arb.From(Gen.Elements("running", "partial"));

        var property = Prop.ForAll(statusArb, status =>
        {
            // 创建一个运行中的项目
            var project = new ComposeProject
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"running-project-{Guid.NewGuid():N}"[..30],
                ComposeContent = "services:\n  web:\n    image: nginx",
                Status = status,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 尝试删除
            var result = _service.DeleteProjectAsync(project.Id).GetAwaiter().GetResult();

            // 验证删除被拒绝
            var deleteRejected = !result.Success;
            
            // 验证项目仍然存在
            var projectStillExists = _dbContext.ComposeProjects.Any(p => p.Id == project.Id);

            return Prop.Label(
                deleteRejected && projectStillExists,
                $"删除被拒绝={deleteRejected}, 项目仍存在={projectStillExists}");
        });

        Check.One(nameof(DeleteRunningProject_ShouldBeRejected), PbtConfig, property);
    }

    /// <summary>
    /// Property 2: 删除已停止项目应成功
    /// 状态为 "stopped" 的项目，删除操作应返回 Success=true
    /// Feature: docker-compose-support, Property 2: 删除运行中项目应被拒绝
    /// Validates: Requirements 1.4
    /// </summary>
    [Fact]
    public void DeleteStoppedProject_ShouldSucceed()
    {
        var statusArb = Arb.From(Gen.Elements("stopped", "error"));

        var property = Prop.ForAll(statusArb, status =>
        {
            // 创建一个已停止的项目
            var project = new ComposeProject
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"stopped-project-{Guid.NewGuid():N}"[..30],
                ComposeContent = "services:\n  web:\n    image: nginx",
                Status = status,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 尝试删除
            var result = _service.DeleteProjectAsync(project.Id).GetAwaiter().GetResult();

            // 验证删除成功
            var deleteSucceeded = result.Success;
            
            // 验证项目已被删除
            var projectDeleted = !_dbContext.ComposeProjects.Any(p => p.Id == project.Id);

            return Prop.Label(
                deleteSucceeded && projectDeleted,
                $"删除成功={deleteSucceeded}, 项目已删除={projectDeleted}");
        });

        Check.One(nameof(DeleteStoppedProject_ShouldSucceed), PbtConfig, property);
    }
}

/// <summary>
/// Property 3: 自动命名
/// Feature: docker-compose-support, Property 3: 自动命名
/// Validates: Requirements 1.5
/// </summary>
public class ComposeServiceAutoNamingPropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 服务名称列表
    /// </summary>
    private static readonly string[] ServiceNames = 
        ["web", "api", "database", "cache", "worker", "frontend", "backend"];

    public ComposeServiceAutoNamingPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        var envManagerLogger = Substitute.For<ILogger<EnvironmentManager>>();
        _envManager = new EnvironmentManager(new ComposeRepository(_dbContext), envManagerLogger);
        
        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 3: 自动命名
    /// 当创建项目时不指定名称，生成的项目名称应包含 Compose 文件中定义的首个服务名称
    /// Feature: docker-compose-support, Property 3: 自动命名
    /// Validates: Requirements 1.5
    /// </summary>
    [Fact]
    public void CreateProjectWithoutName_ShouldUseFirstServiceName()
    {
        var serviceNameArb = Arb.From(Gen.Elements(ServiceNames));

        var property = Prop.ForAll(serviceNameArb, serviceName =>
        {
            var composeContent = $"services:\n  {serviceName}:\n    image: alpine";
            
            // 创建项目时不指定名称
            var request = new CreateComposeProjectRequest(
                Name: null,
                Description: "自动命名测试",
                ComposeContent: composeContent
            );

            var created = _service.CreateProjectAsync(request).GetAwaiter().GetResult();

            // 验证生成的名称包含首个服务名称（规范化后）
            var normalizedServiceName = ComposeExecutor.NormalizeProjectName(serviceName);
            var nameContainsService = created.Name.Contains(normalizedServiceName, StringComparison.OrdinalIgnoreCase);

            return Prop.Label(
                nameContainsService,
                $"项目名称 '{created.Name}' 应包含服务名称 '{normalizedServiceName}'");
        });

        Check.One(nameof(CreateProjectWithoutName_ShouldUseFirstServiceName), PbtConfig, property);
    }

    /// <summary>
    /// Property 3: 指定名称时应使用指定的名称
    /// Feature: docker-compose-support, Property 3: 自动命名
    /// Validates: Requirements 1.5
    /// </summary>
    [Fact]
    public void CreateProjectWithName_ShouldUseSpecifiedName()
    {
        var projectNames = new[] { "my-project", "test-app", "demo-service", "sample-api", "dev-db" };
        var projectNameArb = Arb.From(Gen.Elements(projectNames));

        var property = Prop.ForAll(projectNameArb, projectName =>
        {
            var composeContent = "services:\n  web:\n    image: nginx";
            
            var request = new CreateComposeProjectRequest(
                Name: projectName,
                Description: "指定名称测试",
                ComposeContent: composeContent
            );

            var created = _service.CreateProjectAsync(request).GetAwaiter().GetResult();

            // 验证使用了指定的名称（规范化后）
            var normalizedName = ComposeExecutor.NormalizeProjectName(projectName);
            var nameMatches = created.Name.StartsWith(normalizedName, StringComparison.OrdinalIgnoreCase);

            return Prop.Label(
                nameMatches,
                $"项目名称 '{created.Name}' 应以 '{normalizedName}' 开头");
        });

        Check.One(nameof(CreateProjectWithName_ShouldUseSpecifiedName), PbtConfig, property);
    }
}

/// <summary>
/// Property 19: 删除清理完整性
/// Feature: docker-compose-support, Property 19: 删除清理完整性
/// Validates: Requirements 1.3
/// </summary>
public class ComposeServiceDeleteCleanupPropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    public ComposeServiceDeleteCleanupPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        var envManagerLogger = Substitute.For<ILogger<EnvironmentManager>>();
        _envManager = new EnvironmentManager(new ComposeRepository(_dbContext), envManagerLogger);
        
        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 19: 删除清理完整性
    /// 删除操作成功后，通过项目 ID 查询项目、环境变量和版本历史应全部返回空结果
    /// Feature: docker-compose-support, Property 19: 删除清理完整性
    /// Validates: Requirements 1.3
    /// </summary>
    [Fact]
    public void DeleteProject_ShouldCleanupAllRelatedData()
    {
        var envCountGen = Gen.Choose(0, 5);
        var versionCountGen = Gen.Choose(0, 5);
        var pairGen = Gen.Zip(envCountGen, versionCountGen);
        var pairArb = Arb.From(pairGen);

        var property = Prop.ForAll(pairArb, pair =>
        {
            var (envCount, versionCount) = pair;
            
            // 创建项目
            var projectId = Guid.NewGuid().ToString();
            var project = new ComposeProject
            {
                Id = projectId,
                Name = $"cleanup-test-{Guid.NewGuid():N}"[..30],
                ComposeContent = "services:\n  web:\n    image: nginx",
                Status = "stopped",
                CurrentVersion = versionCount + 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);

            // 添加环境变量
            for (int i = 0; i < envCount; i++)
            {
                var env = new ComposeEnvironment
                {
                    Id = Guid.NewGuid().ToString(),
                    ProjectId = projectId,
                    Key = $"ENV_VAR_{i}",
                    Value = $"value_{i}",
                    IsSensitive = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _dbContext.ComposeEnvironments.Add(env);
            }

            // 添加版本历史
            for (int i = 0; i < versionCount; i++)
            {
                var version = new ComposeVersion
                {
                    Id = Guid.NewGuid().ToString(),
                    ProjectId = projectId,
                    VersionNumber = i + 1,
                    ComposeContent = "services:\n  web:\n    image: nginx",
                    ChangeSummary = $"版本 {i + 1}",
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.ComposeVersions.Add(version);
            }

            _dbContext.SaveChanges();

            // 执行删除
            var result = _service.DeleteProjectAsync(projectId).GetAwaiter().GetResult();

            if (!result.Success)
                return Prop.Label(false, $"删除失败: {result.Message}");

            // 验证所有关联数据都被清理
            var projectExists = _dbContext.ComposeProjects.Any(p => p.Id == projectId);
            var envExists = _dbContext.ComposeEnvironments.Any(e => e.ProjectId == projectId);
            var versionExists = _dbContext.ComposeVersions.Any(v => v.ProjectId == projectId);

            return Prop.Label(
                !projectExists && !envExists && !versionExists,
                $"项目存在={projectExists}, 环境变量存在={envExists}, 版本存在={versionExists}");
        });

        Check.One(nameof(DeleteProject_ShouldCleanupAllRelatedData), PbtConfig, property);
    }
}


/// <summary>
/// Property 7: 部署后状态更新
/// Feature: docker-compose-support, Property 7: 部署后状态更新
/// Validates: Requirements 3.6
/// </summary>
public class ComposeServiceDeployStatusPropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    public ComposeServiceDeployStatusPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        // 使用 mock 的 EnvironmentManager，因为部署流程需要 CreateSnapshotAsync
        _envManager = Substitute.For<IEnvironmentManager>();
        _envManager.CreateSnapshotAsync(Arg.Any<string>())
            .Returns(Task.FromResult("{}"));
        _envManager.GetEnvironmentVariablesAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IReadOnlyList<ComposeEnvVarDto>>(Array.Empty<ComposeEnvVarDto>()));
        _envManager.GenerateEnvFile(Arg.Any<IReadOnlyList<ComposeEnvVarDto>>())
            .Returns(string.Empty);
        
        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 7: 部署后状态更新
    /// 验证部署完成后 LastDeployedAt 被正确更新，Status 变为 "running"
    /// Feature: docker-compose-support, Property 7: 部署后状态更新
    /// Validates: Requirements 3.6
    /// </summary>
    [Fact]
    public void DeployProject_ShouldUpdateLastDeployedAtAndStatus()
    {
        var composeContents = new[]
        {
            "services:\n  web:\n    image: nginx:latest",
            "services:\n  api:\n    image: node:20",
            "services:\n  db:\n    image: postgres:15",
            "services:\n  cache:\n    image: redis:7",
            "services:\n  worker:\n    image: alpine"
        };
        var contentArb = Arb.From(Gen.Elements(composeContents));

        // 配置 mock：UpAsync 返回成功
        _executor.UpAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<Action<string>?>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ComposeExecutionResult(true, 0, "成功", "", TimeSpan.FromSeconds(1))));

        var property = Prop.ForAll(contentArb, composeContent =>
        {
            // 创建项目
            var project = new ComposeProject
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"deploy-test-{Guid.NewGuid():N}"[..30],
                ComposeContent = composeContent,
                Status = "stopped",
                CurrentVersion = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                LastDeployedAt = null
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            var beforeDeploy = DateTime.UtcNow;

            // 执行部署
            var result = _service.DeployProjectAsync(project.Id).GetAwaiter().GetResult();

            // 重新加载项目
            _dbContext.Entry(project).Reload();

            // 验证部署成功
            var deploySuccess = result.Success;
            // 验证 LastDeployedAt 不为 null 且大于等于部署开始时间
            var lastDeployedAtUpdated = project.LastDeployedAt != null && project.LastDeployedAt >= beforeDeploy;
            // 验证状态变为 running
            var statusRunning = project.Status == "running";

            return Prop.Label(
                deploySuccess && lastDeployedAtUpdated && statusRunning,
                $"部署成功={deploySuccess}, LastDeployedAt已更新={lastDeployedAtUpdated}, 状态running={statusRunning}");
        });

        Check.One(nameof(DeployProject_ShouldUpdateLastDeployedAtAndStatus), PbtConfig, property);
    }

    /// <summary>
    /// Property 7: 部署失败时状态应变为 error
    /// Feature: docker-compose-support, Property 7: 部署后状态更新
    /// Validates: Requirements 3.6
    /// </summary>
    [Fact]
    public void DeployProject_WhenFailed_ShouldSetErrorStatus()
    {
        var errorMessages = new[] { "镜像拉取失败", "端口冲突", "内存不足", "网络错误", "权限不足" };
        var errorArb = Arb.From(Gen.Elements(errorMessages));

        var property = Prop.ForAll(errorArb, errorMessage =>
        {
            // 为每次迭代创建独立的 mock
            var executor = Substitute.For<IComposeExecutor>();
            executor.UpAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Action<string>?>(),
                Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(new ComposeExecutionResult(false, 1, "", errorMessage, TimeSpan.FromSeconds(1))));

            var serviceLogger = Substitute.For<ILogger<ComposeService>>();
            var service = new ComposeService(new ComposeRepository(_dbContext), executor, _validator, _envManager, serviceLogger);

            // 创建项目
            var project = new ComposeProject
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"fail-deploy-{Guid.NewGuid():N}"[..30],
                ComposeContent = "services:\n  web:\n    image: nginx",
                Status = "stopped",
                CurrentVersion = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 执行部署（应失败）
            var result = service.DeployProjectAsync(project.Id).GetAwaiter().GetResult();

            // 重新加载项目
            _dbContext.Entry(project).Reload();

            // 验证部署失败
            var deployFailed = !result.Success;
            // 验证状态变为 error
            var statusError = project.Status == "error";

            return Prop.Label(
                deployFailed && statusError,
                $"部署失败={deployFailed}, 状态error={statusError}");
        });

        Check.One(nameof(DeployProject_WhenFailed_ShouldSetErrorStatus), PbtConfig, property);
    }
}


/// <summary>
/// Property 15: 版本历史创建
/// Feature: docker-compose-support, Property 15: 版本历史创建
/// Validates: Requirements 8.1
/// </summary>
public class ComposeServiceVersionHistoryPropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    public ComposeServiceVersionHistoryPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        // 使用 mock 的 EnvironmentManager
        _envManager = Substitute.For<IEnvironmentManager>();
        _envManager.CreateSnapshotAsync(Arg.Any<string>())
            .Returns(Task.FromResult("{}"));
        _envManager.GetEnvironmentVariablesAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IReadOnlyList<ComposeEnvVarDto>>(Array.Empty<ComposeEnvVarDto>()));
        _envManager.GenerateEnvFile(Arg.Any<IReadOnlyList<ComposeEnvVarDto>>())
            .Returns(string.Empty);

        // 配置 mock：UpAsync 返回成功
        _executor.UpAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<Action<string>?>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ComposeExecutionResult(true, 0, "成功", "", TimeSpan.FromSeconds(1))));

        // 配置 mock：DownAsync 返回成功
        _executor.DownAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<Action<string>?>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ComposeExecutionResult(true, 0, "成功", "", TimeSpan.FromSeconds(1))));

        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 15: 版本历史创建
    /// 每次成功部署后版本历史记录数应增加 1，且最新版本记录的 ComposeContent 应与部署前的项目内容一致
    /// Feature: docker-compose-support, Property 15: 版本历史创建
    /// Validates: Requirements 8.1
    /// </summary>
    [Fact]
    public void DeployProject_ShouldCreateVersionHistory()
    {
        // 生成 1-5 次部署次数
        var deployCountArb = Arb.From(Gen.Choose(1, 5));

        var property = Prop.ForAll(deployCountArb, deployCount =>
        {
            // 创建项目
            var projectId = Guid.NewGuid().ToString();
            var initialContent = "services:\n  web:\n    image: nginx:latest";
            var project = new ComposeProject
            {
                Id = projectId,
                Name = $"version-test-{Guid.NewGuid():N}"[..30],
                ComposeContent = initialContent,
                Status = "stopped",
                CurrentVersion = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 执行多次部署
            for (int i = 0; i < deployCount; i++)
            {
                var contentBeforeDeploy = project.ComposeContent;
                
                _service.DeployProjectAsync(projectId).GetAwaiter().GetResult();
                
                // 重新加载项目
                _dbContext.Entry(project).Reload();

                // 验证版本历史记录数
                var versionCount = _dbContext.ComposeVersions
                    .Count(v => v.ProjectId == projectId);

                if (versionCount != i + 1)
                {
                    return Prop.Label(false, 
                        $"第 {i + 1} 次部署后版本数={versionCount}，期望={i + 1}");
                }

                // 验证最新版本记录的内容与部署前一致
                var latestVersion = _dbContext.ComposeVersions
                    .Where(v => v.ProjectId == projectId)
                    .OrderByDescending(v => v.VersionNumber)
                    .First();

                if (latestVersion.ComposeContent != contentBeforeDeploy)
                {
                    return Prop.Label(false,
                        $"版本内容不匹配: 期望={contentBeforeDeploy}, 实际={latestVersion.ComposeContent}");
                }
            }

            return Prop.Label(true, "版本历史创建正确");
        });

        Check.One(nameof(DeployProject_ShouldCreateVersionHistory), PbtConfig, property);
    }
}

/// <summary>
/// Property 14: 扩缩容参数验证
/// Feature: docker-compose-support, Property 14: 扩缩容参数验证
/// Validates: Requirements 7.3
/// </summary>
public class ComposeServiceScalePropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    public ComposeServiceScalePropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        var envManagerLogger = Substitute.For<ILogger<EnvironmentManager>>();
        _envManager = new EnvironmentManager(new ComposeRepository(_dbContext), envManagerLogger);

        // 配置 mock：ScaleAsync 返回成功
        _executor.ScaleAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<Action<string>?>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ComposeExecutionResult(true, 0, "成功", "", TimeSpan.FromSeconds(1))));

        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 14: 扩缩容参数验证 - 范围外的值应被拒绝
    /// Feature: docker-compose-support, Property 14: 扩缩容参数验证
    /// Validates: Requirements 7.3
    /// </summary>
    [Fact]
    public void ScaleService_WithOutOfRangeReplicas_ShouldBeRejected()
    {
        // 生成范围外的整数：负数或大于 10
        var invalidReplicasGen = Gen.OneOf(
            Gen.Choose(-100, -1),
            Gen.Choose(11, 100)
        );
        var invalidReplicasArb = Arb.From(invalidReplicasGen);

        var property = Prop.ForAll(invalidReplicasArb, replicas =>
        {
            // 创建运行中的项目
            var projectId = Guid.NewGuid().ToString();
            var project = new ComposeProject
            {
                Id = projectId,
                Name = $"scale-test-{Guid.NewGuid():N}"[..30],
                ComposeContent = "services:\n  web:\n    image: nginx",
                Status = "running",
                CurrentVersion = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 尝试扩缩容
            var result = _service.ScaleServiceAsync(projectId, "web", replicas).GetAwaiter().GetResult();

            // 验证操作被拒绝
            return Prop.Label(
                !result.Success,
                $"副本数 {replicas} 应被拒绝，但结果为 Success={result.Success}");
        });

        Check.One(nameof(ScaleService_WithOutOfRangeReplicas_ShouldBeRejected), PbtConfig, property);
    }

    /// <summary>
    /// Property 14: 扩缩容参数验证 - 有效范围内的值应通过验证
    /// Feature: docker-compose-support, Property 14: 扩缩容参数验证
    /// Validates: Requirements 7.3
    /// </summary>
    [Fact]
    public void ScaleService_WithValidReplicas_ShouldPassValidation()
    {
        // 生成有效范围内的整数：0-10
        var validReplicasArb = Arb.From(Gen.Choose(0, 10));

        var property = Prop.ForAll(validReplicasArb, replicas =>
        {
            // 创建运行中的项目并准备工作目录
            var projectId = Guid.NewGuid().ToString();
            var project = new ComposeProject
            {
                Id = projectId,
                Name = $"scale-valid-{Guid.NewGuid():N}"[..30],
                ComposeContent = "services:\n  web:\n    image: nginx",
                Status = "running",
                CurrentVersion = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 创建工作目录（ScaleServiceAsync 需要检查工作目录存在）
            var workDir = Path.Combine(Path.GetTempPath(), "nexus-compose", projectId);
            Directory.CreateDirectory(workDir);

            try
            {
                // 尝试扩缩容
                var result = _service.ScaleServiceAsync(projectId, "web", replicas).GetAwaiter().GetResult();

                // 验证操作成功（参数验证通过）
                return Prop.Label(
                    result.Success,
                    $"副本数 {replicas} 应通过验证，但结果为 Success={result.Success}, Message={result.Message}");
            }
            finally
            {
                // 清理工作目录
                if (Directory.Exists(workDir))
                {
                    try { Directory.Delete(workDir, true); } catch { }
                }
            }
        });

        Check.One(nameof(ScaleService_WithValidReplicas_ShouldPassValidation), PbtConfig, property);
    }
}


/// <summary>
/// Property 16: 版本回滚一致性
/// Feature: docker-compose-support, Property 16: 版本回滚一致性
/// Validates: Requirements 8.3
/// </summary>
public class ComposeServiceRollbackPropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    public ComposeServiceRollbackPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        // 使用 mock 的 EnvironmentManager
        _envManager = Substitute.For<IEnvironmentManager>();
        _envManager.CreateSnapshotAsync(Arg.Any<string>())
            .Returns(Task.FromResult("{}"));
        _envManager.RestoreFromSnapshotAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.CompletedTask);
        _envManager.GetEnvironmentVariablesAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IReadOnlyList<ComposeEnvVarDto>>(Array.Empty<ComposeEnvVarDto>()));
        _envManager.GenerateEnvFile(Arg.Any<IReadOnlyList<ComposeEnvVarDto>>())
            .Returns(string.Empty);

        // 配置 mock：UpAsync 返回成功
        _executor.UpAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<Action<string>?>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ComposeExecutionResult(true, 0, "成功", "", TimeSpan.FromSeconds(1))));

        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 16: 版本回滚一致性
    /// 回滚操作完成后项目的 ComposeContent 应与该历史版本记录的 ComposeContent 完全一致
    /// Feature: docker-compose-support, Property 16: 版本回滚一致性
    /// Validates: Requirements 8.3
    /// </summary>
    [Fact]
    public void RollbackToVersion_ShouldRestoreContent()
    {
        var composeContents = new[]
        {
            "services:\n  web:\n    image: nginx:1.24",
            "services:\n  web:\n    image: nginx:1.25",
            "services:\n  web:\n    image: nginx:1.26",
            "services:\n  api:\n    image: node:18",
            "services:\n  api:\n    image: node:20"
        };

        // 生成版本索引（0 到 composeContents.Length - 2，因为至少需要 2 个版本才能回滚）
        var versionIndexArb = Arb.From(Gen.Choose(0, composeContents.Length - 2));

        var property = Prop.ForAll(versionIndexArb, targetVersionIndex =>
        {
            // 创建项目
            var projectId = Guid.NewGuid().ToString();
            var project = new ComposeProject
            {
                Id = projectId,
                Name = $"rollback-test-{Guid.NewGuid():N}"[..30],
                ComposeContent = composeContents[0],
                Status = "stopped",
                CurrentVersion = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 执行多次部署，每次更新内容
            var versionIds = new List<string>();
            for (int i = 0; i <= targetVersionIndex + 1; i++)
            {
                // 部署（会保存当前版本到历史）
                _service.DeployProjectAsync(projectId).GetAwaiter().GetResult();
                _dbContext.Entry(project).Reload();

                // 记录版本 ID
                var latestVersion = _dbContext.ComposeVersions
                    .Where(v => v.ProjectId == projectId)
                    .OrderByDescending(v => v.VersionNumber)
                    .First();
                versionIds.Add(latestVersion.Id);

                // 更新内容为下一个版本（如果还有）
                if (i < composeContents.Length - 1)
                {
                    project.ComposeContent = composeContents[i + 1];
                    project.UpdatedAt = DateTime.UtcNow;
                    _dbContext.SaveChanges();
                }
            }

            // 获取目标版本的内容
            var targetVersionId = versionIds[targetVersionIndex];
            var targetVersion = _dbContext.ComposeVersions.First(v => v.Id == targetVersionId);
            var expectedContent = targetVersion.ComposeContent;

            // 执行回滚
            var result = _service.RollbackAsync(projectId, targetVersionId).GetAwaiter().GetResult();

            // 重新加载项目
            _dbContext.Entry(project).Reload();

            // 验证回滚成功
            var rollbackSuccess = result.Success;
            // 验证内容一致
            var contentMatch = project.ComposeContent == expectedContent;

            return Prop.Label(
                rollbackSuccess && contentMatch,
                $"回滚成功={rollbackSuccess}, 内容一致={contentMatch}");
        });

        Check.One(nameof(RollbackToVersion_ShouldRestoreContent), PbtConfig, property);
    }
}

/// <summary>
/// Property 17: 版本数量限制
/// Feature: docker-compose-support, Property 17: 版本数量限制
/// Validates: Requirements 8.4
/// </summary>
public class ComposeServiceVersionLimitPropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ComposeService _service;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    public ComposeServiceVersionLimitPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        _executor = Substitute.For<IComposeExecutor>();
        
        var validatorLogger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(validatorLogger);
        
        // 使用 mock 的 EnvironmentManager
        _envManager = Substitute.For<IEnvironmentManager>();
        _envManager.CreateSnapshotAsync(Arg.Any<string>())
            .Returns(Task.FromResult("{}"));
        _envManager.GetEnvironmentVariablesAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IReadOnlyList<ComposeEnvVarDto>>(Array.Empty<ComposeEnvVarDto>()));
        _envManager.GenerateEnvFile(Arg.Any<IReadOnlyList<ComposeEnvVarDto>>())
            .Returns(string.Empty);

        // 配置 mock：UpAsync 返回成功
        _executor.UpAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<Action<string>?>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ComposeExecutionResult(true, 0, "成功", "", TimeSpan.FromSeconds(1))));

        var serviceLogger = Substitute.For<ILogger<ComposeService>>();
        _service = new ComposeService(new ComposeRepository(_dbContext), _executor, _validator, _envManager, serviceLogger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    /// <summary>
    /// Property 17: 版本数量限制
    /// 无论执行多少次部署，版本历史记录数应始终不超过 20 条
    /// Feature: docker-compose-support, Property 17: 版本数量限制
    /// Validates: Requirements 8.4
    /// </summary>
    [Fact]
    public void VersionHistory_ShouldNotExceedMaxLimit()
    {
        // 生成 15-25 次部署次数（覆盖限制边界）
        var deployCountArb = Arb.From(Gen.Choose(15, 25));

        var property = Prop.ForAll(deployCountArb, deployCount =>
        {
            // 创建项目
            var projectId = Guid.NewGuid().ToString();
            var project = new ComposeProject
            {
                Id = projectId,
                Name = $"limit-test-{Guid.NewGuid():N}"[..30],
                ComposeContent = "services:\n  web:\n    image: nginx",
                Status = "stopped",
                CurrentVersion = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.ComposeProjects.Add(project);
            _dbContext.SaveChanges();

            // 执行多次部署
            for (int i = 0; i < deployCount; i++)
            {
                _service.DeployProjectAsync(projectId).GetAwaiter().GetResult();
                _dbContext.Entry(project).Reload();
            }

            // 验证版本数量不超过 20
            var versionCount = _dbContext.ComposeVersions
                .Count(v => v.ProjectId == projectId);

            return Prop.Label(
                versionCount <= 20,
                $"部署 {deployCount} 次后版本数={versionCount}，应 <= 20");
        });

        Check.One(nameof(VersionHistory_ShouldNotExceedMaxLimit), PbtConfig, property);
    }
}
