namespace Nexus.Shared.Resources;

/// <summary>
/// 错误消息资源文件的标记类。
/// 用于 IStringLocalizer&lt;ErrorMessages&gt; 定位 .resx 资源文件。
/// 
/// 资源文件路径：
///   - Resources/ErrorMessages.resx        (默认语言 zh-CN)
///   - Resources/ErrorMessages.en.resx     (英文)
/// 
/// 使用方式：
///   IStringLocalizer&lt;ErrorMessages&gt; localizer;
///   var message = localizer["AUTH_INVALID_CREDENTIALS"];
/// </summary>
public class ErrorMessages
{
}
