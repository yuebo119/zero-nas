---
title: "本地化 ResourcesPath 配置陷阱 - 空字符串 vs 目录名的资源查找差异"
category: "project-lessons"
tags: ["国际化", "本地化", "ResourcesPath", "IStringLocalizer", "resx"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 项目背景
Nexus NAS 后端使用 `IStringLocalizer<ErrorMessages>` 实现错误消息国际化，ErrorMessages 标记类位于 `Nexus.Shared.Resources` 命名空间。

## 教训描述
`AddLocalization(options => options.ResourcesPath = "Resources")` 会导致 `ResourceManagerStringLocalizerFactory` 在类型名中额外插入 "Resources" 前缀，查找 `Nexus.Shared.Resources.Resources.ErrorMessages` 而非 `Nexus.Shared.Resources.ErrorMessages`，导致找不到资源文件，回退到原始消息。

正确做法：当标记类的命名空间已包含 "Resources" 时，`ResourcesPath` 应设为空字符串。

## 改进建议
- 设置 `ResourcesPath = string.Empty` 让资源查找路径与类型完整名一致
- 异常中间件中显式恢复 `CultureInfo`，防止异步上下文丢失文化信息
- 使用 `localizedString.ResourceNotFound` 判断是否找到翻译，未找到时回退到默认消息

## 适用场景
使用 `IStringLocalizer` + `.resx` 资源文件实现本地化的 ASP.NET Core 项目。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（Program.cs + ErrorMiddleware.cs 注释说明）
