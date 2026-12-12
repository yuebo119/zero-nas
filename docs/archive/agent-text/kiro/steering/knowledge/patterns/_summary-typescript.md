---
inclusion: fileMatch
fileMatchPattern: "**/*.ts,**/*.tsx"
---
# 设计模式与架构模式 - TypeScript 知识汇总

- **主题系统**: CSS 变量 + React 组件注册表，切换主题 = 切换组件映射 + CSS 变量
- **SignalR 实时通信 Hook**: useRef 持有连接实例，监听认证状态自动连接/断开，指数退避重连 + 心跳检测
- **上传管理器队列**: Zustand 管理任务队列，小文件普通上传/大文件分片上传，并发控制 + 配额预检查
