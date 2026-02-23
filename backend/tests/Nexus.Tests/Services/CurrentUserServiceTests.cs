using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Moq;
using Nexus.API.Services;
using Nexus.Core.Entities;

namespace Nexus.Tests.Services;

public class CurrentUserServiceTests
{
    [Fact]
    public void 已认证用户_正确提取所有Claims()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim(ClaimTypes.Name, "testuser"),
            new Claim(ClaimTypes.Email, "test@example.com"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext { User = principal };
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        var service = new CurrentUserService(accessor.Object);

        Assert.Equal("user-123", service.UserId);
        Assert.Equal("testuser", service.Username);
        Assert.Equal("test@example.com", service.Email);
        Assert.Equal(UserRole.Admin, service.Role);
        Assert.True(service.IsAuthenticated);
        Assert.True(service.IsAdmin);
    }

    [Fact]
    public void 普通用户_IsAdmin返回False()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "user-456"),
            new Claim(ClaimTypes.Name, "normaluser"),
            new Claim(ClaimTypes.Role, "User")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext { User = principal };
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        var service = new CurrentUserService(accessor.Object);

        Assert.Equal(UserRole.User, service.Role);
        Assert.False(service.IsAdmin);
    }

    [Fact]
    public void 未认证用户_所有属性为空()
    {
        var httpContext = new DefaultHttpContext();
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        var service = new CurrentUserService(accessor.Object);

        Assert.Null(service.UserId);
        Assert.Null(service.Username);
        Assert.Null(service.Email);
        Assert.Null(service.Role);
        Assert.False(service.IsAuthenticated);
        Assert.False(service.IsAdmin);
    }

    [Fact]
    public void HttpContext为null_所有属性为空()
    {
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns((HttpContext?)null);

        var service = new CurrentUserService(accessor.Object);

        Assert.Null(service.UserId);
        Assert.False(service.IsAuthenticated);
        Assert.False(service.IsAdmin);
    }

    [Fact]
    public void 无效角色值_Role为null()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "user-789"),
            new Claim(ClaimTypes.Role, "InvalidRole")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext { User = principal };
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        var service = new CurrentUserService(accessor.Object);

        Assert.Null(service.Role);
        Assert.False(service.IsAdmin);
    }
}
