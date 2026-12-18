using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Nexus.API.Frontend;
using Nexus.API.Middleware;
using Nexus.Core.Interfaces;
using Scalar.AspNetCore;
using Serilog;

namespace Nexus.API.Extensions;

/// <summary>
/// 中间件管道配置扩展方法
/// 从 Program.cs 提取，保持管道顺序清晰可维护
/// </summary>
public static class MiddlewarePipelineExtensions
{
    /// <summary>
    /// 配置完整的中间件管道
    /// </summary>
    public static WebApplication UseNexusMiddlewarePipeline(
        this WebApplication app,
        WebApplicationBuilder builder)
    {
        // 反向代理头解析（必须最先，将 X-Forwarded-For 安全解析到 RemoteIpAddress）
        app.UseForwardedHeaders();

        // 全局异常处理中间件
        app.UseErrorHandling();

        // IP 防火墙：必须在认证之前，被阻断的来源不应进入认证流程。
        // 放在并发闸门之前，避免被封 IP 也去占用闸门槽位。
        app.UseIpFirewall();

        // 请求并发闸门：SQLite 并发天花板的缓解（见 Program.cs 注册处注释）。
        // 放在异常处理之后、业务管道之前：等待期间被取消的请求也能走统一错误响应。
        var gate = app.Services.GetService<SemaphoreSlim>();
        if (gate != null)
        {
            app.Use(async (context, next) =>
            {
                await gate.WaitAsync(context.RequestAborted);
                try
                {
                    await next();
                }
                finally
                {
                    gate.Release();
                }
            });
        }

        // CORS 必须尽早放置，确保所有响应（包括错误/压缩/缓存）都携带 CORS 头
        app.UseCors();

        // 安全响应头（CSP / X-Frame-Options / X-Content-Type-Options 等）
        app.UseSecurityHeaders();

        // 响应压缩
        app.UseResponseCompression();

        // 响应缓存 + 输出缓存
        app.UseResponseCaching();
        app.UseOutputCache();

        // Serilog 请求日志（测试环境跳过）
        if (!app.Environment.IsEnvironment("Testing"))
        {
            app.UseSerilogRequestLogging(options =>
            {
                options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} 响应 {StatusCode} 耗时 {Elapsed:0.0000}ms";
            });
        }

        // 开发环境启用 OpenAPI 和 Scalar
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference(options =>
            {
                options.Title = "Nexus NAS API";
                options.Theme = ScalarTheme.BluePlanet;
                options.DefaultHttpClient = new(ScalarTarget.CSharp, ScalarClient.HttpClient);
                options.ShowSidebar = true;
            });
        }

        // 请求频率限制 + 本地化
        app.UseRateLimiter();
        app.UseRequestLocalization();

        // 指标收集（在认证之前，记录所有请求）
        app.UseMetricsCollection();

        // 认证和授权
        app.UseAuthentication();
        app.UseAuthorization();

        // 认证后中间件链
        app.UseUserIdEnricher();
        app.UseMiddleware<UserOperationLockMiddleware>();
        app.UseCsrfProtection();
        app.UseMetricsApiKeyAuth();
        app.UseAuditLogging();
        app.UsePermissionValidation();

        // Hangfire 仪表盘
        var hangfireDashboardEnabled = builder.Configuration.GetValue<bool>("Hangfire:Dashboard:Enabled");
        if (hangfireDashboardEnabled)
        {
            var hangfirePath = builder.Configuration["Hangfire:Dashboard:Path"] ?? "/hangfire";
            app.UseHangfireDashboard(hangfirePath, new DashboardOptions
            {
                DashboardTitle = "Nexus NAS 后台任务",
                Authorization = [new Nexus.API.Filters.HangfireAuthorizationFilter()]
            });
        }

        // 注册 Hangfire 定时任务（暂停状态与 cron 覆盖来自系统设置；
        // ISettingsService 是 Scoped，须从 scope 解析而非根容器）。
        // 用 DI 的 IRecurringJobManager 而不是静态 RecurringJob：静态 API 依赖
        // JobStorage.Current，而它此前只由仪表盘中间件初始化，导致关闭仪表盘时启动崩溃。
        using (var jobScope = app.Services.CreateScope())
        {
            var settingsServiceForJobs = jobScope.ServiceProvider.GetRequiredService<ISettingsService>();
            var recurringJobManager = jobScope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
            HangfireJobExtensions.RegisterHangfireJobs(settingsServiceForJobs, recurringJobManager);
        }

        return app;
    }
}
