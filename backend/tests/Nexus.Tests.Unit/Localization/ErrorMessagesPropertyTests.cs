using System.Globalization;
using System.Reflection;
using FsCheck;
using FsCheck.Fluent;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nexus.Shared.Constants;
using Nexus.Shared.Resources;

namespace Nexus.Tests.Unit.Localization;

/// <summary>
/// 后端错误消息本地化属性测试
/// 
/// Feature: internationalization, Property 13: 后端错误消息本地化
/// 
/// 正确性属性：
/// 对于任意已定义的错误码和任意支持的 Locale，Backend_Localizer 应返回该 Locale 资源文件中对应的错误消息。
/// 消息不为空且 ResourceNotFound 为 false。
/// 
/// **Validates: Requirements 7.2**
/// </summary>
public class ErrorMessagesPropertyTests : IDisposable
{
    private readonly IStringLocalizer<ErrorMessages> _localizer;
    private readonly CultureInfo _originalUICulture;
    private readonly CultureInfo _originalCulture;

    /// <summary>
    /// 支持的 Locale 列表
    /// </summary>
    private static readonly string[] SupportedLocales = ["zh-CN", "en"];

    /// <summary>
    /// 通过反射从 ErrorCodes 类中提取所有已定义的错误码值
    /// </summary>
    private static readonly string[] AllErrorCodeValues = GetAllErrorCodeValues();

    /// <summary>
    /// FsCheck 配置：至少运行 200 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(200);

    public ErrorMessagesPropertyTests()
    {
        // 保存原始文化信息，测试结束后恢复
        _originalUICulture = CultureInfo.CurrentUICulture;
        _originalCulture = CultureInfo.CurrentCulture;

        // 使用 ResourceManagerStringLocalizerFactory 创建 localizer
        // ResourcesPath 设为空字符串，因为 ErrorMessages 标记类已在 Resources 命名空间中，
        // 嵌入资源的完整名称为 "Nexus.Shared.Resources.ErrorMessages"，
        // 与标记类的完整类型名完全一致。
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
    /// 通过反射获取 ErrorCodes 类中所有 public const string 字段的值
    /// </summary>
    private static string[] GetAllErrorCodeValues()
    {
        return typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToArray();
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

    #region Property 13: 后端错误消息本地化

    /// <summary>
    /// Feature: internationalization, Property 13: 后端错误消息本地化
    /// 
    /// 属性：对于任意已定义的错误码和任意支持的 Locale，
    /// Backend_Localizer 应返回该 Locale 资源文件中对应的错误消息，
    /// 且消息不为空、ResourceNotFound 为 false。
    /// 
    /// 使用 FsCheck 随机生成错误码和 Locale 的组合，至少运行 200 次迭代。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public void Localizer_ShouldReturnLocalizedMessage_ForAnyErrorCodeAndLocale()
    {
        // 构建自定义生成器：从已定义的错误码和支持的 Locale 中随机选择组合
        var errorCodeGen = Gen.Elements(AllErrorCodeValues);
        var localeGen = Gen.Elements(SupportedLocales);
        var pairGen = Gen.Zip(errorCodeGen, localeGen);
        var pairArb = Arb.From(pairGen);

        // 定义属性：对于任意 (errorCode, locale) 组合，localizer 应返回有效的本地化消息
        var property = Prop.ForAll(pairArb, pair =>
        {
            var (errorCode, locale) = pair;

            // 设置当前线程文化为随机选择的 Locale
            SetCulture(locale);

            // 通过 IStringLocalizer 获取本地化消息
            var localizedString = _localizer[errorCode];

            // 验证三个核心属性：
            // 1. 资源应被找到（ResourceNotFound 为 false）
            var resourceFound = !localizedString.ResourceNotFound;
            // 2. 消息值不应为 null 或空白
            var messageNotEmpty = !string.IsNullOrWhiteSpace(localizedString.Value);
            // 3. 消息值不应等于键名本身（等于键名意味着回退到了键名，即未找到翻译）
            var messageNotEqualToKey = localizedString.Value != errorCode;

            return Prop.Label(
                resourceFound && messageNotEmpty && messageNotEqualToKey,
                $"错误码 '{errorCode}' 在 Locale '{locale}' 下应返回有效的本地化消息。" +
                $"ResourceNotFound={localizedString.ResourceNotFound}, " +
                $"Value='{localizedString.Value}'");
        });

        // 运行属性测试，至少 200 次迭代，失败时抛出异常
        Check.One(nameof(Localizer_ShouldReturnLocalizedMessage_ForAnyErrorCodeAndLocale),
            PbtConfig, property);
    }

    /// <summary>
    /// Feature: internationalization, Property 13: 后端错误消息本地化（补充属性）
    /// 
    /// 属性：对于任意已定义的错误码，不同 Locale 下返回的消息应不同。
    /// 即 zh-CN 和 en 的翻译文本应有区别，确保翻译确实生效。
    /// 
    /// 使用 FsCheck 随机选择错误码，至少运行 200 次迭代。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public void Localizer_DifferentLocales_ShouldReturnDifferentMessages()
    {
        var errorCodeArb = Arb.From(Gen.Elements(AllErrorCodeValues));

        var property = Prop.ForAll(errorCodeArb, errorCode =>
        {
            // 获取 zh-CN 消息
            SetCulture("zh-CN");
            var zhMessage = _localizer[errorCode].Value;

            // 获取 en 消息
            SetCulture("en");
            var enMessage = _localizer[errorCode].Value;

            // 中文和英文消息应不同
            return Prop.Label(
                zhMessage != enMessage,
                $"错误码 '{errorCode}' 的中文消息 '{zhMessage}' 和英文消息 '{enMessage}' 应不同");
        });

        Check.One(nameof(Localizer_DifferentLocales_ShouldReturnDifferentMessages),
            PbtConfig, property);
    }

    /// <summary>
    /// Feature: internationalization, Property 13: 后端错误消息本地化（语言特征验证）
    /// 
    /// 属性：对于任意已定义的错误码，zh-CN Locale 下返回的消息应包含中文字符，
    /// en Locale 下返回的消息不应包含中文字符。
    /// 这确保了 Localizer 确实根据 Locale 返回了正确语言的消息。
    /// 
    /// 使用 FsCheck 随机选择错误码，至少运行 200 次迭代。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public void Localizer_ShouldReturnCorrectLanguageCharacters()
    {
        var errorCodeArb = Arb.From(Gen.Elements(AllErrorCodeValues));

        var property = Prop.ForAll(errorCodeArb, errorCode =>
        {
            // 验证 zh-CN 消息包含中文字符
            SetCulture("zh-CN");
            var zhMessage = _localizer[errorCode].Value;
            var zhContainsChinese = System.Text.RegularExpressions.Regex.IsMatch(
                zhMessage, @"[\u4e00-\u9fff]");

            // 验证 en 消息不包含中文字符
            SetCulture("en");
            var enMessage = _localizer[errorCode].Value;
            var enNoChinese = !System.Text.RegularExpressions.Regex.IsMatch(
                enMessage, @"[\u4e00-\u9fff]");

            return Prop.Label(
                zhContainsChinese && enNoChinese,
                $"错误码 '{errorCode}': " +
                $"zh-CN 消息 '{zhMessage}' 应含中文字符(={zhContainsChinese}), " +
                $"en 消息 '{enMessage}' 不应含中文字符(={enNoChinese})");
        });

        Check.One(nameof(Localizer_ShouldReturnCorrectLanguageCharacters),
            PbtConfig, property);
    }

    #endregion

    #region Property 14: 后端不支持语言的回退

    /// <summary>
    /// 不支持的语言标识符列表
    /// 这些语言在系统中没有对应的 .resx 资源文件，应回退到默认语言 zh-CN
    /// </summary>
    private static readonly string[] UnsupportedLocales =
    [
        "fr", "de", "ja", "ko", "es", "pt", "ru", "ar", "hi", "th",
        "it", "nl", "sv", "pl", "tr", "vi", "id", "ms", "uk", "cs",
        "fi", "da", "nb", "el", "he", "ro", "hu", "sk", "bg", "hr",
        "fr-FR", "de-DE", "ja-JP", "ko-KR", "es-ES", "pt-BR", "ru-RU",
        "ar-SA", "hi-IN", "th-TH", "zh-TW", "zh-HK"
    ];

    /// <summary>
    /// Feature: internationalization, Property 14: 后端不支持语言的回退
    /// 
    /// 属性：对于任意不支持的语言标识符和任意错误码，
    /// Backend_Localizer 应返回默认语言（zh-CN）的错误消息。
    /// 即不支持语言下获取的消息应与 zh-CN 下获取的消息完全一致。
    /// 
    /// 使用 FsCheck 随机生成不支持的语言标识符和错误码的组合，至少运行 200 次迭代。
    /// 
    /// **Validates: Requirements 7.3**
    /// </summary>
    [Fact]
    public void Localizer_UnsupportedLocale_ShouldFallbackToDefaultZhCN()
    {
        // 构建自定义生成器：从不支持的语言标识符和已定义的错误码中随机选择组合
        var unsupportedLocaleGen = Gen.Elements(UnsupportedLocales);
        var errorCodeGen = Gen.Elements(AllErrorCodeValues);
        var pairGen = Gen.Zip(unsupportedLocaleGen, errorCodeGen);
        var pairArb = Arb.From(pairGen);

        // 定义属性：对于任意 (unsupportedLocale, errorCode) 组合，
        // localizer 应回退到 zh-CN 的消息
        var property = Prop.ForAll(pairArb, pair =>
        {
            var (unsupportedLocale, errorCode) = pair;

            // 先获取默认语言 zh-CN 下的消息作为基准
            SetCulture("zh-CN");
            var zhCNMessage = _localizer[errorCode].Value;

            // 设置为不支持的语言，获取回退后的消息
            SetCulture(unsupportedLocale);
            var fallbackMessage = _localizer[errorCode].Value;

            // 验证：不支持语言下的消息应与 zh-CN 完全一致
            var messagesMatch = fallbackMessage == zhCNMessage;

            return Prop.Label(
                messagesMatch,
                $"错误码 '{errorCode}' 在不支持的 Locale '{unsupportedLocale}' 下应回退到 zh-CN 消息。" +
                $"期望: '{zhCNMessage}', 实际: '{fallbackMessage}'");
        });

        // 运行属性测试，至少 200 次迭代，失败时抛出异常
        Check.One(nameof(Localizer_UnsupportedLocale_ShouldFallbackToDefaultZhCN),
            PbtConfig, property);
    }

    /// <summary>
    /// Feature: internationalization, Property 14: 后端不支持语言的回退（资源查找验证）
    /// 
    /// 属性：对于任意不支持的语言标识符和任意错误码，
    /// Backend_Localizer 返回的消息应满足：ResourceNotFound 为 false，消息不为空，
    /// 且消息不等于键名本身（确保确实找到了翻译而非回退到键名）。
    /// 
    /// 使用 FsCheck 随机生成不支持的语言标识符和错误码的组合，至少运行 200 次迭代。
    /// 
    /// **Validates: Requirements 7.3**
    /// </summary>
    [Fact]
    public void Localizer_UnsupportedLocale_ShouldReturnValidMessage()
    {
        // 构建自定义生成器
        var unsupportedLocaleGen = Gen.Elements(UnsupportedLocales);
        var errorCodeGen = Gen.Elements(AllErrorCodeValues);
        var pairGen = Gen.Zip(unsupportedLocaleGen, errorCodeGen);
        var pairArb = Arb.From(pairGen);

        // 定义属性：不支持语言下的消息应是有效的（非空、非键名、资源已找到）
        var property = Prop.ForAll(pairArb, pair =>
        {
            var (unsupportedLocale, errorCode) = pair;

            // 设置为不支持的语言
            SetCulture(unsupportedLocale);
            var localizedString = _localizer[errorCode];

            // 验证三个核心属性：
            // 1. 资源应被找到（ResourceNotFound 为 false）
            var resourceFound = !localizedString.ResourceNotFound;
            // 2. 消息值不应为 null 或空白
            var messageNotEmpty = !string.IsNullOrWhiteSpace(localizedString.Value);
            // 3. 消息值不应等于键名本身（等于键名意味着未找到翻译）
            var messageNotEqualToKey = localizedString.Value != errorCode;

            return Prop.Label(
                resourceFound && messageNotEmpty && messageNotEqualToKey,
                $"错误码 '{errorCode}' 在不支持的 Locale '{unsupportedLocale}' 下应返回有效的回退消息。" +
                $"ResourceNotFound={localizedString.ResourceNotFound}, " +
                $"Value='{localizedString.Value}'");
        });

        // 运行属性测试，至少 200 次迭代，失败时抛出异常
        Check.One(nameof(Localizer_UnsupportedLocale_ShouldReturnValidMessage),
            PbtConfig, property);
    }

    /// <summary>
    /// Feature: internationalization, Property 14: 后端不支持语言的回退（中文字符验证）
    /// 
    /// 属性：对于任意不支持的语言标识符和任意错误码，
    /// Backend_Localizer 返回的回退消息应包含中文字符，
    /// 因为默认语言 zh-CN 的消息均为中文。
    /// 这进一步验证了回退确实使用了 zh-CN 资源。
    /// 
    /// 使用 FsCheck 随机生成不支持的语言标识符和错误码的组合，至少运行 200 次迭代。
    /// 
    /// **Validates: Requirements 7.3**
    /// </summary>
    [Fact]
    public void Localizer_UnsupportedLocale_FallbackMessage_ShouldContainChineseCharacters()
    {
        // 构建自定义生成器
        var unsupportedLocaleGen = Gen.Elements(UnsupportedLocales);
        var errorCodeGen = Gen.Elements(AllErrorCodeValues);
        var pairGen = Gen.Zip(unsupportedLocaleGen, errorCodeGen);
        var pairArb = Arb.From(pairGen);

        // 定义属性：不支持语言下的回退消息应包含中文字符（证明回退到了 zh-CN）
        var property = Prop.ForAll(pairArb, pair =>
        {
            var (unsupportedLocale, errorCode) = pair;

            // 设置为不支持的语言
            SetCulture(unsupportedLocale);
            var fallbackMessage = _localizer[errorCode].Value;

            // 验证回退消息包含中文字符（Unicode 范围 \u4e00-\u9fff）
            var containsChinese = System.Text.RegularExpressions.Regex.IsMatch(
                fallbackMessage, @"[\u4e00-\u9fff]");

            return Prop.Label(
                containsChinese,
                $"错误码 '{errorCode}' 在不支持的 Locale '{unsupportedLocale}' 下的回退消息 " +
                $"'{fallbackMessage}' 应包含中文字符（证明回退到了 zh-CN）");
        });

        // 运行属性测试，至少 200 次迭代，失败时抛出异常
        Check.One(nameof(Localizer_UnsupportedLocale_FallbackMessage_ShouldContainChineseCharacters),
            PbtConfig, property);
    }

    #endregion

    #region 前置条件验证

    /// <summary>
    /// 验证测试前置条件：ErrorCodes 中至少定义了一个错误码
    /// 确保属性测试的输入空间非空
    /// </summary>
    [Fact]
    public void Precondition_AllErrorCodeValues_ShouldNotBeEmpty()
    {
        AllErrorCodeValues.Should().NotBeEmpty(
            "ErrorCodes 类中应至少定义一个错误码常量");
    }

    /// <summary>
    /// 验证测试前置条件：支持的 Locale 列表包含 zh-CN 和 en
    /// </summary>
    [Fact]
    public void Precondition_SupportedLocales_ShouldContainExpectedValues()
    {
        SupportedLocales.Should().Contain("zh-CN", "支持的 Locale 应包含 zh-CN");
        SupportedLocales.Should().Contain("en", "支持的 Locale 应包含 en");
    }

    #endregion
}
