using SixLabors.ImageSharp;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// 图像解码前的尺寸护栏。
///
/// 只读文件头得到宽高，避免对"解压炸弹"（几十 KB 的 PNG 声明上亿像素）
/// 直接做全图解码，把共享进程的内存撑爆。AI 流水线的三处解码
/// （人脸检测、CLIP 编码、OCR）都必须先过这道检查。
/// </summary>
internal static class ImageDecodeGuard
{
    /// <summary>单张图片允许的最大像素数（80MP，约 320MB RGBA 缓冲）</summary>
    public const long MaxPixels = 80_000_000;

    /// <summary>
    /// 判定图片是否在可解码尺寸内。无法识别（损坏/非图片）也返回 false。
    /// </summary>
    public static bool IsWithinLimit(byte[] imageData)
    {
        if (imageData.Length == 0)
        {
            return false;
        }

        try
        {
            var info = Image.Identify(imageData);
            return info.Width > 0
                && info.Height > 0
                && (long)info.Width * info.Height <= MaxPixels;
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            return false;
        }
    }
}