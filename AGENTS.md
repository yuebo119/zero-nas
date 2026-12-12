# Zero-NAS

语言：简体中文。

改行为前先读目标文件与相邻测试；只改相关文件，不确定就问。

验证：后端 `dotnet test backend/src/Nexus.slnx`；前端 `cd frontend && npm run verify`；一键 `.\test-all.ps1`。验证失败就停下报告。

新增约定先写测试或 lint，再删掉对应说明文字。
