using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Infrastructure.AI;
using Xunit;

namespace Nexus.Tests.Unit.AI;

/// <summary>
/// OCR 服务测试。用官方示例图（含中英文场景文字）验证真实识别链路：
/// 模型加载 → 解码 → 识别 → 文本非空。
/// </summary>
public class OcrServiceTests : IDisposable
{
    private readonly OcrService _service = new(NullLogger<OcrService>.Instance);

    [Fact]
    public async Task RecognizeAsync_ShouldExtractTextFromSampleImage()
    {
        var imagePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AppData", "Local", "Temp", "ocrtest", "sample.jpg");
        if (!File.Exists(imagePath))
        {
            // 示例图不入库（46KB 但属外部资源），缺图时跳过而非失败
            return;
        }

        var imageData = await File.ReadAllBytesAsync(imagePath);
        var result = await _service.RecognizeAsync(imageData);

        Assert.False(string.IsNullOrWhiteSpace(result.Text));
        Assert.NotEmpty(result.Lines);
    }

    [Fact]
    public async Task RecognizeAsync_EmptyOrBrokenImage_ShouldNotThrow()
    {
        var empty = await _service.RecognizeAsync([]);
        Assert.Equal(string.Empty, empty.Text);
        Assert.Empty(empty.Lines);

        var broken = await _service.RecognizeAsync("not an image"u8.ToArray());
        Assert.Equal(string.Empty, broken.Text);
    }

    [Fact]
    public async Task IsAvailableAsync_ShouldBeTrue_WhenEmbeddedModelLoads()
    {
        Assert.True(await _service.IsAvailableAsync());
    }

    public void Dispose() => _service.Dispose();
}
