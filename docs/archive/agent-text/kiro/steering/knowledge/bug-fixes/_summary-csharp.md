---
inclusion: fileMatch
fileMatchPattern: "**/*.cs,**/*.csproj"
---
# Bug修复 - C#知识汇总

> 该文件汇总了bug-fixes分类下C#相关的知识精华。仅在编辑 .cs 或 .csproj 文件时自动加载。

- **EF Core InMemory AddAsync 后查询时序**: `AddAsync` 后紧接查询可能不包含未持久化实体。在"添加-查询-清理"模式中，需先 `SaveChangesAsync` 再执行依赖查询。PBT 可有效发现此类 off-by-one bug。
