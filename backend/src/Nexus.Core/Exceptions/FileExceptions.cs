using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 文件相关异常基类
/// </summary>
public class FileException(string errorCode, string message, int statusCode = 400, object? details = null) : NexusException(errorCode, message, statusCode, details)
{
}

/// <summary>
/// 文件未找到异常
/// </summary>
public class FileItemNotFoundException(string? fileId = null) : FileException(ErrorCodes.FileNotFound, 
           fileId != null ? $"文件不存在: {fileId}" : "文件不存在", 
           404)
{
}

/// <summary>
/// 文件过大异常
/// </summary>
public class FileTooLargeException(long fileSize, long maxSize) : FileException(ErrorCodes.FileTooLarge, 
           $"文件大小 {FormatSize(fileSize)} 超过限制 {FormatSize(maxSize)}", 
           413,
           new { FileSize = fileSize, MaxSize = maxSize })
{
    private static string FormatSize(long bytes)
    {
        string[] sizes = ["B", "KB", "MB", "GB", "TB"];
        int order = 0;
        double size = bytes;
        while (size >= 1024 && order < sizes.Length - 1)
        {
            order++;
            size /= 1024;
        }
        return $"{size:0.##} {sizes[order]}";
    }
}

/// <summary>
/// 文件类型不允许异常
/// </summary>
public class FileTypeNotAllowedException(string fileType, IEnumerable<string>? allowedTypes = null) : FileException(ErrorCodes.FileTypeNotAllowed, 
           $"不支持的文件类型: {fileType}", 
           415,
           allowedTypes != null ? new { FileType = fileType, AllowedTypes = allowedTypes } : null)
{
}

/// <summary>
/// 回收站恢复冲突异常：目标位置已存在活跃的同名文件，
/// 继续恢复会用旧内容覆盖新文件（且 DB 唯一约束随后必然失败）。
/// </summary>
public class FileRestoreConflictException(string name) : FileException(ErrorCodes.FileRestoreConflict,
           $"同名文件已存在，无法恢复: {name}",
           409,
           new { Name = name })
{
}
