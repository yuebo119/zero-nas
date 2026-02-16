using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Nexus.API.Filters;

namespace Nexus.Tests.Filters;

/// <summary>
/// GlobalExceptionFilter 单元测试
/// </summary>
public class GlobalExceptionFilterTests
{
    private readonly GlobalExceptionFilter _filter = new();

    [Fact]
    public async Task InvokeAsync_WhenNoException_ReturnsNextResult()
    {
        var context = CreateContext();
        var expected = Results.Ok("success");

        var result = await _filter.InvokeAsync(context, _ => new ValueTask<object?>(expected));

        result.Should().Be(expected);
    }

    [Fact]
    public async Task InvokeAsync_KeyNotFoundException_Returns404()
    {
        var context = CreateContext();

        var result = await _filter.InvokeAsync(context,
            _ => throw new KeyNotFoundException("项目不存在"));

        var httpResult = result as IStatusCodeHttpResult;
        httpResult.Should().NotBeNull();
        httpResult!.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task InvokeAsync_InvalidOperationWithDuplicate_Returns409()
    {
        var context = CreateContext();

        var result = await _filter.InvokeAsync(context,
            _ => throw new InvalidOperationException("名称已存在"));

        var httpResult = result as IStatusCodeHttpResult;
        httpResult.Should().NotBeNull();
        httpResult!.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task InvokeAsync_ArgumentException_Returns400()
    {
        var context = CreateContext();

        var result = await _filter.InvokeAsync(context,
            _ => throw new ArgumentException("参数无效"));

        var httpResult = result as IStatusCodeHttpResult;
        httpResult.Should().NotBeNull();
        httpResult!.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task InvokeAsync_OperationCanceled_Returns499()
    {
        var context = CreateContext();

        var result = await _filter.InvokeAsync(context,
            _ => throw new OperationCanceledException());

        var httpResult = result as IStatusCodeHttpResult;
        httpResult.Should().NotBeNull();
        httpResult!.StatusCode.Should().Be(499);
    }

    [Fact]
    public async Task InvokeAsync_GenericException_BubblesUp()
    {
        var context = CreateContext();

        // Generic exceptions should bubble up to ErrorMiddleware
        var act = () => _filter.InvokeAsync(context,
            _ => throw new Exception("unexpected")).AsTask();

        await act.Should().ThrowAsync<Exception>().WithMessage("unexpected");
    }

    private static EndpointFilterInvocationContext CreateContext()
    {
        var httpContext = new DefaultHttpContext();
        return new DefaultEndpointFilterInvocationContext(httpContext);
    }
}
