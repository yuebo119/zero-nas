---
name: dotnet-10-api
description: .NET 10 与 ASP.NET Core 10 Minimal API 最佳实践。当用户构建 Web API、配置依赖注入、设计端点路由、处理认证授权、配置 OpenAPI、优化 API 性能时自动调用。覆盖 Minimal API、验证、SSE、JSON Patch、身份认证指标等 .NET 10 新特性。
---

# .NET 10 + ASP.NET Core 10 Minimal API 最佳实践

> 运行环境：.NET 10 LTS | ASP.NET Core 10
> 参考：https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-10.0

## 1. 项目结构

```
server/
├── {项目名}.Api/
│   ├── Program.cs              # 入口 + 服务注册 + 中间件管道
│   ├── appsettings.json        # 配置
│   ├── Endpoints/              # 端点按领域分组
│   │   ├── UserEndpoints.cs
│   │   ├── OrderEndpoints.cs
│   │   └── AuthEndpoints.cs
│   ├── Models/                 # 请求/响应 DTO
│   │   ├── Requests/
│   │   └── Responses/
│   ├── Entities/               # 数据库实体
│   ├── Services/               # 业务逻辑层
│   ├── Repositories/           # 数据访问层
│   ├── Middlewares/            # 自定义中间件
│   ├── Filters/                # 端点过滤器
│   └── Extensions/             # 服务注册扩展
├── {项目名}.Tests/
│   ├── Unit/
│   └── Integration/
```

## 2. Program.cs 标准模板

```csharp
using Serilog;
using SqlSugar;

var builder = WebApplication.CreateBuilder(args);

// ── 日志 ──
builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext());

// ── 服务注册 ──
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_1;
});

// .NET 10 新特性：内置验证支持
builder.Services.AddValidation();

// 认证 + 授权（完整 JWT 配置见 Section 5）
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => { /* 见 Section 5 */ });
builder.Services.AddAuthorization();

// SqlSugarCore（参见 database-design skill）
builder.Services.AddSqlSugar(builder.Configuration);

// CORS
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()));

// 业务服务
builder.Services.AddScoped<IUserService, UserService>();

var app = builder.Build();

// ── 中间件管道（顺序重要）──
app.UseExceptionHandler();  // 全局异常处理（详见 error-handling skill）
app.UseCors();
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();

// ── 端点映射 ──
app.MapUserEndpoints();
app.MapOrderEndpoints();

// OpenAPI（仅开发环境暴露）
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.Run();

// 用于集成测试
public partial class Program;
```

## 3. Minimal API 端点设计

### 端点分组模式

```csharp
/// <summary>用户端点</summary>
public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/users")
            .WithTags("用户")
            .RequireAuthorization();

        group.MapGet("/", GetUsers)
            .WithDescription("获取用户列表（分页）");

        group.MapGet("/{id:long}", GetUser)
            .WithDescription("获取单个用户");

        group.MapPost("/", CreateUser)
            .WithDescription("创建用户")
            .AllowAnonymous();

        group.MapPut("/{id:long}", UpdateUser);
        group.MapDelete("/{id:long}", DeleteUser);
    }

    /// <summary>获取用户列表</summary>
    private static async Task<IResult> GetUsers(
        [AsParameters] PageRequest request,
        IUserService service)
    {
        var (items, total) = await service.GetPageAsync(request.Page, request.Size);
        return TypedResults.Ok(new PageResponse<UserResponse>(items, total, request.Page, request.Size));
    }

    /// <summary>创建用户</summary>
    private static async Task<IResult> CreateUser(
        CreateUserRequest request,
        IUserService service)
    {
        var id = await service.CreateAsync(request);
        return TypedResults.Created($"/api/users/{id}", new { id });
    }
}
```

### .NET 10 新特性：内置验证

```csharp
/// <summary>创建用户请求</summary>
public record CreateUserRequest(
    [Required, StringLength(50, MinimumLength = 2)] string Username,
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password);

// 验证自动生效，无效请求返回 400 + ProblemDetails
// 禁用特定端点的验证：
group.MapPost("/import", BulkImport).DisableValidation();
```

### .NET 10 新特性：Server-Sent Events (SSE)

```csharp
/// <summary>实时通知流</summary>
app.MapGet("/api/notifications/stream", (
    CancellationToken ct,
    INotificationService service) =>
{
    async IAsyncEnumerable<NotificationEvent> GetEvents(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var evt in service.SubscribeAsync(cancellationToken))
        {
            yield return evt;
        }
    }

    return TypedResults.ServerSentEvents(GetEvents(ct), eventType: "notification");
}).WithDescription("订阅实时通知（SSE）");
```

### .NET 10 新特性：JSON Patch (System.Text.Json)

```csharp
/// <summary>部分更新用户</summary>
group.MapPatch("/{id:long}", async (
    long id,
    JsonPatchDocument<UserUpdateDto> patchDoc,
    IUserService service) =>
{
    var user = await service.GetByIdAsync(id);
    if (user is null) return TypedResults.NotFound();

    patchDoc.ApplyTo(user);
    await service.UpdateAsync(user);
    return TypedResults.Ok(user);
});
```

## 4. 请求/响应模型

### 统一分页

```csharp
/// <summary>分页请求</summary>
public record PageRequest(int Page = 1, int Size = 20)
{
    /// <summary>页码最小为 1</summary>
    public int Page { get; init; } = Math.Max(1, Page);
    /// <summary>每页大小 1-100</summary>
    public int Size { get; init; } = Math.Clamp(Size, 1, 100);
}

/// <summary>分页响应</summary>
public record PageResponse<T>(
    List<T> Items,
    int Total,
    int Page,
    int Size)
{
    /// <summary>总页数</summary>
    public int TotalPages => (int)Math.Ceiling((double)Total / Size);
    /// <summary>是否有下一页</summary>
    public bool HasNext => Page < TotalPages;
}
```

### 统一错误响应

> **完整的异常体系和全局处理中间件见 `error-handling` Skill。**
> Program.cs 中只需一行 `app.UseExceptionHandler();` 即可激活。
>
> 核心设计：`BusinessException`（4xx）→ 派生 `NotFoundException` / `ConflictException` / `ValidationException` 等，
> 未知异常统一返回 500 + ProblemDetails 格式。

## 5. 认证与授权

```csharp
/// <summary>JWT 配置（启动时验证密钥存在，防止空密钥安全漏洞）</summary>
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("必须配置 Jwt:Key，禁止使用空签名密钥");
var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("必须配置 Jwt:Issuer");
var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("必须配置 Jwt:Audience");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

/// <summary>基于策略的授权</summary>
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Admin", policy => policy.RequireRole("admin"))
    .AddPolicy("Editor", policy => policy.RequireRole("admin", "editor"));
```

## 6. OpenAPI 3.1（.NET 10 新特性）

以下是完整配置，替换 Section 2 中的简写版本：

```csharp
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_1;

    // 添加安全方案
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Info = new()
        {
            Title = "我的 API",
            Version = "v1",
            Description = "基于 .NET 10 的 RESTful API"
        };
        return Task.CompletedTask;
    });
});

// Scalar UI（替代 Swagger UI）
app.MapScalarApiReference(options =>
{
    options.Title = "API 文档";
    options.Theme = ScalarTheme.Purple;
});
```

## 7. 性能优化

### 响应缓存

```csharp
group.MapGet("/", GetUsers)
    .CacheOutput(policy => policy.Expire(TimeSpan.FromMinutes(5)));
```

### 输出压缩

```csharp
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
```

### Rate Limiting

```csharp
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("api", cfg =>
    {
        cfg.PermitLimit = 100;
        cfg.Window = TimeSpan.FromMinutes(1);
    });
});

app.MapGroup("/api").RequireRateLimiting("api");
```

## 8. 测试

```csharp
/// <summary>自定义 WebApplicationFactory（替换数据库为临时 SQLite 文件）</summary>
public class TestWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dbFile = $"test_{Guid.NewGuid():N}.db";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // 移除生产 DB 注册，替换为测试 DB
            services.AddSingleton<ISqlSugarClient>(_ =>
            {
                var db = new SqlSugarScope(new ConnectionConfig
                {
                    DbType = DbType.Sqlite,
                    ConnectionString = $"DataSource={_dbFile}",
                    IsAutoCloseConnection = true,
                    InitKeyType = InitKeyType.Attribute
                });

                // 初始化表结构（与 database-design Skill 的 CodeFirst 策略一致）
                db.CodeFirst.SetStringDefaultLength(200)
                    .InitTables(typeof(BaseEntity).Assembly
                        .GetTypes()
                        .Where(t => t.IsSubclassOf(typeof(BaseEntity)) && !t.IsAbstract)
                        .ToArray());

                return db;
            });
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        if (File.Exists(_dbFile)) File.Delete(_dbFile);
    }
}

/// <summary>用户端点测试</summary>
public class UserEndpointsTests(TestWebAppFactory factory) : IClassFixture<TestWebAppFactory>
{
    private readonly HttpClient Client = factory.CreateClient();

    [Fact]
    public async Task 创建用户_有效请求_返回201()
    {
        var request = new { Username = "test", Email = "test@test.com", Password = "12345678" };
        var response = await Client.PostAsJsonAsync("/api/users", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task 创建用户_无效邮箱_返回400()
    {
        var request = new { Username = "test", Email = "invalid", Password = "12345678" };
        var response = await Client.PostAsJsonAsync("/api/users", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
```

## .NET 10 新特性速查

| 特性 | 说明 | 使用场景 |
|------|------|---------|
| `AddValidation()` | 内置 Minimal API 验证 | 请求参数自动校验 |
| `TypedResults.ServerSentEvents()` | SSE 支持 | 实时推送 |
| OpenAPI 3.1 | 升级到 3.1 规范 | API 文档 |
| JSON Patch (STJ) | System.Text.Json 实现 | 部分更新 |
| Identity Metrics | 身份认证指标 | 可观测性 |
| `PipeReader` 反序列化 | 流式 JSON 读取 | 大请求体 |
| `AddValidation()` record 支持 | record 类型验证 | 不可变 DTO |
