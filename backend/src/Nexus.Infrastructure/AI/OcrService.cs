using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Sdcb.SimdPaddleOCR;
using Sdcb.SimdPaddleOCR.Models.ChineseV6Tiny;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// 基于 SimdPaddleOCR（PP-OCRv6，纯托管推理）的图片文字识别服务。
///
/// 模型随 NuGet 包嵌入，从程序集资源加载，不落地文件、不依赖 ONNX Runtime 与任何原生库。
/// 引擎加载一次复用：<see cref="PaddleOcrAll"/> 内部按行维护 CLS/REC session 池，
/// 但单次 <c>Run</c> 不是线程安全的，故用信号量串行化并发请求。
/// </summary>
public class OcrService : IOcrService, IDisposable
{
    private readonly ILogger<OcrService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Task<PaddleOcrAll?> _engineTask;
    private bool _disposed;

    public OcrService(ILogger<OcrService> logger)
    {
        _logger = logger;
        // 启动即异步加载，避免首次识别时付模型解析开销；失败时不抛，降级为不可用
        _engineTask = LoadEngineAsync();
    }

    /// <summary>
    /// OCR 引擎是否可用（模型加载成功）。
    /// 注意优先级：await 先于 is 求值，这里判的是加载结果非空，不是 Task 本身。
    /// </summary>
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            return await _engineTask is not null;
        }
        catch
        {
            return false;
        }
    }

    private async Task<PaddleOcrAll?> LoadEngineAsync()
    {
        try
        {
            _logger.LogInformation("开始加载 PP-OCRv6 模型（tiny 中文，嵌入资源）...");
            var started = System.Diagnostics.Stopwatch.StartNew();
            var engine = await PaddleOcrAll.LoadAsync(ChineseV6TinyModels.Default);
            _logger.LogInformation("PP-OCRv6 模型加载完成，耗时 {Elapsed} ms", started.ElapsedMilliseconds);
            return engine;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PP-OCRv6 模型加载失败，OCR 功能不可用");
            return null;
        }
    }

    /// <summary>
    /// 识别图片中的文字。模型不可用或图片无法解码时返回 <see cref="OcrResult.Empty"/>，
    /// 不向上抛异常（OCR 是增强能力，失败不应阻断主流程）。
    /// </summary>
    public async Task<OcrResult> RecognizeAsync(byte[] imageData, CancellationToken ct = default)
    {
        if (imageData.Length == 0) return OcrResult.Empty;

        // 尺寸护栏：先读文件头判断像素数，避免对解压炸弹做全图解码
        if (!ImageDecodeGuard.IsWithinLimit(imageData))
        {
            _logger.LogWarning("图像尺寸超出可解码上限，跳过 OCR");
            return OcrResult.Empty;
        }

        PaddleOcrAll? engine;
        try
        {
            engine = await _engineTask;
        }
        catch
        {
            return OcrResult.Empty;
        }
        if (engine is null) return OcrResult.Empty;

        await _gate.WaitAsync(ct);
        try
        {
            // ImageSharp 默认分配器把像素拆成 4MB 块，大图上取不到整段连续内存；
            // 用独立 Configuration 打开 PreferContiguousImageBuffers 尽量零拷贝，
            // 仍不连续则 CopyPixelDataTo 落到一段 packed 数组。不要改 Configuration.Default。
            // 注意：Configuration 必须全限定，本项目有自己的 Nexus.Infrastructure.Configuration 命名空间
            var configuration = SixLabors.ImageSharp.Configuration.Default.Clone();
            configuration.PreferContiguousImageBuffers = true;
            var decoderOptions = new DecoderOptions { Configuration = configuration };

            using var stream = new MemoryStream(imageData, writable: false);
            using Image<Rgba32> image = await Image.LoadAsync<Rgba32>(decoderOptions, stream, ct);
            Rgba32[]? packedCopy = null;
            if (!image.DangerousTryGetSinglePixelMemory(out Memory<Rgba32> memory))
            {
                packedCopy = new Rgba32[checked(image.Width * image.Height)];
                image.CopyPixelDataTo(packedCopy);
                memory = packedCopy;
            }

            var result = engine.Run(
                System.Runtime.InteropServices.MemoryMarshal.AsBytes(memory.Span),
                image.Width,
                image.Height,
                format: ImagePixelFormat.Rgba32);

            var lines = result.Lines is null
                ? []
                : result.Lines
                    .Where(l => !string.IsNullOrWhiteSpace(l.Text))
                    .Select(l => new OcrLine(l.Text, l.RecognitionScore))
                    .ToList();

            _logger.LogDebug("OCR 完成: {Width}x{Height}, 识别 {Count} 行", image.Width, image.Height, lines.Count);
            return new OcrResult(result.Text ?? string.Empty, lines);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "OCR 识别失败（图片可能损坏或格式不支持）");
            return OcrResult.Empty;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gate.Dispose();
        // 引擎可能仍在加载，加载完成后由这里负责释放
        _ = DisposeEngineAsync();
        GC.SuppressFinalize(this);
    }

    private async Task DisposeEngineAsync()
    {
        try
        {
            var engine = await _engineTask;
            engine?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "释放 OCR 引擎失败");
        }
    }
}
