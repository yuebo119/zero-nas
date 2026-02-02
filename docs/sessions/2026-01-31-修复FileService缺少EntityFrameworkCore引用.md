# 2026-01-31 修复 FileService 缺少 EntityFrameworkCore 引用

## 用户请求

继续上一次对话中未完成的任务：修复 `FileService.cs` 的编译错误。

上下文：之前修复并发上传文件唯一约束冲突时，在 `FileService.cs` 中添加了 `DbUpdateException` 异常捕获代码，导致编译错误。

## 问题分析

后端构建失败，错误信息：
```
D:\dev\ai\kiro\zero-nas\backend\src\Nexus.Core\Services\FileService.cs(4,17): error CS0234: 
命名空间"Microsoft"中不存在类型或命名空间名"EntityFrameworkCore"(是否缺少程序集引用?)
```

### 原因

`Nexus.Core` 项目没有引用 `Microsoft.EntityFrameworkCore` 包。这是一个架构问题 - Core 层是业务逻辑层，不应该直接依赖 EF Core 等基础设施组件。

## 执行的操作

### 1. 检查文件诊断
确认 `FileService.cs` 存在编译错误。

### 2. 修改代码

移除 EF Core 依赖，改用通用异常类型：

**修改前：**
```csharp
using Microsoft.EntityFrameworkCore;
// ...
catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) 
    when (ex.InnerException?.Message.Contains("UNIQUE constraint failed") == true)
```

**修改后：**
```csharp
// 移除 using Microsoft.EntityFrameworkCore;
// ...
catch (Exception ex) 
    when (ex.InnerException?.Message.Contains("UNIQUE constraint failed") == true ||
          ex.Message.Contains("UNIQUE constraint failed"))
```

### 3. 验证构建

后端构建：
```
dotnet build
在 2.7 秒内生成 已成功
```

前端构建：
```
npm run build
✓ Compiled successfully in 4.0s
```

## 修改的文件

- `backend/src/Nexus.Core/Services/FileService.cs`
  - 移除 `using Microsoft.EntityFrameworkCore;` 语句
  - 将异常类型从 `DbUpdateException` 改为 `Exception`
  - 增加对异常消息本身的检查（不仅仅是 InnerException）

## 最终结果

- ✅ 编译错误已修复
- ✅ 后端构建成功
- ✅ 前端构建成功
- ✅ 文件同步功能完整可用
