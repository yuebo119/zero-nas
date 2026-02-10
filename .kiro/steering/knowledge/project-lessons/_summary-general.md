---
inclusion: manual
---
# 项目教训 - 通用知识汇总

> 该文件汇总了 project-lessons 分类下的项目教训精华。手动引用加载。

- **Docker 多阶段构建优化**: 分离 restore/build/runtime 三阶段最大化层缓存。先复制依赖声明文件再复制源代码，依赖不变时跳过 restore。Next.js 使用 standalone 输出，.NET 使用 aspnet 运行时镜像，非 root 用户运行。
- **插件系统 AssemblyLoadContext 隔离**: 每个托管插件创建独立 AssemblyLoadContext 实现类型隔离。加载后扫描 IPlugin/IPluginStartup/[Extension] 接口，卸载时先 ShutdownAsync 再 Unload。GVK 冲突需回滚，使用 ConcurrentDictionary 跟踪已加载插件。
