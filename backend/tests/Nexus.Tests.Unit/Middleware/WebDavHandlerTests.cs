using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nexus.API.Middleware;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using NSubstitute;

namespace Nexus.Tests.Unit.Middleware;

/// <summary>
/// WebDAV 处理器测试（P1-8 锁定测试）
///
/// 用 DefaultHttpContext 直接驱动处理器，覆盖认证、PROPFIND XML、
/// 文件读写删、COPY/MOVE、目录穿越拒绝与未实现方法 501。
/// </summary>
public class WebDavHandlerTests : IDisposable
{
    private const string ValidUser = "davuser";
    private const string ValidPassword = "davpass123";

    private readonly string _root;
    private readonly IAuthService _authService;
    private readonly ISecurityService _securityService;
    private bool _disposed;

    public WebDavHandlerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "nexus-webdav-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        _authService = Substitute.For<IAuthService>();
        _authService.ValidateCredentialsAsync(ValidUser, ValidPassword, Arg.Any<CancellationToken>())
            .Returns(new User { Id = "u1", Username = ValidUser, Role = UserRole.Admin });
        _authService.ValidateCredentialsAsync(Arg.Is<string>(u => u != ValidUser), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((User?)null);
        _authService.RecordFailedBasicAuthAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _securityService = Substitute.For<ISecurityService>();
        _securityService.IsTwoFactorEnabledAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
    }

    [Fact]
    public async Task Propfind_无ACL权限应返回403而不是500()
    {
        var user = new User { Id = "u2", Username = "davuser", Role = UserRole.User };
        _authService.ValidateCredentialsAsync(ValidUser, ValidPassword, Arg.Any<CancellationToken>()).Returns(user);
        var files = Substitute.For<IFileRepository>();
        var record = new FileItem { Id = "f1", OwnerId = "u1", PhysicalPath = Path.Combine(_root, "users", "u2", "secret.txt") };
        files.GetByPhysicalPathAsync(record.PhysicalPath).Returns(record);
        var permissions = Substitute.For<IPermissionService>();
        permissions.GetEffectiveFolderPermissionAsync("u2", "f1").Returns(ResourcePermission.None);
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync("u2").Returns(user);
        var handler = new WebDavHandler(_authService, _securityService,
            Substitute.For<ILogger<WebDavHandler>>(), _root, files,
            new Nexus.Core.Services.FileAccessPolicy(files, permissions, users, Substitute.For<IFolderPermissionRepository>()), users);
        var context = CreateContext("PROPFIND", "/webdav/secret.txt");
        AddBasicAuth(context, ValidUser, ValidPassword);

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    private WebDavHandler CreateHandler()
    {
        var files = Substitute.For<IFileRepository>();
        var permissions = Substitute.For<IPermissionService>();
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync("u1").Returns(new User { Id = "u1", Username = ValidUser, Role = UserRole.Admin, IsActive = true });
        var folders = Substitute.For<IFolderPermissionRepository>();
        return new(_authService, _securityService, Substitute.For<ILogger<WebDavHandler>>(), _root,
            files, new Nexus.Core.Services.FileAccessPolicy(files, permissions, users, folders), users);
    }

    private static DefaultHttpContext CreateContext(string method, string path, Stream? body = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        if (body != null)
        {
            context.Request.Body = body;
        }
        return context;
    }

    private static void AddBasicAuth(HttpContext context, string username, string password)
    {
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
        context.Request.Headers["Authorization"] = $"Basic {credentials}";
    }

    private static async Task<string> ReadResponseBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        return await reader.ReadToEndAsync();
    }

    [Fact]
    public async Task Options_WithoutAuth_ShouldReturn401WithChallenge()
    {
        var handler = CreateHandler();
        var context = CreateContext("OPTIONS", "/webdav");

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        context.Response.Headers["WWW-Authenticate"].ToString()
            .Should().Contain("Basic realm=");
    }

    [Fact]
    public async Task Options_WithValidAuth_ShouldAdvertiseDavCapabilities()
    {
        var handler = CreateHandler();
        var context = CreateContext("OPTIONS", "/webdav");
        AddBasicAuth(context, ValidUser, ValidPassword);

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Headers["DAV"].ToString().Should().Contain("1");
        context.Response.Headers["Allow"].ToString().Should().Contain("PROPFIND");
    }

    [Fact]
    public async Task Request_WithWrongPassword_ShouldReturn401()
    {
        var handler = CreateHandler();
        var context = CreateContext("PROPFIND", "/webdav");
        AddBasicAuth(context, ValidUser, "wrong-password");

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Fact]
    public async Task Propfind_Depth0_ShouldReturn207WithSelfEntry()
    {
        Directory.CreateDirectory(Path.Combine(_root, "docs"));
        File.WriteAllText(Path.Combine(_root, "docs", "readme.txt"), "hello");

        var handler = CreateHandler();
        var context = CreateContext("PROPFIND", "/webdav/docs");
        AddBasicAuth(context, ValidUser, ValidPassword);
        context.Request.Headers["Depth"] = "0";

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status207MultiStatus);
        context.Response.ContentType.Should().Contain("application/xml");

        var body = await ReadResponseBodyAsync(context);
        var doc = XDocument.Parse(body);
        var responses = doc.Descendants(XNamespace.Get("DAV:") + "response").ToList();
        responses.Should().ContainSingle("Depth 0 只返回自身");
        responses[0].Descendants(XNamespace.Get("DAV:") + "collection").Should().NotBeEmpty("目录必须标记为 collection");
    }

    [Fact]
    public async Task Propfind_Depth1_ShouldIncludeChildren()
    {
        Directory.CreateDirectory(Path.Combine(_root, "docs"));
        File.WriteAllText(Path.Combine(_root, "docs", "readme.txt"), "hello");
        File.WriteAllText(Path.Combine(_root, "docs", "notes.md"), "world");

        var handler = CreateHandler();
        var context = CreateContext("PROPFIND", "/webdav/docs");
        AddBasicAuth(context, ValidUser, ValidPassword);
        context.Request.Headers["Depth"] = "1";

        await handler.InvokeAsync(context);

        var body = await ReadResponseBodyAsync(context);
        var doc = XDocument.Parse(body);
        var responses = doc.Descendants(XNamespace.Get("DAV:") + "response").ToList();

        responses.Should().HaveCount(3, "自身 + 两个子文件");
        body.Should().Contain("readme.txt");
        body.Should().Contain("5", "文件条目必须带 contentlength");
    }

    [Fact]
    public async Task Propfind_MissingPath_ShouldReturn404()
    {
        var handler = CreateHandler();
        var context = CreateContext("PROPFIND", "/webdav/not-exist");
        AddBasicAuth(context, ValidUser, ValidPassword);

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Get_File_ShouldReturnContent()
    {
        File.WriteAllText(Path.Combine(_root, "hello.txt"), "文件内容");

        var handler = CreateHandler();
        var context = CreateContext("GET", "/webdav/hello.txt");
        AddBasicAuth(context, ValidUser, ValidPassword);

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        var body = await ReadResponseBodyAsync(context);
        body.Should().Be("文件内容");
    }

    [Fact]
    public async Task Put_File_ShouldCreateIt()
    {
        var body = new MemoryStream(Encoding.UTF8.GetBytes("上传内容"));
        var handler = CreateHandler();
        var context = CreateContext("PUT", "/webdav/upload/put.txt", body);
        AddBasicAuth(context, ValidUser, ValidPassword);

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status201Created);
        File.ReadAllText(Path.Combine(_root, "upload", "put.txt")).Should().Be("上传内容");
    }

    [Fact]
    public async Task Mkcol_ShouldCreateDirectory_AndConflictWhenExists()
    {
        var handler = CreateHandler();

        var context = CreateContext("MKCOL", "/webdav/newdir");
        AddBasicAuth(context, ValidUser, ValidPassword);
        await handler.InvokeAsync(context);
        context.Response.StatusCode.Should().Be(StatusCodes.Status201Created);
        Directory.Exists(Path.Combine(_root, "newdir")).Should().BeTrue();

        var context2 = CreateContext("MKCOL", "/webdav/newdir");
        AddBasicAuth(context2, ValidUser, ValidPassword);
        await handler.InvokeAsync(context2);
        context2.Response.StatusCode.Should().Be(StatusCodes.Status405MethodNotAllowed);
    }

    [Fact]
    public async Task Delete_FileAndDirectory_ShouldReturn204()
    {
        File.WriteAllText(Path.Combine(_root, "del.txt"), "x");
        Directory.CreateDirectory(Path.Combine(_root, "deldir"));
        var handler = CreateHandler();

        var context = CreateContext("DELETE", "/webdav/del.txt");
        AddBasicAuth(context, ValidUser, ValidPassword);
        await handler.InvokeAsync(context);
        context.Response.StatusCode.Should().Be(StatusCodes.Status204NoContent);
        File.Exists(Path.Combine(_root, "del.txt")).Should().BeFalse();

        var context2 = CreateContext("DELETE", "/webdav/deldir");
        AddBasicAuth(context2, ValidUser, ValidPassword);
        await handler.InvokeAsync(context2);
        context2.Response.StatusCode.Should().Be(StatusCodes.Status204NoContent);
        Directory.Exists(Path.Combine(_root, "deldir")).Should().BeFalse();
    }

    [Fact]
    public async Task Copy_ShouldDuplicateFile()
    {
        File.WriteAllText(Path.Combine(_root, "src.txt"), "内容");
        var handler = CreateHandler();
        var context = CreateContext("COPY", "/webdav/src.txt");
        AddBasicAuth(context, ValidUser, ValidPassword);
        context.Request.Headers["Destination"] = "/webdav/dst.txt";

        await handler.InvokeAsync(context);

        File.ReadAllText(Path.Combine(_root, "dst.txt")).Should().Be("内容");
        File.Exists(Path.Combine(_root, "src.txt")).Should().BeTrue("COPY 不删源");
    }

    [Fact]
    public async Task Move_ShouldRelocateFile()
    {
        File.WriteAllText(Path.Combine(_root, "src.txt"), "内容");
        var handler = CreateHandler();
        var context = CreateContext("MOVE", "/webdav/src.txt");
        AddBasicAuth(context, ValidUser, ValidPassword);
        context.Request.Headers["Destination"] = "/webdav/dst.txt";

        await handler.InvokeAsync(context);

        File.ReadAllText(Path.Combine(_root, "dst.txt")).Should().Be("内容");
        File.Exists(Path.Combine(_root, "src.txt")).Should().BeFalse("MOVE 删源");
    }

    [Fact]
    public async Task Lock_ShouldReturn501_NotFakeSupport()
    {
        var handler = CreateHandler();
        var context = CreateContext("LOCK", "/webdav/anything");
        AddBasicAuth(context, ValidUser, ValidPassword);

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status501NotImplemented);
    }

    [Theory]
    [InlineData("/webdav/../etc/passwd")]
    [InlineData("/webdav/..%2F..%2Fetc%2Fpasswd")]
    [InlineData("/webdav/sub/../../outside.txt")]
    public async Task PathTraversal_ShouldReturn400(string path)
    {
        var handler = CreateHandler();
        var context = CreateContext("GET", path);
        AddBasicAuth(context, ValidUser, ValidPassword);

        await handler.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest, "目录穿越必须拒绝");
    }

    [Fact]
    public void GetRelativePath_ShouldExtractAndRejectTraversal()
    {
        var handler = CreateHandler();

        handler.GetRelativePath("/webdav/a/b.txt").Should().Be(Path.Combine("a", "b.txt"));
        handler.GetRelativePath("/webdav").Should().Be(string.Empty);
        handler.GetRelativePath("/webdav/").Should().Be(string.Empty);
        handler.GetRelativePath("/webdav/../x").Should().BeNull();
        handler.GetRelativePath("/webdav/a/../../x").Should().BeNull();
        handler.GetRelativePath("/webdav/..%2F..%2Fetc%2Fpasswd").Should().BeNull("编码后的 .. 也必须拒绝");
        handler.GetRelativePath("/webdav/./x").Should().BeNull();
    }

    [Fact]
    public void BuildResponseElement_ShouldIncludeStandardProps()
    {
        var tempFile = Path.Combine(_root, "prop.txt");
        File.WriteAllText(tempFile, "12345");

        var element = WebDavHandler.BuildResponseElement(tempFile, "/webdav/prop.txt");
        var xml = element.ToString();

        xml.Should().Contain("getcontentlength");
        xml.Should().Contain("5");
        xml.Should().Contain("getlastmodified");
        xml.Should().Contain("text/plain");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { /* 临时目录清理失败不影响测试结果 */ }
        }
        GC.SuppressFinalize(this);
    }
}
