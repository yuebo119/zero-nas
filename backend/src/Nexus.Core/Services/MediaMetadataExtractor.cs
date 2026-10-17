using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.QuickTime;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using SixLabors.ImageSharp;
using System.Globalization;
using System.Text.Json;
using Directory = MetadataExtractor.Directory;

namespace Nexus.Core.Services;

/// <summary>
/// 媒体元数据提取服务
/// 负责从图片和视频文件中提取元数据
/// </summary>
public class MediaMetadataExtractor
{
    private readonly ILogger<MediaMetadataExtractor> _logger;

    // 支持的图片扩展名
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".tiff", ".tif", ".heic", ".heif"
    };

    // 支持的视频扩展名
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".avi", ".mkv", ".webm", ".wmv", ".flv", ".m4v", ".3gp"
    };

    public MediaMetadataExtractor(ILogger<MediaMetadataExtractor> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 判断文件是否为图片
    /// </summary>
    public static bool IsImageFile(string filePath)
    {
        var ext = Path.GetExtension(filePath);
        return ImageExtensions.Contains(ext);
    }

    /// <summary>
    /// 判断文件是否为视频
    /// </summary>
    public static bool IsVideoFile(string filePath)
    {
        var ext = Path.GetExtension(filePath);
        return VideoExtensions.Contains(ext);
    }

    /// <summary>
    /// 判断文件是否为媒体文件
    /// </summary>
    public static bool IsMediaFile(string filePath)
    {
        return IsImageFile(filePath) || IsVideoFile(filePath);
    }

    /// <summary>
    /// 提取媒体文件元数据
    /// </summary>
    public async Task<MediaMetadataResult> ExtractMetadataAsync(string filePath)
    {
        if (IsImageFile(filePath))
        {
            return await ExtractImageMetadataAsync(filePath);
        }
        else if (IsVideoFile(filePath))
        {
            return await ExtractVideoMetadataAsync(filePath);
        }

        return new MediaMetadataResult
        {
            Success = false,
            ErrorMessage = "不支持的文件类型"
        };
    }

    /// <summary>
    /// 提取图片 EXIF 元数据
    /// </summary>
    public async Task<MediaMetadataResult> ExtractImageMetadataAsync(string filePath)
    {
        var result = new MediaMetadataResult
        {
            MediaType = MediaType.Photo,
            FilePath = filePath
        };

        try
        {
            // 使用 ImageSharp 获取图片尺寸
            await using var stream = File.OpenRead(filePath);
            var imageInfo = await Image.IdentifyAsync(stream);
            if (imageInfo != null)
            {
                result.Width = imageInfo.Width;
                result.Height = imageInfo.Height;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "无法获取图片尺寸: {FilePath}", filePath);
        }

        try
        {
            // 使用 MetadataExtractor 提取 EXIF 数据
            var directories = ImageMetadataReader.ReadMetadata(filePath);

            // 提取拍摄时间
            result.TakenAt = ExtractDateTaken(directories);

            // 提取 GPS 位置
            var (latitude, longitude, locationName) = ExtractGpsLocation(directories);
            if (latitude.HasValue && longitude.HasValue)
            {
                result.Location = JsonSerializer.Serialize(new
                {
                    lat = latitude.Value,
                    lng = longitude.Value,
                    name = locationName
                });
            }

            // 提取相机信息
            result.CameraInfo = ExtractCameraInfo(directories);

            result.Success = true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "提取图片 EXIF 元数据失败: {FilePath}", filePath);
            result.Success = true; // 即使 EXIF 提取失败，基本信息仍然有效
            result.ErrorMessage = ex.Message;
        }

        return result;
    }

    /// <summary>
    /// 提取视频元数据
    /// </summary>
    public Task<MediaMetadataResult> ExtractVideoMetadataAsync(string filePath)
    {
        var result = new MediaMetadataResult
        {
            MediaType = MediaType.Video,
            FilePath = filePath
        };

        try
        {
            // 使用 MetadataExtractor 提取视频元数据
            var directories = ImageMetadataReader.ReadMetadata(filePath);

            // 提取视频尺寸
            var (width, height) = ExtractVideoDimensions(directories);
            result.Width = width;
            result.Height = height;

            // 提取视频时长
            result.Duration = ExtractVideoDuration(directories);

            // 提取创建时间
            result.TakenAt = ExtractVideoCreationTime(directories);

            // 提取视频编码信息
            result.VideoCodec = ExtractVideoCodec(directories);

            result.Success = true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "提取视频元数据失败: {FilePath}", filePath);
            
            // 尝试使用文件信息作为后备
            try
            {
                var fileInfo = new FileInfo(filePath);
                result.TakenAt = fileInfo.CreationTimeUtc;
                result.Success = true;
                result.ErrorMessage = $"部分元数据提取失败: {ex.Message}";
            }
            catch
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>
    /// 提取拍摄时间
    /// </summary>
    private DateTime? ExtractDateTaken(IEnumerable<Directory> directories)
    {
        // 优先使用 EXIF 原始拍摄时间
        var exifSubIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
        if (exifSubIfd != null)
        {
            if (exifSubIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var dateTimeOriginal))
            {
                return DateTime.SpecifyKind(dateTimeOriginal, DateTimeKind.Local).ToUniversalTime();
            }

            if (exifSubIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeDigitized, out var dateTimeDigitized))
            {
                return DateTime.SpecifyKind(dateTimeDigitized, DateTimeKind.Local).ToUniversalTime();
            }
        }

        // 尝试使用 EXIF IFD0 的日期时间
        var exifIfd0 = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
        if (exifIfd0 != null)
        {
            if (exifIfd0.TryGetDateTime(ExifDirectoryBase.TagDateTime, out var dateTime))
            {
                return DateTime.SpecifyKind(dateTime, DateTimeKind.Local).ToUniversalTime();
            }
        }

        return null;
    }

    /// <summary>
    /// 提取 GPS 位置信息
    /// </summary>
    private (double? Latitude, double? Longitude, string? LocationName) ExtractGpsLocation(
        IEnumerable<Directory> directories)
    {
        var gpsDirectory = directories.OfType<GpsDirectory>().FirstOrDefault();
        if (gpsDirectory == null)
        {
            return (null, null, null);
        }

        var geoLocation = gpsDirectory.GetGeoLocation();
        if (geoLocation == null)
        {
            return (null, null, null);
        }

        // MetadataExtractor 2.9 起 GeoLocation 为值类型，GetGeoLocation 返回 GeoLocation?
        return (geoLocation?.Latitude, geoLocation?.Longitude, null);
    }

    /// <summary>
    /// 提取相机信息
    /// </summary>
    private CameraInfo? ExtractCameraInfo(IEnumerable<Directory> directories)
    {
        var exifIfd0 = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
        var exifSubIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();

        if (exifIfd0 == null && exifSubIfd == null)
        {
            return null;
        }

        var cameraInfo = new CameraInfo();

        if (exifIfd0 != null)
        {
            cameraInfo.Make = exifIfd0.GetString(ExifDirectoryBase.TagMake);
            cameraInfo.Model = exifIfd0.GetString(ExifDirectoryBase.TagModel);
        }

        if (exifSubIfd != null)
        {
            // 光圈值
            if (exifSubIfd.TryGetRational(ExifDirectoryBase.TagFNumber, out var fNumber))
            {
                cameraInfo.FNumber = fNumber.ToDouble();
            }

            // 曝光时间
            if (exifSubIfd.TryGetRational(ExifDirectoryBase.TagExposureTime, out var exposureTime))
            {
                cameraInfo.ExposureTime = exposureTime.ToDouble();
            }

            // ISO
            if (exifSubIfd.TryGetInt32(ExifDirectoryBase.TagIsoEquivalent, out var iso))
            {
                cameraInfo.Iso = iso;
            }

            // 焦距
            if (exifSubIfd.TryGetRational(ExifDirectoryBase.TagFocalLength, out var focalLength))
            {
                cameraInfo.FocalLength = focalLength.ToDouble();
            }
        }

        // 如果没有任何有效信息，返回 null
        if (string.IsNullOrEmpty(cameraInfo.Make) && 
            string.IsNullOrEmpty(cameraInfo.Model) &&
            !cameraInfo.FNumber.HasValue &&
            !cameraInfo.ExposureTime.HasValue &&
            !cameraInfo.Iso.HasValue &&
            !cameraInfo.FocalLength.HasValue)
        {
            return null;
        }

        return cameraInfo;
    }

    /// <summary>
    /// 提取视频尺寸
    /// </summary>
    private (int? Width, int? Height) ExtractVideoDimensions(IEnumerable<Directory> directories)
    {
        // 尝试从各种目录获取视频尺寸
        foreach (var directory in directories)
        {
            int? width = null;
            int? height = null;

            foreach (var tag in directory.Tags)
            {
                var tagName = tag.Name.ToLowerInvariant();
                var description = tag.Description;

                if (string.IsNullOrEmpty(description)) continue;

                if ((tagName.Contains("width") || tagName.Contains("image width")) && 
                    int.TryParse(description.Split(' ')[0], out var w) && w > 0)
                {
                    width = w;
                }
                else if ((tagName.Contains("height") || tagName.Contains("image height")) && 
                    int.TryParse(description.Split(' ')[0], out var h) && h > 0)
                {
                    height = h;
                }
            }

            if (width.HasValue && height.HasValue)
            {
                return (width, height);
            }
        }

        return (null, null);
    }

    /// <summary>
    /// 提取视频时长（秒）
    /// </summary>
    private int? ExtractVideoDuration(IEnumerable<Directory> directories)
    {
        // 尝试从 QuickTime Movie Header 目录获取
        var quickTimeMovie = directories.OfType<QuickTimeMovieHeaderDirectory>().FirstOrDefault();
        if (quickTimeMovie != null)
        {
            if (quickTimeMovie.TryGetInt64(QuickTimeMovieHeaderDirectory.TagDuration, out var durationMs) && durationMs > 0)
            {
                return (int)(durationMs / 1000);
            }
        }

        // 尝试从其他目录获取
        foreach (var directory in directories)
        {
            foreach (var tag in directory.Tags)
            {
                var tagName = tag.Name.ToLowerInvariant();
                if (tagName.Contains("duration") && !string.IsNullOrEmpty(tag.Description))
                {
                    // 尝试解析时长
                    if (TryParseDuration(tag.Description, out var duration))
                    {
                        return duration;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 提取视频创建时间
    /// </summary>
    private DateTime? ExtractVideoCreationTime(IEnumerable<Directory> directories)
    {
        var quickTimeMovie = directories.OfType<QuickTimeMovieHeaderDirectory>().FirstOrDefault();
        if (quickTimeMovie != null)
        {
            if (quickTimeMovie.TryGetDateTime(QuickTimeMovieHeaderDirectory.TagCreated, out var created))
            {
                return created.ToUniversalTime();
            }
        }

        // 尝试从其他目录获取创建时间
        foreach (var directory in directories)
        {
            foreach (var tag in directory.Tags)
            {
                var tagName = tag.Name.ToLowerInvariant();
                if ((tagName.Contains("created") || tagName.Contains("creation")) && 
                    !string.IsNullOrEmpty(tag.Description))
                {
                    if (DateTime.TryParse(tag.Description, out var dateTime))
                    {
                        return dateTime.ToUniversalTime();
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 提取视频编码格式
    /// </summary>
    private string? ExtractVideoCodec(IEnumerable<Directory> directories)
    {
        // 尝试从各种目录获取编码信息
        foreach (var directory in directories)
        {
            foreach (var tag in directory.Tags)
            {
                var tagName = tag.Name.ToLowerInvariant();
                if ((tagName.Contains("codec") || tagName.Contains("compression") || tagName.Contains("format")) && 
                    !string.IsNullOrEmpty(tag.Description))
                {
                    return tag.Description;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 尝试解析时长字符串
    /// </summary>
    private bool TryParseDuration(string durationStr, out int seconds)
    {
        seconds = 0;

        // 尝试解析 "HH:MM:SS" 格式
        if (TimeSpan.TryParse(durationStr, out var timeSpan))
        {
            seconds = (int)timeSpan.TotalSeconds;
            return true;
        }

        // 尝试解析纯数字（毫秒）
        if (long.TryParse(durationStr, out var ms))
        {
            seconds = (int)(ms / 1000);
            return true;
        }

        // 尝试解析带单位的格式，如 "10.5 s"
        var parts = durationStr.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 1 && double.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
        {
            seconds = (int)value;
            return true;
        }

        return false;
    }
}

/// <summary>
/// 媒体元数据提取结果
/// </summary>
public class MediaMetadataResult
{
    /// <summary>
    /// 是否成功
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// 错误消息
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// 文件路径
    /// </summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>
    /// 媒体类型
    /// </summary>
    public MediaType MediaType { get; set; }

    /// <summary>
    /// 宽度
    /// </summary>
    public int? Width { get; set; }

    /// <summary>
    /// 高度
    /// </summary>
    public int? Height { get; set; }

    /// <summary>
    /// 时长（秒，仅视频）
    /// </summary>
    public int? Duration { get; set; }

    /// <summary>
    /// 拍摄/创建时间
    /// </summary>
    public DateTime? TakenAt { get; set; }

    /// <summary>
    /// 位置信息（JSON）
    /// </summary>
    public string? Location { get; set; }

    /// <summary>
    /// 相机信息
    /// </summary>
    public CameraInfo? CameraInfo { get; set; }

    /// <summary>
    /// 视频编码格式
    /// </summary>
    public string? VideoCodec { get; set; }
}

/// <summary>
/// 相机信息
/// </summary>
public class CameraInfo
{
    /// <summary>
    /// 制造商
    /// </summary>
    public string? Make { get; set; }

    /// <summary>
    /// 型号
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// 光圈值
    /// </summary>
    public double? FNumber { get; set; }

    /// <summary>
    /// 曝光时间（秒）
    /// </summary>
    public double? ExposureTime { get; set; }

    /// <summary>
    /// ISO 感光度
    /// </summary>
    public int? Iso { get; set; }

    /// <summary>
    /// 焦距（毫米）
    /// </summary>
    public double? FocalLength { get; set; }
}
