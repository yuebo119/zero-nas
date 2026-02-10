---
inclusion: always
---
# 知识库概览

## 核心通用规则（高频）
- **SOLID原则**: 单一职责、开闭、里氏替换、接口隔离、依赖倒置
- **命名一致性**: 变量camelCase，类PascalCase，常量UPPER_SNAKE_CASE
- **单一职责**: 每个函数/方法只做一件事，不超过30行
- **错误处理**: 不吞异常，明确处理或向上传播，提供有意义的错误信息
- **DRY原则**: 不重复自己，提取公共逻辑为可复用的函数/模块
- **防御性编程**: 验证输入参数，处理边界情况，避免null/undefined引用
- **代码可读性**: 有意义的命名，适当注释，保持一致的代码风格

## 知识库导航
- Bug修复: bug-fixes/_summary-general.md | bug-fixes/_summary-csharp.md
- 代码规范: code-standards/_summary-general.md | code-standards/_summary-csharp.md
- 最佳实践: best-practices/_summary-general.md | best-practices/_summary-csharp.md | best-practices/_summary-typescript.md
- 设计模式: patterns/_summary-general.md | patterns/_summary-csharp.md | patterns/_summary-typescript.md
- 项目教训: project-lessons/_summary-general.md

> 提示：使用 `#` 引用上述路径可按需加载对应分类的详细知识。
> 完整条目存储在各分类的技术栈子目录中，均为manual模式，按需引用。
