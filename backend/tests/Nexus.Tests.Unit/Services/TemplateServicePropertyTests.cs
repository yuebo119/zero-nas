// Nexus.Tests.Unit/Services/TemplateServicePropertyTests.cs
// TemplateService 属性测试 - Property 12: 模板数据完整性
// Feature: docker-compose-support, Property 12: 模板数据完整性
// Validates: Requirements 6.2, 6.5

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
/// Property 12: 模板数据完整性属性测试
/// 验证所有模板包含必需字段（非空的名称、描述、图标和分类）且分类属于有效集合
/// Feature: docker-compose-support, Property 12: 模板数据完整性
/// Validates: Requirements 6.2, 6.5
/// </summary>
public class TemplateServicePropertyTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeService _composeService;
    private readonly TemplateService _service;

    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 有效的模板分类集合（与 TemplateService.ValidCategories 一致）
    /// </summary>
    private static readonly string[] ValidCategoryValues = ["database", "webserver", "devtools", "platform"];

    /// <summary>
    /// 有效的模板名称列表（用于生成随机模板数据）
    /// </summary>
    private static readonly string[] TemplateNames =
        ["Nginx", "MySQL", "Redis", "PostgreSQL", "WordPress", "Gitea", "Portainer", "Nextcloud",
         "MongoDB", "MariaDB", "Traefik", "Jenkins", "Grafana", "Prometheus"];

    /// <summary>
    /// 有效的模板描述列表
    /// </summary>
    private static readonly string[] TemplateDescriptions =
        ["Web 服务器", "关系型数据库", "内存缓存", "对象关系型数据库", "博客平台",
         "Git 服务", "Docker 管理", "私有云", "NoSQL 数据库", "反向代理"];

    /// <summary>
    /// 有效的图标标识列表
    /// </summary>
    private static readonly string[] TemplateIcons =
        ["nginx", "mysql", "redis", "postgresql", "wordpress",
         "gitea", "portainer", "nextcloud", "mongodb", "traefik"];

    /// <summary>
    /// 有效的 Compose 文件内容列表
    /// </summary>
    private static readonly string[] ComposeContents =
    [
        "services:\n  web:\n    image: nginx:latest",
        "services:\n  db:\n    image: mysql:8.0",
        "services:\n  cache:\n    image: redis:7",
        "services:\n  db:\n    image: postgres:16",
        "services:\n  app:\n    image: wordpress:latest"
    ];

    public TemplateServicePropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"TemplatePropertyTests_{Guid.NewGuid()}")
            .Options;

        _dbContext = new AppDbContext(options);
        _composeService = Substitute.For<IComposeService>();
        var logger = Substitute.For<ILogger<TemplateService>>();

        _service = new TemplateService(new ComposeRepository(_dbContext), _composeService, logger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    #region 辅助方法

    /// <summary>
    /// 创建 FsCheck 生成器：生成随机的 ComposeTemplate 实体
    /// 所有必需字段均从有效值集合中选取，确保数据合法
    /// </summary>
    private static Gen<ComposeTemplate> ValidTemplateGen()
    {
        var nameGen = Gen.Elements(TemplateNames);
        var descGen = Gen.Elements(TemplateDescriptions);
        var categoryGen = Gen.Elements(ValidCategoryValues);
        var iconGen = Gen.Elements(TemplateIcons);
        var contentGen = Gen.Elements(ComposeContents);

        // 使用嵌套 Zip 组合多个生成器（FsCheck 3 的 Zip 只支持两个参数）
        return Gen.Zip(
            Gen.Zip(nameGen, descGen),
            Gen.Zip(Gen.Zip(categoryGen, iconGen), contentGen)
        ).Select(t => new ComposeTemplate
        {
            Id = Guid.NewGuid().ToString(),
            Name = t.Item1.Item1,
            Description = t.Item1.Item2,
            Category = t.Item2.Item1.Item1,
            Icon = t.Item2.Item1.Item2,
            ComposeContent = t.Item2.Item2,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 创建 FsCheck 生成器：生成包含无效字段的 ComposeTemplate 实体
    /// 用于验证数据完整性检查的反面场景
    /// </summary>
    private static Gen<(ComposeTemplate Template, string InvalidField)> InvalidTemplateGen()
    {
        // 生成一个有效模板，然后随机将某个必需字段设为空
        return ValidTemplateGen().SelectMany(template =>
        {
            var invalidFields = new (Action<ComposeTemplate> Mutate, string FieldName)[]
            {
                (t => t.Name = "", "Name"),
                (t => t.Name = "   ", "Name"),
                (t => t.Description = "", "Description"),
                (t => t.Description = "   ", "Description"),
                (t => t.Icon = "", "Icon"),
                (t => t.Icon = "   ", "Icon"),
                (t => t.Category = "", "Category"),
                (t => t.Category = "   ", "Category"),
                (t => t.Category = "invalid_category", "Category"),
                (t => t.Category = "UNKNOWN", "Category"),
            };

            return Gen.Elements(invalidFields).Select(field =>
            {
                // 克隆模板并应用无效变更
                var clone = new ComposeTemplate
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = template.Name,
                    Description = template.Description,
                    Category = template.Category,
                    Icon = template.Icon,
                    ComposeContent = template.ComposeContent,
                    CreatedAt = template.CreatedAt,
                    UpdatedAt = template.UpdatedAt
                };
                field.Mutate(clone);
                return (Template: clone, InvalidField: field.FieldName);
            });
        });
    }

    /// <summary>
    /// 将模板实体批量保存到数据库
    /// </summary>
    private async Task SeedTemplatesAsync(IEnumerable<ComposeTemplate> templates)
    {
        await _dbContext.ComposeTemplates.AddRangeAsync(templates);
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// 验证单个模板 DTO 的数据完整性
    /// 检查所有必需字段非空且分类属于有效集合
    /// </summary>
    private static bool IsTemplateDataComplete(ComposeTemplateDto template)
    {
        return !string.IsNullOrWhiteSpace(template.Name)
            && !string.IsNullOrWhiteSpace(template.Description)
            && !string.IsNullOrWhiteSpace(template.Icon)
            && !string.IsNullOrWhiteSpace(template.Category)
            && TemplateService.ValidCategories.Contains(template.Category);
    }

    #endregion

    #region Property 12: 模板数据完整性

    /// <summary>
    /// Property 12: 对于任意有效模板，通过 TemplateService 查询后应包含非空的必需字段
    /// 验证名称、描述、图标和分类字段均非空
    /// Feature: docker-compose-support, Property 12: 模板数据完整性
    /// Validates: Requirements 6.2, 6.5
    /// </summary>
    [Fact]
    public void AllTemplates_ShouldHaveNonEmptyRequiredFields()
    {
        var templateArb = Arb.From(ValidTemplateGen());

        var property = Prop.ForAll(templateArb, template =>
        {
            // 清理数据库，确保每次迭代独立
            _dbContext.ComposeTemplates.RemoveRange(_dbContext.ComposeTemplates);
            _dbContext.SaveChanges();

            // 将模板保存到数据库
            _dbContext.ComposeTemplates.Add(template);
            _dbContext.SaveChanges();

            // 通过 TemplateService 查询
            var templates = _service.GetTemplatesAsync().GetAwaiter().GetResult();

            if (templates.Count == 0)
                return Prop.Label(false, "查询返回空列表");

            var dto = templates[0];

            // 验证所有必需字段非空
            var nameNotEmpty = !string.IsNullOrWhiteSpace(dto.Name);
            var descNotEmpty = !string.IsNullOrWhiteSpace(dto.Description);
            var iconNotEmpty = !string.IsNullOrWhiteSpace(dto.Icon);
            var categoryNotEmpty = !string.IsNullOrWhiteSpace(dto.Category);

            return Prop.Label(
                nameNotEmpty && descNotEmpty && iconNotEmpty && categoryNotEmpty,
                $"Name非空={nameNotEmpty}, Description非空={descNotEmpty}, " +
                $"Icon非空={iconNotEmpty}, Category非空={categoryNotEmpty}");
        });

        Check.One(nameof(AllTemplates_ShouldHaveNonEmptyRequiredFields), PbtConfig, property);
    }

    /// <summary>
    /// Property 12: 对于任意有效模板，分类应属于预定义的有效分类集合
    /// 有效分类：database（数据库）、webserver（Web 服务器）、devtools（开发工具）、platform（应用平台）
    /// Feature: docker-compose-support, Property 12: 模板数据完整性
    /// Validates: Requirements 6.2, 6.5
    /// </summary>
    [Fact]
    public void AllTemplates_CategoryShouldBelongToValidSet()
    {
        var templateArb = Arb.From(ValidTemplateGen());

        var property = Prop.ForAll(templateArb, template =>
        {
            // 清理数据库
            _dbContext.ComposeTemplates.RemoveRange(_dbContext.ComposeTemplates);
            _dbContext.SaveChanges();

            // 保存模板
            _dbContext.ComposeTemplates.Add(template);
            _dbContext.SaveChanges();

            // 查询模板
            var templates = _service.GetTemplatesAsync().GetAwaiter().GetResult();

            if (templates.Count == 0)
                return Prop.Label(false, "查询返回空列表");

            var dto = templates[0];

            // 验证分类属于有效集合
            var categoryValid = TemplateService.ValidCategories.Contains(dto.Category);

            return Prop.Label(
                categoryValid,
                $"分类 '{dto.Category}' 应属于有效集合 {{{string.Join(", ", TemplateService.ValidCategories)}}}");
        });

        Check.One(nameof(AllTemplates_CategoryShouldBelongToValidSet), PbtConfig, property);
    }

    /// <summary>
    /// Property 12: 对于任意数量的有效模板集合，所有模板都应满足数据完整性要求
    /// 批量验证：每个模板的名称、描述、图标、分类均非空且分类有效
    /// Feature: docker-compose-support, Property 12: 模板数据完整性
    /// Validates: Requirements 6.2, 6.5
    /// </summary>
    [Fact]
    public void AllTemplatesInBatch_ShouldSatisfyDataIntegrity()
    {
        // 生成 1-8 个随机模板的列表
        var templateListGen = Gen.ListOf(ValidTemplateGen())
            .Where(list => list.Count > 0 && list.Count <= 8)
            .Select(list =>
            {
                // 确保每个模板有唯一的名称（避免重复）
                var uniqueTemplates = new List<ComposeTemplate>();
                var usedNames = new HashSet<string>();
                foreach (var t in list)
                {
                    if (usedNames.Add(t.Name + t.Id))
                    {
                        uniqueTemplates.Add(t);
                    }
                }
                return uniqueTemplates.Count > 0 ? uniqueTemplates : [list.First()];
            });
        var templateListArb = Arb.From(templateListGen);

        var property = Prop.ForAll(templateListArb, templateList =>
        {
            // 清理数据库
            _dbContext.ComposeTemplates.RemoveRange(_dbContext.ComposeTemplates);
            _dbContext.SaveChanges();

            // 批量保存模板
            _dbContext.ComposeTemplates.AddRange(templateList);
            _dbContext.SaveChanges();

            // 查询所有模板
            var templates = _service.GetTemplatesAsync().GetAwaiter().GetResult();

            if (templates.Count != templateList.Count)
                return Prop.Label(false,
                    $"期望 {templateList.Count} 个模板，实际返回 {templates.Count} 个");

            // 验证每个模板都满足数据完整性
            var allComplete = templates.All(IsTemplateDataComplete);
            var failedTemplates = templates
                .Where(t => !IsTemplateDataComplete(t))
                .Select(t => t.Name)
                .ToList();

            return Prop.Label(
                allComplete,
                failedTemplates.Count > 0
                    ? $"以下模板数据不完整: {string.Join(", ", failedTemplates)}"
                    : "所有模板数据完整");
        });

        Check.One(nameof(AllTemplatesInBatch_ShouldSatisfyDataIntegrity), PbtConfig, property);
    }

    /// <summary>
    /// Property 12: 通过分类查询的模板也应满足数据完整性
    /// 验证 GetTemplatesByCategoryAsync 返回的模板同样包含所有必需字段
    /// Feature: docker-compose-support, Property 12: 模板数据完整性
    /// Validates: Requirements 6.2, 6.5
    /// </summary>
    [Fact]
    public void TemplatesByCategory_ShouldSatisfyDataIntegrity()
    {
        var categoryArb = Arb.From(Gen.Elements(ValidCategoryValues));

        var property = Prop.ForAll(categoryArb, category =>
        {
            // 清理数据库
            _dbContext.ComposeTemplates.RemoveRange(_dbContext.ComposeTemplates);
            _dbContext.SaveChanges();

            // 为该分类创建多个模板
            var templates = Enumerable.Range(1, 3).Select(i => new ComposeTemplate
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"Template-{category}-{i}",
                Description = $"{category} 分类模板 {i}",
                Category = category,
                Icon = $"icon-{category}-{i}",
                ComposeContent = $"services:\n  svc{i}:\n    image: alpine:{i}",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }).ToList();

            _dbContext.ComposeTemplates.AddRange(templates);
            _dbContext.SaveChanges();

            // 通过分类查询
            var result = _service.GetTemplatesByCategoryAsync(category).GetAwaiter().GetResult();

            if (result.Count != 3)
                return Prop.Label(false, $"期望 3 个模板，实际返回 {result.Count} 个");

            // 验证每个模板的数据完整性
            var allComplete = result.All(IsTemplateDataComplete);
            // 验证所有模板的分类都是查询的分类
            var allSameCategory = result.All(t =>
                string.Equals(t.Category, category, StringComparison.OrdinalIgnoreCase));

            return Prop.Label(
                allComplete && allSameCategory,
                $"数据完整={allComplete}, 分类一致={allSameCategory}");
        });

        Check.One(nameof(TemplatesByCategory_ShouldSatisfyDataIntegrity), PbtConfig, property);
    }

    /// <summary>
    /// Property 12: 通过 ID 查询的单个模板也应满足数据完整性
    /// 验证 GetTemplateAsync 返回的模板包含所有必需字段且分类有效
    /// Feature: docker-compose-support, Property 12: 模板数据完整性
    /// Validates: Requirements 6.2, 6.5
    /// </summary>
    [Fact]
    public void SingleTemplate_ShouldSatisfyDataIntegrity()
    {
        var templateArb = Arb.From(ValidTemplateGen());

        var property = Prop.ForAll(templateArb, template =>
        {
            // 清理数据库
            _dbContext.ComposeTemplates.RemoveRange(_dbContext.ComposeTemplates);
            _dbContext.SaveChanges();

            // 保存模板
            _dbContext.ComposeTemplates.Add(template);
            _dbContext.SaveChanges();

            // 通过 ID 查询单个模板
            var dto = _service.GetTemplateAsync(template.Id).GetAwaiter().GetResult();

            if (dto == null)
                return Prop.Label(false, $"模板 ID={template.Id} 查询返回 null");

            // 验证数据完整性
            var isComplete = IsTemplateDataComplete(dto);

            // 验证 ID 一致
            var idMatch = dto.Id == template.Id;

            return Prop.Label(
                isComplete && idMatch,
                $"数据完整={isComplete}, ID匹配={idMatch}, " +
                $"Name='{dto.Name}', Category='{dto.Category}'");
        });

        Check.One(nameof(SingleTemplate_ShouldSatisfyDataIntegrity), PbtConfig, property);
    }

    #endregion
}
