using System.Globalization;
using System.Reflection;
using System.Resources;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nexus.Shared.Constants;
using Nexus.Shared.Resources;

namespace Nexus.Tests.Unit.Localization;

/// <summary>
/// 后端本地化单元测试
/// 验证 IStringLocalizer 对所有错误码返回正确的中文和英文消息，
/// 以及 Accept-Language 头部解析逻辑。
/// **Validates: Requirements 7.2, 7.4**
/// </summary>
public class ErrorMessagesLocalizationTests : IDisposable
{
    private readonly IStringLocalizer<ErrorMessages> _localizer;
    private readonly CultureInfo _originalUICulture;
    private readonly CultureInfo _originalCulture;

    /// <summary>
    /// 所有 ErrorCodes 中定义的错误码常量及其对应的 .resx 键名
    /// 通过反射从 ErrorCodes 类中提取
    /// </summary>
    private static readonly Dictionary<string, string> AllErrorCodes = GetAllErrorCodes();

    /// <summary>
    /// 中文（zh-CN）错误消息的期望值映射
    /// 与 ErrorMessages.resx 中的值一一对应
    /// </summary>
    private static readonly Dictionary<string, string> ExpectedChineseMessages = new()
    {
        // 认证相关
        ["AUTH_INVALID_CREDENTIALS"] = "用户名或密码错误",
        ["AUTH_TOKEN_EXPIRED"] = "登录已过期，请重新登录",
        ["AUTH_ACCOUNT_LOCKED"] = "账号已被锁定，请联系管理员",
        ["AUTH_2FA_REQUIRED"] = "该账号已启用两步验证，请输入验证码",
        ["AUTH_2FA_INVALID"] = "两步验证码无效",
        ["AUTH_CAPTCHA_REQUIRED"] = "请输入验证码后继续登录",
        ["AUTH_CAPTCHA_INVALID"] = "验证码错误或已过期",
        ["AUTH_REGISTRATION_DISABLED"] = "系统已关闭用户注册",
        ["AUTH_USERNAME_EXISTS"] = "用户名已存在",
        ["AUTH_EMAIL_EXISTS"] = "邮箱已被注册",
        ["AUTH_WEAK_PASSWORD"] = "密码强度不足，请使用更复杂的密码",
        ["AUTH_UNAUTHORIZED"] = "未授权访问，请先登录",
        // 文件相关
        ["FILE_NOT_FOUND"] = "文件不存在或已被删除",
        ["FILE_TOO_LARGE"] = "文件大小超出限制",
        ["FILE_TYPE_NOT_ALLOWED"] = "不支持的文件类型",
        ["FILE_RESTORE_CONFLICT"] = "同名文件已存在，请先重命名或永久删除后再恢复",
        // 存储相关
        ["STORAGE_QUOTA_EXCEEDED"] = "存储空间不足，请清理文件或联系管理员扩容",
        // 配额相关
        ["QUOTA_SINGLE_FILE_LIMIT_EXCEEDED"] = "单个文件大小超出配额限制",
        ["QUOTA_INVALID_VALUE"] = "配额值无效",
        ["QUOTA_NOT_FOUND"] = "配额记录不存在",
        ["QUOTA_CANNOT_REDUCE_BELOW_USED"] = "无法将配额降低到已使用量以下",
        // 权限相关
        ["PERMISSION_DENIED"] = "权限不足，无法执行此操作",
        ["RESOURCE_PERMISSION_DENIED"] = "无权访问该资源",
        ["CANNOT_MODIFY_OWN_ROLE"] = "不能修改自己的角色",
        ["CANNOT_REVOKE_OWNER_PERMISSION"] = "不能撤销所有者的权限",
        ["FOLDER_NOT_FOUND"] = "文件夹不存在",
        ["NOT_FOLDER_OWNER"] = "您不是该文件夹的所有者",
        ["CANNOT_SET_PERMISSION_FOR_SELF"] = "不能为自己设置权限",
        // 安全相关
        ["PATH_TRAVERSAL_DETECTED"] = "检测到路径遍历攻击，请求已被拒绝",
        // 分享相关
        ["SHARE_LINK_EXPIRED"] = "分享链接已过期",
        ["SHARE_PASSWORD_REQUIRED"] = "该分享链接需要密码",
        ["SHARE_MAX_DOWNLOADS"] = "分享链接已达到最大下载次数",
        ["SHARE_NOT_FOUND"] = "分享链接不存在或已被取消",
        ["SHARE_PASSWORD_INVALID"] = "分享密码错误",
        // 用户相关
        ["USER_NOT_FOUND"] = "用户不存在",
        ["USER_INVALID_ROLE"] = "无效的用户角色",
        ["USER_INVALID_QUOTA"] = "无效的存储配额",
        ["USER_INVALID_LOCALE"] = "不支持的语言设置",
        // 终端相关
        ["TERM_001"] = "容器未运行，无法创建终端会话",
        ["TERM_002"] = "Docker 服务不可用",
        ["TERM_003"] = "终端会话不存在",
        ["TERM_004"] = "终端会话已关闭",
        ["TERM_005"] = "指定的 Shell 在容器中不可用",
        ["TERM_006"] = "权限不足，仅管理员可使用终端",
        ["TERM_007"] = "会话因空闲超时被关闭",
        // 系统错误
        ["INTERNAL_ERROR"] = "服务器内部错误，请稍后重试",
        // 通用错误
        ["NOT_FOUND"] = "资源不存在",
        ["CONFLICT"] = "资源冲突，可能已存在",
        ["INVALID_OPERATION"] = "当前状态不允许此操作",
        ["INVALID_ARGUMENT"] = "请求参数无效",
        // AI 助手
        ["AI_ASSISTANT_CONFIG_INVALID"] = "AI 助手配置无效",
        ["AI_ASSISTANT_NOT_CONFIGURED"] = "AI 助手尚未配置或未启用",
        ["AI_ASSISTANT_UPSTREAM_ERROR"] = "模型服务调用失败",
    };

    /// <summary>
    /// 英文（en）错误消息的期望值映射
    /// 与 ErrorMessages.en.resx 中的值一一对应
    /// </summary>
    private static readonly Dictionary<string, string> ExpectedEnglishMessages = new()
    {
        // 认证相关
        ["AUTH_INVALID_CREDENTIALS"] = "Invalid username or password",
        ["AUTH_TOKEN_EXPIRED"] = "Session expired, please log in again",
        ["AUTH_ACCOUNT_LOCKED"] = "Account has been locked, please contact the administrator",
        ["AUTH_2FA_REQUIRED"] = "Two-factor authentication is enabled for this account, please enter your code",
        ["AUTH_2FA_INVALID"] = "Invalid two-factor code",
        ["AUTH_CAPTCHA_REQUIRED"] = "Complete the verification to continue",
        ["AUTH_CAPTCHA_INVALID"] = "Verification is invalid or expired",
        ["AUTH_REGISTRATION_DISABLED"] = "User registration is disabled",
        ["AUTH_USERNAME_EXISTS"] = "Username already exists",
        ["AUTH_EMAIL_EXISTS"] = "Email address is already registered",
        ["AUTH_WEAK_PASSWORD"] = "Password is too weak, please use a stronger password",
        ["AUTH_UNAUTHORIZED"] = "Unauthorized access, please log in first",
        // 文件相关
        ["FILE_NOT_FOUND"] = "File not found or has been deleted",
        ["FILE_TOO_LARGE"] = "File size exceeds the limit",
        ["FILE_TYPE_NOT_ALLOWED"] = "File type is not allowed",
        ["FILE_RESTORE_CONFLICT"] = "A file with the same name already exists; rename or permanently delete it before restoring",
        // 存储相关
        ["STORAGE_QUOTA_EXCEEDED"] = "Insufficient storage space, please free up space or contact the administrator",
        // 配额相关
        ["QUOTA_SINGLE_FILE_LIMIT_EXCEEDED"] = "Single file size exceeds the quota limit",
        ["QUOTA_INVALID_VALUE"] = "Invalid quota value",
        ["QUOTA_NOT_FOUND"] = "Quota record not found",
        ["QUOTA_CANNOT_REDUCE_BELOW_USED"] = "Cannot reduce quota below the current usage",
        // 权限相关
        ["PERMISSION_DENIED"] = "Permission denied, unable to perform this action",
        ["RESOURCE_PERMISSION_DENIED"] = "No permission to access this resource",
        ["CANNOT_MODIFY_OWN_ROLE"] = "Cannot modify your own role",
        ["CANNOT_REVOKE_OWNER_PERMISSION"] = "Cannot revoke the owner's permission",
        ["FOLDER_NOT_FOUND"] = "Folder not found",
        ["NOT_FOLDER_OWNER"] = "You are not the owner of this folder",
        ["CANNOT_SET_PERMISSION_FOR_SELF"] = "Cannot set permissions for yourself",
        // 安全相关
        ["PATH_TRAVERSAL_DETECTED"] = "Path traversal attack detected, request has been denied",
        // 分享相关
        ["SHARE_LINK_EXPIRED"] = "Share link has expired",
        ["SHARE_PASSWORD_REQUIRED"] = "This share link requires a password",
        ["SHARE_MAX_DOWNLOADS"] = "Share link has reached the maximum number of downloads",
        ["SHARE_NOT_FOUND"] = "Share link not found or has been cancelled",
        ["SHARE_PASSWORD_INVALID"] = "Incorrect share password",
        // 用户相关
        ["USER_NOT_FOUND"] = "User not found",
        ["USER_INVALID_ROLE"] = "Invalid user role",
        ["USER_INVALID_QUOTA"] = "Invalid storage quota",
        ["USER_INVALID_LOCALE"] = "Unsupported language setting",
        // 终端相关
        ["TERM_001"] = "Container is not running, unable to create terminal session",
        ["TERM_002"] = "Docker service is unavailable",
        ["TERM_003"] = "Terminal session not found",
        ["TERM_004"] = "Terminal session has been closed",
        ["TERM_005"] = "Specified shell is not available in the container",
        ["TERM_006"] = "Permission denied, only administrators can use the terminal",
        ["TERM_007"] = "Session closed due to idle timeout",
        // 系统错误
        ["INTERNAL_ERROR"] = "Internal server error, please try again later",
        // Generic errors
        ["NOT_FOUND"] = "Resource not found",
        ["CONFLICT"] = "Resource conflict, it may already exist",
        ["INVALID_OPERATION"] = "Operation not allowed in the current state",
        ["INVALID_ARGUMENT"] = "Invalid request argument",
        // AI assistant
        ["AI_ASSISTANT_CONFIG_INVALID"] = "Invalid AI assistant configuration",
        ["AI_ASSISTANT_NOT_CONFIGURED"] = "AI assistant is not configured or enabled",
        ["AI_ASSISTANT_UPSTREAM_ERROR"] = "Model service request failed",
    };

    public ErrorMessagesLocalizationTests()
    {
        // 保存原始文化信息，测试结束后恢复
        _originalUICulture = CultureInfo.CurrentUICulture;
        _originalCulture = CultureInfo.CurrentCulture;

        // 使用 ResourceManagerStringLocalizerFactory 创建 localizer
        // 注意：ResourcesPath 设为空字符串，因为 ErrorMessages 标记类已在 Resources 命名空间中，
        // 嵌入资源的完整名称为 "Nexus.Shared.Resources.ErrorMessages"，
        // 与标记类的完整类型名 "Nexus.Shared.Resources.ErrorMessages" 完全一致。
        // 如果设置 ResourcesPath = "Resources"，factory 会在类型名中额外插入 "Resources" 前缀，
        // 导致查找 "Nexus.Shared.Resources.Resources.ErrorMessages"，从而找不到资源。
        var factory = new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions { ResourcesPath = string.Empty }),
            NullLoggerFactory.Instance);

        _localizer = new StringLocalizer<ErrorMessages>(factory);
    }

    public void Dispose()
    {
        // 恢复原始文化信息，避免影响其他测试
        CultureInfo.CurrentUICulture = _originalUICulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    #region 辅助方法

    /// <summary>
    /// 通过反射获取 ErrorCodes 类中所有 public const string 字段
    /// 返回字段名到错误码值的映射
    /// </summary>
    private static Dictionary<string, string> GetAllErrorCodes()
    {
        var fields = typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string));

        var result = new Dictionary<string, string>();
        foreach (var field in fields)
        {
            var value = (string)field.GetRawConstantValue()!;
            result[field.Name] = value;
        }
        return result;
    }

    /// <summary>
    /// 设置当前线程的 UI 文化信息
    /// </summary>
    private static void SetCulture(string cultureName)
    {
        var culture = new CultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }

    #endregion

    #region ErrorCodes 完整性验证

    /// <summary>
    /// 验证测试数据覆盖了所有 ErrorCodes 中定义的错误码
    /// 确保新增错误码时不会遗漏测试
    /// </summary>
    [Fact]
    public void AllErrorCodes_ShouldBeCoveredInChineseExpectedMessages()
    {
        // Arrange
        var errorCodeValues = AllErrorCodes.Values.ToHashSet();
        var coveredCodes = ExpectedChineseMessages.Keys.ToHashSet();

        // Act & Assert
        errorCodeValues.Should().BeSubsetOf(coveredCodes,
            "所有 ErrorCodes 中定义的错误码都应在中文期望消息映射中有对应条目");
    }

    /// <summary>
    /// 验证测试数据覆盖了所有 ErrorCodes 中定义的错误码（英文）
    /// </summary>
    [Fact]
    public void AllErrorCodes_ShouldBeCoveredInEnglishExpectedMessages()
    {
        // Arrange
        var errorCodeValues = AllErrorCodes.Values.ToHashSet();
        var coveredCodes = ExpectedEnglishMessages.Keys.ToHashSet();

        // Act & Assert
        errorCodeValues.Should().BeSubsetOf(coveredCodes,
            "所有 ErrorCodes 中定义的错误码都应在英文期望消息映射中有对应条目");
    }

    /// <summary>
    /// 验证中文和英文期望消息映射的键集合完全一致
    /// </summary>
    [Fact]
    public void ChineseAndEnglishExpectedMessages_ShouldHaveSameKeys()
    {
        // Act & Assert
        ExpectedChineseMessages.Keys.Should().BeEquivalentTo(ExpectedEnglishMessages.Keys,
            "中文和英文期望消息映射应包含完全相同的错误码键集合");
    }

    #endregion

    #region IStringLocalizer 中文消息测试

    /// <summary>
    /// 验证 IStringLocalizer 在 zh-CN 文化下对所有错误码返回正确的中文消息
    /// 使用 Theory + MemberData 遍历所有错误码
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllErrorCodeTestData))]
    public void Localizer_ZhCN_ReturnsCorrectChineseMessage(string fieldName, string errorCode)
    {
        // Arrange
        SetCulture("zh-CN");
        var expectedMessage = ExpectedChineseMessages[errorCode];

        // Act
        var localizedString = _localizer[errorCode];

        // Assert
        localizedString.ResourceNotFound.Should().BeFalse(
            $"错误码 '{errorCode}'（字段 {fieldName}）在 zh-CN 资源文件中应存在对应翻译");
        localizedString.Value.Should().Be(expectedMessage,
            $"错误码 '{errorCode}'（字段 {fieldName}）的中文翻译应与期望值匹配");
    }

    /// <summary>
    /// 验证 zh-CN 文化下所有错误码的消息都不为空
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllErrorCodeTestData))]
    public void Localizer_ZhCN_ReturnsNonEmptyMessage(string fieldName, string errorCode)
    {
        // Arrange
        SetCulture("zh-CN");

        // Act
        var localizedString = _localizer[errorCode];

        // Assert
        localizedString.Value.Should().NotBeNullOrWhiteSpace(
            $"错误码 '{errorCode}'（字段 {fieldName}）在 zh-CN 下的消息不应为空");
    }

    /// <summary>
    /// 验证 zh-CN 文化下所有错误码的消息都包含中文字符
    /// 确保不会意外返回英文消息
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllErrorCodeTestData))]
    public void Localizer_ZhCN_MessageContainsChineseCharacters(string fieldName, string errorCode)
    {
        // Arrange
        SetCulture("zh-CN");

        // Act
        var localizedString = _localizer[errorCode];

        // Assert - 中文消息应包含至少一个中文字符
        localizedString.Value.Should().MatchRegex(@"[\u4e00-\u9fff]",
            $"错误码 '{errorCode}'（字段 {fieldName}）在 zh-CN 下的消息应包含中文字符");
    }

    #endregion

    #region IStringLocalizer 英文消息测试

    /// <summary>
    /// 验证 IStringLocalizer 在 en 文化下对所有错误码返回正确的英文消息
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllErrorCodeTestData))]
    public void Localizer_En_ReturnsCorrectEnglishMessage(string fieldName, string errorCode)
    {
        // Arrange
        SetCulture("en");
        var expectedMessage = ExpectedEnglishMessages[errorCode];

        // Act
        var localizedString = _localizer[errorCode];

        // Assert
        localizedString.ResourceNotFound.Should().BeFalse(
            $"错误码 '{errorCode}'（字段 {fieldName}）在 en 资源文件中应存在对应翻译");
        localizedString.Value.Should().Be(expectedMessage,
            $"错误码 '{errorCode}'（字段 {fieldName}）的英文翻译应与期望值匹配");
    }

    /// <summary>
    /// 验证 en 文化下所有错误码的消息都不为空
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllErrorCodeTestData))]
    public void Localizer_En_ReturnsNonEmptyMessage(string fieldName, string errorCode)
    {
        // Arrange
        SetCulture("en");

        // Act
        var localizedString = _localizer[errorCode];

        // Assert
        localizedString.Value.Should().NotBeNullOrWhiteSpace(
            $"错误码 '{errorCode}'（字段 {fieldName}）在 en 下的消息不应为空");
    }

    /// <summary>
    /// 验证 en 文化下所有错误码的消息只包含 ASCII 字符（不含中文）
    /// 确保不会意外返回中文消息
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllErrorCodeTestData))]
    public void Localizer_En_MessageContainsOnlyAsciiCharacters(string fieldName, string errorCode)
    {
        // Arrange
        SetCulture("en");

        // Act
        var localizedString = _localizer[errorCode];

        // Assert - 英文消息不应包含中文字符
        localizedString.Value.Should().NotMatchRegex(@"[\u4e00-\u9fff]",
            $"错误码 '{errorCode}'（字段 {fieldName}）在 en 下的消息不应包含中文字符");
    }

    #endregion

    #region 中英文消息差异性验证

    /// <summary>
    /// 验证同一错误码在中文和英文下返回不同的消息
    /// 确保翻译确实生效，而非两种语言返回相同文本
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllErrorCodeTestData))]
    public void Localizer_ZhCNAndEn_ReturnDifferentMessages(string fieldName, string errorCode)
    {
        // Arrange & Act - 获取中文消息
        SetCulture("zh-CN");
        var chineseMessage = _localizer[errorCode].Value;

        // Act - 获取英文消息
        SetCulture("en");
        var englishMessage = _localizer[errorCode].Value;

        // Assert
        chineseMessage.Should().NotBe(englishMessage,
            $"错误码 '{errorCode}'（字段 {fieldName}）的中文和英文消息应不同");
    }

    #endregion

    #region Accept-Language 头部解析测试

    /// <summary>
    /// 验证 RequestLocalizationOptions 配置正确的支持文化列表
    /// </summary>
    [Fact]
    public void RequestLocalizationOptions_ShouldHaveCorrectSupportedCultures()
    {
        // Arrange
        var options = new RequestLocalizationOptions();
        var supportedCultures = new[] { "zh-CN", "en" };
        options.SetDefaultCulture("zh-CN");
        options.AddSupportedCultures(supportedCultures);
        options.AddSupportedUICultures(supportedCultures);

        // Assert
        options.SupportedCultures.Should().HaveCount(2);
        options.SupportedCultures!.Select(c => c.Name)
            .Should().Contain("zh-CN")
            .And.Contain("en");

        options.SupportedUICultures.Should().HaveCount(2);
        options.SupportedUICultures!.Select(c => c.Name)
            .Should().Contain("zh-CN")
            .And.Contain("en");
    }

    /// <summary>
    /// 验证默认文化为 zh-CN
    /// </summary>
    [Fact]
    public void RequestLocalizationOptions_DefaultCulture_ShouldBeZhCN()
    {
        // Arrange
        var options = new RequestLocalizationOptions();
        options.SetDefaultCulture("zh-CN");

        // Assert
        options.DefaultRequestCulture.Culture.Name.Should().Be("zh-CN");
        options.DefaultRequestCulture.UICulture.Name.Should().Be("zh-CN");
    }

    /// <summary>
    /// 验证 AcceptLanguageHeaderRequestCultureProvider 能正确解析 zh-CN
    /// </summary>
    [Fact]
    public async Task AcceptLanguageProvider_ZhCN_ReturnsZhCN()
    {
        // Arrange
        var provider = new AcceptLanguageHeaderRequestCultureProvider();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.AcceptLanguage = "zh-CN,zh;q=0.9,en;q=0.8";

        // Act
        var result = await provider.DetermineProviderCultureResult(httpContext);

        // Assert
        result.Should().NotBeNull();
        result!.Cultures.Should().Contain("zh-CN");
    }

    /// <summary>
    /// 验证 AcceptLanguageHeaderRequestCultureProvider 能正确解析 en
    /// </summary>
    [Fact]
    public async Task AcceptLanguageProvider_En_ReturnsEn()
    {
        // Arrange
        var provider = new AcceptLanguageHeaderRequestCultureProvider();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.AcceptLanguage = "en,en-US;q=0.9";

        // Act
        var result = await provider.DetermineProviderCultureResult(httpContext);

        // Assert
        result.Should().NotBeNull();
        result!.Cultures.Should().Contain("en");
    }

    /// <summary>
    /// 验证 AcceptLanguageHeaderRequestCultureProvider 在无头部时返回 null
    /// 此时应由 RequestLocalizationMiddleware 回退到默认文化
    /// </summary>
    [Fact]
    public async Task AcceptLanguageProvider_NoHeader_ReturnsNull()
    {
        // Arrange
        var provider = new AcceptLanguageHeaderRequestCultureProvider();
        var httpContext = new DefaultHttpContext();
        // 不设置 Accept-Language 头部

        // Act
        var result = await provider.DetermineProviderCultureResult(httpContext);

        // Assert
        result.Should().BeNull(
            "无 Accept-Language 头部时应返回 null，由中间件回退到默认文化");
    }

    /// <summary>
    /// 验证 AcceptLanguageHeaderRequestCultureProvider 解析带权重的复杂头部
    /// </summary>
    [Fact]
    public async Task AcceptLanguageProvider_ComplexHeader_ParsesCorrectly()
    {
        // Arrange
        var provider = new AcceptLanguageHeaderRequestCultureProvider();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.AcceptLanguage = "en-US,en;q=0.9,zh-CN;q=0.8,zh;q=0.7";

        // Act
        var result = await provider.DetermineProviderCultureResult(httpContext);

        // Assert
        result.Should().NotBeNull();
        // 第一个语言应该是 en-US（最高优先级）
        result!.Cultures.First().Value.Should().Be("en-US");
    }

    /// <summary>
    /// 验证 AcceptLanguageHeaderRequestCultureProvider 解析仅包含不支持语言的头部
    /// Provider 仍会返回解析结果，由 RequestLocalizationMiddleware 判断是否支持
    /// </summary>
    [Fact]
    public async Task AcceptLanguageProvider_UnsupportedLanguage_ReturnsParseResult()
    {
        // Arrange
        var provider = new AcceptLanguageHeaderRequestCultureProvider();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.AcceptLanguage = "fr-FR,fr;q=0.9,de;q=0.8";

        // Act
        var result = await provider.DetermineProviderCultureResult(httpContext);

        // Assert
        result.Should().NotBeNull(
            "Provider 应返回解析结果，即使语言不在支持列表中");
        result!.Cultures.First().Value.Should().Be("fr-FR");
    }

    #endregion

    #region 不支持语言的回退测试

    /// <summary>
    /// 验证不支持的语言回退到默认语言（zh-CN）的消息
    /// 当 CultureInfo 设置为不支持的语言时，ResourceManager 应回退到默认资源文件
    /// </summary>
    [Theory]
    [InlineData("fr")]
    [InlineData("de")]
    [InlineData("ja")]
    [InlineData("ko")]
    [InlineData("es")]
    public void Localizer_UnsupportedCulture_FallsBackToDefaultZhCN(string unsupportedCulture)
    {
        // Arrange
        SetCulture(unsupportedCulture);
        var testErrorCode = ErrorCodes.AuthInvalidCredentials;
        var expectedZhCNMessage = ExpectedChineseMessages[testErrorCode];

        // Act
        var localizedString = _localizer[testErrorCode];

        // Assert - 应回退到默认资源文件（zh-CN）
        localizedString.ResourceNotFound.Should().BeFalse(
            $"不支持的语言 '{unsupportedCulture}' 应回退到默认资源文件");
        localizedString.Value.Should().Be(expectedZhCNMessage,
            $"不支持的语言 '{unsupportedCulture}' 应回退到 zh-CN 的消息");
    }

    /// <summary>
    /// 验证不存在的错误码返回 ResourceNotFound = true
    /// </summary>
    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en")]
    public void Localizer_NonExistentErrorCode_ReturnsResourceNotFound(string culture)
    {
        // Arrange
        SetCulture(culture);
        var nonExistentCode = "NON_EXISTENT_ERROR_CODE";

        // Act
        var localizedString = _localizer[nonExistentCode];

        // Assert
        localizedString.ResourceNotFound.Should().BeTrue(
            $"不存在的错误码 '{nonExistentCode}' 在 {culture} 下应标记为 ResourceNotFound");
        // 当资源未找到时，Value 应等于键名本身
        localizedString.Value.Should().Be(nonExistentCode);
    }

    #endregion

    #region .resx 资源文件完整性测试

    /// <summary>
    /// 验证 zh-CN 资源文件包含所有 ErrorCodes 中定义的错误码
    /// </summary>
    [Fact]
    public void ResxZhCN_ShouldContainAllErrorCodes()
    {
        // Arrange
        SetCulture("zh-CN");

        // Act & Assert
        foreach (var (fieldName, errorCode) in AllErrorCodes)
        {
            var localizedString = _localizer[errorCode];
            localizedString.ResourceNotFound.Should().BeFalse(
                $"zh-CN 资源文件应包含错误码 '{errorCode}'（字段 {fieldName}）的翻译");
        }
    }

    /// <summary>
    /// 验证 en 资源文件包含所有 ErrorCodes 中定义的错误码
    /// </summary>
    [Fact]
    public void ResxEn_ShouldContainAllErrorCodes()
    {
        // Arrange
        SetCulture("en");

        // Act & Assert
        foreach (var (fieldName, errorCode) in AllErrorCodes)
        {
            var localizedString = _localizer[errorCode];
            localizedString.ResourceNotFound.Should().BeFalse(
                $"en 资源文件应包含错误码 '{errorCode}'（字段 {fieldName}）的翻译");
        }
    }

    #endregion

    #region MemberData 数据源

    /// <summary>
    /// 提供所有错误码的测试数据（字段名 + 错误码值）
    /// </summary>
    public static TheoryData<string, string> GetAllErrorCodeTestData()
    {
        var data = new TheoryData<string, string>();
        foreach (var (fieldName, errorCode) in GetAllErrorCodes())
        {
            data.Add(fieldName, errorCode);
        }
        return data;
    }

    #endregion
}
