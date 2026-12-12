---
inclusion: fileMatch
fileMatchPattern: "**/Storage/**,**/File*,**/*Path*,**/*Recycle*"
---

# OS 原生文件操作规范

## 设计原则

本项目的核心差异化特性是**基于操作系统的文件操作**：

1. **物理文件优先** - 数据库只存储元数据，真实文件存于磁盘
2. **系统 API 直接操作** - Copy/Move/Delete 使用 OS 原生 API
3. **系统回收站集成** - 删除文件进入系统回收站，可跨工具恢复
4. **实时文件监听** - 监听文件系统变化，自动同步数据库状态

## 文件操作映射

| NAS 操作 | Windows API | Linux/macOS API |
|----------|-------------|-----------------|
| 创建文件 | `CreateFile` | `open()` |
| 复制文件 | `CopyFileEx` | `copy_file_range` |
| 移动文件 | `MoveFileEx` | `rename()` |
| 删除文件 | `SHFileOperation` | `trash-cli` |
| 永久删除 | `DeleteFile` | `unlink()` |
| 创建软链 | `CreateSymbolicLink` | `symlink()` |
| 创建硬链 | `CreateHardLink` | `link()` |

## 路径转换

```csharp
public static class PathHelper
{
    // 存储根目录
    public static readonly string StorageRoot = 
        Environment.GetEnvironmentVariable("NEXUS_STORAGE_PATH") 
        ?? Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile), "NexusStorage");
    
    // 虚拟路径 → 物理路径
    public static string ToPhysicalPath(string userPath, string userId)
    {
        // 安全检查: 防止目录遍历
        var normalized = Path.GetFullPath(userPath)
            .TrimStart('/').Replace("..", "");
        return Path.Combine(StorageRoot, "users", userId, normalized);
    }
    
    // 物理路径 → 虚拟路径
    public static string ToVirtualPath(string physicalPath, string userId)
    {
        var prefix = Path.Combine(StorageRoot, "users", userId);
        return physicalPath.Replace(prefix, "")
            .Replace(Path.DirectorySeparatorChar, '/');
    }
    
    // 文件名安全处理
    public static string SanitizeFileName(string fileName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Join("_", fileName.Split(invalid));
    }
}
```

## 系统回收站集成

### Windows

```csharp
public class WindowsRecycledStorage : IRecycledStorage
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
    
    public async Task MoveToRecycleBinAsync(string physicalPath)
    {
        var fs = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = physicalPath + "\0",
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION
        };
        
        var result = SHFileOperation(ref fs);
        if (result != 0)
            throw new IOException($"Failed to move to recycle bin: {result}");
    }
}
```

### Linux

```csharp
public class LinuxRecycledStorage : IRecycledStorage
{
    private readonly string _trashPath = Path.Combine(
        Environment.GetEnvironmentVariable("HOME"),
        ".local/share/Trash/files");
    
    public async Task MoveToRecycleBinAsync(string physicalPath)
    {
        var fileName = Path.GetFileName(physicalPath);
        var trashFilePath = GetUniqueTrashPath(fileName);
        
        File.Move(physicalPath, trashFilePath);
        
        // 创建 trashinfo 文件
        var infoContent = $"""
            [Trash Info]
            Path={physicalPath}
            DeletionDate={DateTime.Now:yyyy-MM-ddTHH:mm:ss}
            """;
        await File.WriteAllTextAsync(
            trashFilePath.Replace("/files/", "/info/") + ".trashinfo",
            infoContent);
    }
}
```

## 大文件流式处理

```csharp
public async Task CopyLargeFileAsync(
    string source, string dest, IProgress<double> progress)
{
    const int bufferSize = 81920; // 80KB
    
    await using var sourceStream = new FileStream(
        source, FileMode.Open, FileAccess.Read, FileShare.Read,
        bufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        
    await using var destStream = new FileStream(
        dest, FileMode.Create, FileAccess.Write, FileShare.None,
        bufferSize, FileOptions.Asynchronous);
    
    var totalBytes = sourceStream.Length;
    long copiedBytes = 0;
    var buffer = new byte[bufferSize];
    int read;
    
    while ((read = await sourceStream.ReadAsync(buffer)) > 0)
    {
        await destStream.WriteAsync(buffer.AsMemory(0, read));
        copiedBytes += read;
        progress?.Report((double)copiedBytes / totalBytes);
    }
}
```

## 文件系统监听

```csharp
public class FileSystemMonitor : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var watcher = new FileSystemWatcher(PathHelper.StorageRoot)
        {
            IncludeSubdirectories = true,
            EnableRaisingEvents = true,
            NotifyFilter = NotifyFilters.FileName | 
                           NotifyFilters.DirectoryName |
                           NotifyFilters.Size |
                           NotifyFilters.LastWrite
        };
        
        watcher.Created += OnFileCreated;
        watcher.Deleted += OnFileDeleted;
        watcher.Renamed += OnFileRenamed;
        watcher.Changed += OnFileChanged;
        
        await Task.Delay(Timeout.Infinite, ct);
    }
}
```

详细设计参考：`docs/02-设计方案文档.md` 第8节
