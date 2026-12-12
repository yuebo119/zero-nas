---
name: security-hardening
description: Web 应用安全加固最佳实践。当用户处理认证授权、输入验证、密码哈希、防御 XSS/CSRF/SQL注入、配置 CORS、管理密钥或进行安全审计时自动调用。基于 OWASP Top 10 和 .NET + Next.js 技术栈。
---

# Web 应用安全加固最佳实践

> 基于 OWASP Top 10 (2021) | 技术栈：ASP.NET Core + Next.js

## 1. 输入验证（A03: 注入攻击防护）

### 前后端双重校验（强制）

```csharp
// 后端 — .NET 10 内置验证
builder.Services.AddValidation();

// 请求模型
public record CreateUserRequest(
    [Required, StringLength(50, MinimumLength = 2)] string Username,
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password);
```

```typescript
// 前端 — Zod 验证
const CreateUserSchema = z.object({
  username: z.string().min(2).max(50),
  email: z.string().email(),
  password: z.string().min(8),
});
```

### SQL 注入防护

```csharp
// ✅ 参数化查询（SqlSugar 默认安全）
var users = await db.Queryable<User>()
    .Where(u => u.Name == name)
    .ToListAsync();

// ✅ 原生 SQL 也要参数化
var users = await db.Ado.SqlQueryAsync<User>(
    "SELECT * FROM users WHERE name = @name",
    new { name = userInput });

// ❌ 绝对禁止字符串拼接
var sql = $"SELECT * FROM users WHERE name = '{userInput}'";  // SQL 注入漏洞
```

### XSS 防护

```typescript
// ✅ React 默认转义 — JSX 中直接插值是安全的
<p>{userInput}</p>

// ❌ 危险操作 — 避免使用
<div dangerouslySetInnerHTML={{ __html: userInput }} />

// ✅ 如果必须渲染 HTML，用 DOMPurify 清洗
import DOMPurify from "dompurify";
<div dangerouslySetInnerHTML={{ __html: DOMPurify.sanitize(content) }} />
```

## 2. 认证安全（A07: 身份认证失败）

### 密码处理

```csharp
// ✅ BCrypt 哈希存储（自带盐值）
var hash = BCrypt.Net.BCrypt.EnhancedHashPassword(password, 12);
var valid = BCrypt.Net.BCrypt.EnhancedVerify(password, hash);

// ❌ 禁止
// MD5/SHA 无盐哈希
// 明文存储
// 自定义加密算法
```

### JWT 安全配置

```csharp
options.TokenValidationParameters = new TokenValidationParameters
{
    ValidateIssuer = true,         // 验证签发者
    ValidateAudience = true,       // 验证受众
    ValidateLifetime = true,       // 验证过期时间
    ValidateIssuerSigningKey = true,// 验证签名
    ClockSkew = TimeSpan.Zero,     // 不允许时钟偏移
    RequireExpirationTime = true,  // 必须有过期时间
};
```

### Token 最佳实践

- **Access Token** — 短寿命（15-30 分钟），存内存或 httpOnly cookie
- **Refresh Token** — 长寿命（7-30 天），存 httpOnly secure cookie
- **Token 轮换** — 每次 refresh 时生成新的 refresh token
- **吊销** — 维护黑名单或使用 token 版本号

### 暴力破解防护

```csharp
// 登录限流
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("login", cfg =>
    {
        cfg.PermitLimit = 5;              // 5 次
        cfg.Window = TimeSpan.FromMinutes(15); // 15 分钟窗口
        cfg.QueueLimit = 0;              // 超限直接拒绝，不排队（登录场景应立即反馈）
        cfg.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
    options.RejectionStatusCode = 429;
});

app.MapPost("/api/auth/login", Login).RequireRateLimiting("login");
```

## 3. 授权安全（A01: 权限控制失效）

### 最小权限原则

```csharp
// 基于角色的授权
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Admin", p => p.RequireRole("admin"))
    .AddPolicy("Editor", p => p.RequireRole("admin", "editor"))
    .AddPolicy("Owner", p => p.AddRequirements(new ResourceOwnerRequirement()));

// 资源级授权 — 确保用户只能访问自己的数据
app.MapGet("/api/users/{id}/orders", async (long id, ClaimsPrincipal user, IOrderService svc) =>
{
    // 安全解析 — claim 缺失时返回 401 而非抛异常
    if (!long.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        return TypedResults.Unauthorized();

    if (id != userId && !user.IsInRole("admin"))
        return TypedResults.Forbid();

    return TypedResults.Ok(await svc.GetByUserIdAsync(id));
});
```

### IDOR 防护（不安全的直接对象引用）

```csharp
// ✅ 始终验证资源所有权
var order = await orderRepo.GetByIdAsync(orderId);
if (order is null) return TypedResults.NotFound();
if (order.UserId != currentUserId && !isAdmin)
    return TypedResults.Forbid();
```

## 4. CORS 配置（A05: 安全配置错误）

```csharp
// ✅ 推荐：从配置文件读取（与 dotnet-10-api 模板一致）
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()));

// appsettings.Development.json: { "Cors": { "Origins": ["http://localhost:3000"] } }
// appsettings.Production.json:  { "Cors": { "Origins": ["https://yourdomain.com"] } }

// ❌ 生产环境绝对禁止
policy.AllowAnyOrigin(); // 允许任意来源
```

## 5. 敏感数据保护（A02: 加密失败）

### 环境变量

```
# .env.example（入 Git，仅模板）
DATABASE_URL=
JWT_KEY=
JWT_ISSUER=
NEXT_PUBLIC_API_URL=

# .env.local（不入 Git，实际值）
DATABASE_URL=Host=...;Password=...
JWT_KEY=your-256-bit-secret
```

```csharp
// ✅ 通过 IConfiguration 读取
var jwtKey = builder.Configuration["Jwt:Key"];

// ❌ 禁止硬编码
var jwtKey = "my-secret-key-123"; // 安全漏洞
```

### 日志脱敏

```csharp
// ❌ 禁止记录敏感信息
Log.Information("用户登录: {Email}, 密码: {Password}", email, password);
Log.Information("Token: {Token}", jwtToken);

// ✅ 脱敏后记录
Log.Information("用户登录: {Email}", email);
Log.Information("Token: {TokenPrefix}...", token[..10]);
```

### 响应过滤

```csharp
// ❌ 不要把实体直接返回
return TypedResults.Ok(user); // 可能包含 passwordHash

// ✅ 使用 DTO 过滤
return TypedResults.Ok(new UserResponse(user.Id, user.Name, user.Email));
```

## 6. HTTP 安全头

```csharp
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["X-XSS-Protection"] = "0"; // 现代浏览器用 CSP 替代
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

    // CSP — 根据实际需求调整
    headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline';";

    await next();
});
```

## 7. 依赖安全（A06: 易受攻击和过时的组件）

```bash
# .NET 漏洞扫描
dotnet list package --vulnerable

# npm 漏洞扫描
npm audit
npm audit fix

# 定期更新依赖
dotnet outdated
npx npm-check-updates
```

## 安全检查清单

- [ ] 前后端双重输入验证
- [ ] SQL 全部参数化，无字符串拼接
- [ ] 密码用 BCrypt（cost ≥ 12）哈希
- [ ] JWT 配置完整验证参数
- [ ] Access Token 寿命 ≤ 30 分钟
- [ ] 登录端点有限流保护
- [ ] CORS 生产环境不使用 `*`
- [ ] 敏感数据不出现在日志和响应中
- [ ] 环境变量不硬编码
- [ ] 安全 HTTP 头已配置
- [ ] 定期依赖漏洞扫描
