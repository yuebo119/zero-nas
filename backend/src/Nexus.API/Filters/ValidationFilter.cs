using FluentValidation;
using Nexus.Core.DTOs;

namespace Nexus.API.Filters;

/// <summary>
/// FluentValidation 端点过滤器
/// 自动从 DI 容器获取对应类型的验证器并执行验证
/// 验证失败时返回 400 BadRequest 和标准化错误响应
/// </summary>
/// <typeparam name="T">请求 DTO 类型</typeparam>
public class ValidationFilter<T> : IEndpointFilter where T : class
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var validator = context.HttpContext.RequestServices.GetService<IValidator<T>>();
        if (validator is null)
        {
            return await next(context);
        }

        // 从端点参数中查找目标类型
        var argument = context.Arguments.FirstOrDefault(a => a is T) as T;
        if (argument is null)
        {
            return await next(context);
        }

        var result = await validator.ValidateAsync(argument);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray());

            return Results.BadRequest(ApiResponse<object>.Fail(
                "VALIDATION_ERROR",
                "请求参数验证失败",
                errors));
        }

        return await next(context);
    }
}

/// <summary>
/// ValidationFilter 扩展方法
/// 为 RouteHandlerBuilder 提供便捷的验证过滤器注册
/// </summary>
public static class ValidationFilterExtensions
{
    /// <summary>
    /// 为端点添加 FluentValidation 自动验证
    /// </summary>
    /// <typeparam name="T">请求 DTO 类型</typeparam>
    public static RouteHandlerBuilder WithValidation<T>(this RouteHandlerBuilder builder) where T : class
    {
        return builder.AddEndpointFilter<ValidationFilter<T>>();
    }
}
