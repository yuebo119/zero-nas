using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 图片 OCR 服务接口（PP-OCRv6，纯托管推理）。
/// 抽接口而非直接依赖实现类：调用方只关心"能否识别出文字"，
/// 也便于在测试里替换而不触发模型加载。
/// </summary>
public interface IOcrService
{
    /// <summary>
    /// 识别图片中的文字。模型不可用或图片无法解码时返回空结果，不抛异常。
    /// </summary>
    Task<OcrResult> RecognizeAsync(byte[] imageData, CancellationToken ct = default);
}
