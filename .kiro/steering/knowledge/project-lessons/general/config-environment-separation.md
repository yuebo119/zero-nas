---
inclusion: manual
title: "配置与环境分离 - 避免将环境特定配置硬编码到代码中"
category: "project-lessons"
tags: ["configuration", "environment", "env-separation", "配置管理", "环境变量"]
tech_stack: "general"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 1
created: "2026-02-08"
updated: "2026-02-08"
---

## 项目背景

在多环境部署（开发、测试、预发布、生产）的项目中，数据库连接字符串、API密钥、服务端点等配置信息需要根据环境不同而变化。

## 教训描述

将环境特定的配置（如数据库连接字符串、API地址、密钥）硬编码在源代码中，导致以下问题：
1. 每次部署到不同环境都需要修改代码并重新构建
2. 敏感信息（密钥、密码）被提交到版本控制系统，存在安全风险
3. 多人协作时频繁出现配置冲突，开发者互相覆盖对方的本地配置

## 改进建议

1. **使用环境变量**：通过 `.env` 文件或系统环境变量管理配置，代码中通过 `process.env`、`os.environ` 等方式读取
2. **配置文件分层**：使用 `appsettings.json` / `appsettings.{env}.json`（C#）或 `.env.development` / `.env.production`（Node.js）按环境分离配置
3. **敏感信息保护**：将 `.env` 文件加入 `.gitignore`，使用密钥管理服务（如 Azure Key Vault、AWS Secrets Manager）存储生产密钥
4. **提供配置模板**：在仓库中保留 `.env.example` 模板文件，列出所有必需的配置项及说明

## 适用场景

适用于所有需要多环境部署的项目，尤其是涉及数据库连接、第三方API集成、密钥管理的场景。项目初始化时就应建立配置分离机制，避免后期重构成本。

## 更新历史
- 2026-02-08: 初始创建
