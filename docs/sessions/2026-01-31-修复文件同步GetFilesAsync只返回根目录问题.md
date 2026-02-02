# 修复文件同步 - 以物理文件为准

**日期**: 2026-01-31

## 用户请求

数据库里的文件记录以物理文件为准。

## 问题分析

之前的同步逻辑过于复杂，存在路径格式不一致导致的匹配问题。用户要求简化逻辑：以物理文件系统为准，数据库记录应该完全反映物理文件的状态。

## 解决方案

重写同步逻辑，采用简化的"以物理文件为准"策略：

### 新的 SyncWithPhysicalFilesAsync 方法

```csharp
private async Task SyncWithPhysicalFilesAsync(
    Dictionary<string, PhysicalFileInfo> physicalFiles,
    SyncTaskState taskState,
    string rootPath,
    IFileRepository fileRepository)
{
    // 1. 获取数据库中该用户的所有文件记录
    var existingFiles = await fileRepository.GetAllByOwnerAsync(taskState.UserId);
    var existingFilesDict = existingFiles.ToDictionary(
        f => PathHelper.NormalizeForDatabase(f.Path), 
        f => f, 
        StringComparer.OrdinalIgnoreCase);

    // 2. 遍历物理文件，决定添加或更新
    foreach (var (relativePath, physicalFile) in physicalFiles)
    {
        var normalizedPath = PathHelper.NormalizeForDatabase(relativePath);
        
        if (existingFilesDict.TryGetValue(normalizedPath, out var existingFile))
        {
            // 文件已存在，检查是否需要更新
            if (NeedsUpdate(physicalFile, existingFile))
            {
                // 更新记录
                filesToUpdate.Add(existingFile);
            }
            existingFilesDict.Remove(normalizedPath);
        }
        else
        {
            // 文件不存在，需要添加
            filesToAdd.Add(CreateFileItem(physicalFile, ...));
        }
    }

    // 3. 剩余在字典中的记录需要删除（物理文件不存在）
    foreach (var fileToRemove in existingFilesDict.Values)
    {
        filesToRemove.Add(fileToRemove.Id);
    }

    // 4. 执行数据库操作：先删除、再更新、最后添加
    await fileRepository.DeleteManyAsync(filesToRemove);
    await fileRepository.UpdateManyAsync(filesToUpdate);
    await fileRepository.CreateManyAsync(filesToAdd);
}
```

### 关键改进

1. **简化逻辑**：不再需要复杂的路径比较和多次数据库查询
2. **统一路径格式**：使用 `PathHelper.NormalizeForDatabase()` 统一路径格式
3. **批量操作**：使用批量创建/更新/删除，提高性能
4. **正确的执行顺序**：先删除、再更新、最后添加，避免唯一约束冲突

## 修改的文件

- `backend/src/Nexus.Core/Services/FileSyncService.cs` - 重写同步逻辑

## 后续操作

重启后端服务使修改生效。
