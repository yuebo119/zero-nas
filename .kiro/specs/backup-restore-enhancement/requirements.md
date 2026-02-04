# 需求文档

## 简介

本文档定义了 Nexus NAS 备份恢复页面增强功能的需求。该增强旨在提供更详细的状态显示、实时执行进度、操作日志记录、备份版本管理和健康状态监控等功能，提升用户对备份恢复操作的可见性和控制能力。

## 术语表

- **Backup_System**: 备份恢复系统，负责管理备份计划、执行备份任务和恢复数据
- **Backup_Plan**: 备份计划，定义备份源路径、目标路径、调度策略等配置
- **Backup_History**: 备份历史记录，记录每次备份执行的详细信息
- **Backup_Version**: 备份版本，表示某个备份计划的一个完整备份快照
- **Restore_Task**: 恢复任务，执行数据恢复操作的后台任务
- **Execution_Log**: 执行日志，记录备份/恢复操作的详细步骤和事件
- **Health_Status**: 健康状态，表示备份系统的整体运行状况
- **Progress_Indicator**: 进度指示器，显示当前操作的完成百分比和详细信息

## 需求

### 需求 1：增强统计卡片

**用户故事：** 作为用户，我希望在统计卡片中看到更多有用的信息，以便快速了解备份系统的整体状况。

#### 验收标准

1. THE Backup_System SHALL 在统计卡片中显示下次计划备份时间
2. THE Backup_System SHALL 在统计卡片中显示最近一次备份的时间
3. THE Backup_System SHALL 在统计卡片中显示备份成功率（成功数/总数百分比）
4. WHEN 统计数据加载中时，THE Backup_System SHALL 显示骨架屏加载状态
5. WHEN 鼠标悬停在统计卡片上时，THE Backup_System SHALL 显示更详细的提示信息

### 需求 2：备份计划详情面板

**用户故事：** 作为用户，我希望能够查看备份计划的详细配置和执行历史，以便更好地管理和监控备份任务。

#### 验收标准

1. WHEN 用户点击备份计划行时，THE Backup_System SHALL 展开显示详情面板
2. THE 详情面板 SHALL 显示备份计划的完整配置信息（源路径、目标路径、保留策略等）
3. THE 详情面板 SHALL 显示该计划最近5次执行的历史记录
4. THE 详情面板 SHALL 显示该计划的所有备份版本列表
5. WHEN 详情面板展开时，THE Backup_System SHALL 使用平滑动画过渡效果

### 需求 3：实时备份进度显示

**用户故事：** 作为用户，我希望在备份执行时能够看到详细的实时进度，以便了解备份任务的执行状态。

#### 验收标准

1. WHEN 备份任务正在执行时，THE Backup_System SHALL 显示实时进度条
2. THE 进度显示 SHALL 包含已处理文件数、总文件数、已处理大小、总大小
3. THE 进度显示 SHALL 显示当前正在处理的文件名
4. THE 进度显示 SHALL 显示预估剩余时间
5. WHEN 备份任务完成或失败时，THE Backup_System SHALL 显示最终状态和摘要信息
6. THE Backup_System SHALL 通过 SignalR 实时推送备份进度更新

### 需求 4：执行日志时间线

**用户故事：** 作为用户，我希望能够查看备份/恢复操作的详细执行日志，以便排查问题和了解操作细节。

#### 验收标准

1. THE Backup_System SHALL 为每次备份/恢复操作记录详细的执行日志
2. THE 执行日志 SHALL 以时间线形式展示，包含时间戳、事件类型和描述
3. THE 执行日志 SHALL 支持按事件类型筛选（信息、警告、错误）
4. WHEN 发生错误时，THE 执行日志 SHALL 显示详细的错误信息和堆栈跟踪
5. THE Backup_System SHALL 支持导出执行日志为文本文件

### 需求 5：备份版本管理

**用户故事：** 作为用户，我希望能够查看和管理备份版本，以便选择特定版本进行恢复或清理旧版本。

#### 验收标准

1. THE Backup_System SHALL 显示每个备份计划的所有版本列表
2. THE 版本列表 SHALL 显示版本号、创建时间、大小、文件数量
3. THE Backup_System SHALL 支持从特定版本恢复数据
4. THE Backup_System SHALL 支持删除指定的备份版本
5. THE Backup_System SHALL 支持比较两个版本之间的差异
6. WHEN 版本数量超过保留策略限制时，THE Backup_System SHALL 高亮显示即将被自动清理的版本

### 需求 6：恢复功能增强

**用户故事：** 作为用户，我希望恢复功能更加灵活，能够选择性恢复文件和预览恢复内容。

#### 验收标准

1. THE Backup_System SHALL 支持预览备份内容的文件树结构
2. THE Backup_System SHALL 支持选择性恢复指定的文件或文件夹
3. THE 恢复对话框 SHALL 显示将要恢复的文件列表和总大小
4. THE Backup_System SHALL 支持恢复到自定义目标路径
5. WHEN 目标路径存在同名文件时，THE Backup_System SHALL 提供覆盖、跳过、重命名选项
6. THE 恢复进度 SHALL 显示详细的文件级别进度信息

### 需求 7：健康状态监控

**用户故事：** 作为用户，我希望能够监控备份系统的健康状态，以便及时发现和处理问题。

#### 验收标准

1. THE Backup_System SHALL 显示整体健康状态指示器（健康、警告、错误）
2. THE 健康状态 SHALL 检测存储空间是否充足
3. THE 健康状态 SHALL 检测是否有长时间未执行的备份计划
4. THE 健康状态 SHALL 检测最近是否有失败的备份任务
5. WHEN 检测到问题时，THE Backup_System SHALL 显示具体的问题描述和建议操作
6. THE Backup_System SHALL 支持手动触发健康检查

### 需求 8：备份任务控制

**用户故事：** 作为用户，我希望能够控制正在执行的备份任务，以便在需要时暂停或取消操作。

#### 验收标准

1. WHEN 备份任务正在执行时，THE Backup_System SHALL 提供取消按钮
2. WHEN 用户取消备份任务时，THE Backup_System SHALL 安全地停止任务并清理临时文件
3. THE Backup_System SHALL 在任务列表中显示所有正在执行的任务
4. WHEN 多个任务同时执行时，THE Backup_System SHALL 显示任务队列状态
