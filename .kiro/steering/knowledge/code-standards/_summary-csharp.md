---
inclusion: fileMatch
fileMatchPattern: "**/*.cs,**/*.csproj"
---
# 代码规范 - C#知识汇总

> 该文件汇总了 code-standards 分类下 C# 相关的知识精华。仅在编辑 .cs 或 .csproj 文件时自动加载。

- **异步方法 CancellationToken 传递**: 所有异步方法必须接受 `CancellationToken ct` 参数并传递给下游调用。库代码使用 `ConfigureAwait(false)` 避免死锁。禁止 `.Result`/`.Wait()` 阻塞、`Thread.Sleep`（用 `Task.Delay`）、`lock` 保护异步代码（用 `SemaphoreSlim`）。
