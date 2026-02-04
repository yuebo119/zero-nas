# 设计文档

## 概述

本设计文档描述 AI 智能相册功能的重新设计方案，主要解决两个核心问题：

1. **Bug 修复**：AI 处理完成后人物不显示的问题
2. **UI 重设计**：打造更美观、人性化、现代化的 AI 相册页面

### 问题根因分析

通过代码分析，发现人物不显示的根本原因：

- `AIService.ProcessNewPhotoAsync()` 只保存 `Face` 记录到数据库，但不创建 `Person` 记录
- `Person` 记录只在 `ClusterFacesAsync()` 聚类时创建
- 聚类操作需要用户手动触发（点击"重新聚类"按钮）
- 前端 `usePersons` 查询的是 `Persons` 表，如果没有执行聚类，就不会有人物显示

### 解决方案概述

1. **后端**：在照片处理完成后自动触发增量聚类
2. **前端**：重新设计 UI，提供更好的用户体验和实时反馈

## 架构

### 系统架构图

```mermaid
graph TB
    subgraph Frontend["前端 (Next.js 15)"]
        AIAlbumPage["AI 相册页面"]
        PersonGrid["人物网格组件"]
        AIStatusCard["状态卡片组件"]
        SemanticSearch["语义搜索组件"]
        PhotoViewer["照片查看器"]
        
        AIAlbumPage --> PersonGrid
        AIAlbumPage --> AIStatusCard
        AIAlbumPage --> SemanticSearch
        AIAlbumPage --> PhotoViewer
    end
    
    subgraph Backend["后端 (.NET 10)"]
        AIEndpoints["AI API 端点"]
        AIService["AI 服务"]
        PhotoProcessingJob["照片处理任务"]
        OnnxModelManager["ONNX 模型管理器"]
        SignalRHub["SignalR Hub"]
        
        AIEndpoints --> AIService
        AIEndpoints --> PhotoProcessingJob
        AIService --> OnnxModelManager
        PhotoProcessingJob --> AIService
        PhotoProcessingJob --> SignalRHub
    end
    
    subgraph Database["数据库 (SQLite)"]
        Persons["Persons 表"]
        Faces["Faces 表"]
        FileItems["FileItems 表"]
        ImageEmbeddings["ImageEmbeddings 表"]
    end
    
    Frontend <--> Backend
    Backend <--> Database
```

### 数据流图

```mermaid
sequenceDiagram
    participant User as 用户
    participant UI as 前端 UI
    participant API as API 端点
    participant Job as 处理任务
    participant AI as AI 服务
    participant DB as 数据库
    participant Hub as SignalR Hub
    
    User->>UI: 上传照片
    UI->>API: POST /files/upload
    API->>DB: 保存文件记录
    API->>Job: 触发处理任务
    
    Job->>AI: 处理照片
    AI->>AI: 人脸检测
    AI->>AI: 特征提取
    AI->>DB: 保存 Face 记录
    AI->>AI: 增量聚类
    AI->>DB: 创建/更新 Person 记录
    
    Job->>Hub: 推送处理进度
    Hub->>UI: 实时更新
    UI->>User: 显示新识别的人物
```

## 组件和接口

### 后端组件

#### 1. AIService 增强

```csharp
// 文件: backend/src/Nexus.Infrastructure/AI/AIService.cs

/// <summary>
/// AI 服务接口增强 - 添加增量聚类支持
/// </summary>
public interface IAIService
{
    // 现有方法...
    Task<FaceDetectionResult[]> DetectFacesAsync(byte[] imageData);
    Task<float[]> ExtractFaceEmbeddingAsync(byte[] faceImage);
    Task<string[]> ClusterFacesAsync(List<FaceEmbedding> faces);
    Task<string[]> ClassifyImageAsync(byte[] imageData);
    Task<float[]> GetImageEmbeddingAsync(byte[] imageData);
    Task ProcessNewPhotoAsync(string fileId);
    
    // 新增方法
    /// <summary>
    /// 增量聚类 - 将新检测的人脸与现有人物进行匹配
    /// </summary>
    /// <param name="newFaces">新检测到的人脸列表</param>
    /// <param name="userId">用户 ID</param>
    /// <returns>每个人脸对应的 Person ID</returns>
    Task<string[]> IncrementalClusterAsync(List<FaceEmbedding> newFaces, string userId);
}
```

#### 2. PhotoProcessingJob 增强

```csharp
// 文件: backend/src/Nexus.Infrastructure/Jobs/PhotoProcessingJob.cs

/// <summary>
/// 照片处理任务增强 - 添加自动聚类和实时通知
/// </summary>
public class PhotoProcessingJob
{
    // 新增: SignalR Hub 上下文
    private readonly IHubContext<AIProcessingHub> _hubContext;
    
    /// <summary>
    /// 处理照片并自动聚类
    /// </summary>
    public async Task ProcessPhotoWithClusteringAsync(string fileId, string userId)
    {
        // 1. 处理照片（人脸检测、特征提取）
        // 2. 增量聚类（匹配现有人物或创建新人物）
        // 3. 通过 SignalR 推送进度
    }
}
```

#### 3. SignalR Hub

```csharp
// 文件: backend/src/Nexus.API/Hubs/AIProcessingHub.cs

/// <summary>
/// AI 处理实时通知 Hub
/// </summary>
public class AIProcessingHub : Hub
{
    /// <summary>
    /// 加入用户专属组
    /// </summary>
    public async Task JoinUserGroup(string userId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
    }
    
    /// <summary>
    /// 离开用户专属组
    /// </summary>
    public async Task LeaveUserGroup(string userId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user_{userId}");
    }
}

/// <summary>
/// AI 处理进度消息
/// </summary>
public record AIProcessingProgress(
    string PhotoId,
    string PhotoName,
    int ProcessedCount,
    int TotalCount,
    int DetectedFaces,
    string[] NewPersonIds,
    string Status,
    string? Error
);
```

### 前端组件

#### 1. 页面布局组件

```typescript
// 文件: frontend/src/components/ai/AIAlbumLayout.tsx

interface AIAlbumLayoutProps {
  children: React.ReactNode;
  sidebar?: React.ReactNode;
  header?: React.ReactNode;
}

/**
 * AI 相册页面布局组件
 * 提供统一的页面结构：顶部导航 + 主内容区 + 侧边栏
 */
export function AIAlbumLayout({ children, sidebar, header }: AIAlbumLayoutProps);
```

#### 2. 增强的人物卡片组件

```typescript
// 文件: frontend/src/components/ai/PersonCard.tsx

interface PersonCardProps {
  person: Person;
  recentPhotos?: Photo[];  // 新增: 最近照片预览
  selected?: boolean;
  onSelect?: (id: string) => void;
  onNameChange?: (id: string, name: string) => void;
  onClick?: (id: string) => void;
  variant?: 'default' | 'compact' | 'detailed';  // 新增: 卡片变体
}

/**
 * 增强的人物卡片组件
 * 支持多种显示模式和丰富的交互效果
 */
export function PersonCard(props: PersonCardProps);
```

#### 3. 处理状态组件增强

```typescript
// 文件: frontend/src/components/ai/AIStatusCard.tsx

interface AIStatusCardProps {
  status: AIProcessingStatus;
  modelStatus?: ModelStatus;
  realtimeProgress?: AIProcessingProgress;  // 新增: 实时进度
  onDownloadModels?: () => void;
  onStartProcessing?: () => void;
  onStopProcessing?: () => void;
}

/**
 * 增强的 AI 状态卡片组件
 * 支持实时进度显示和更丰富的交互
 */
export function AIStatusCard(props: AIStatusCardProps);
```

#### 4. 欢迎引导组件

```typescript
// 文件: frontend/src/components/ai/WelcomeGuide.tsx

interface WelcomeGuideProps {
  hasPhotos: boolean;
  hasModels: boolean;
  hasPersons: boolean;
  onUploadPhotos?: () => void;
  onDownloadModels?: () => void;
  onStartProcessing?: () => void;
}

/**
 * 欢迎引导组件
 * 为新用户提供功能介绍和操作引导
 */
export function WelcomeGuide(props: WelcomeGuideProps);
```

#### 5. 空状态组件

```typescript
// 文件: frontend/src/components/ai/EmptyState.tsx

interface EmptyStateProps {
  type: 'no-photos' | 'no-persons' | 'no-models' | 'no-results';
  title?: string;
  description?: string;
  action?: {
    label: string;
    onClick: () => void;
  };
}

/**
 * 空状态组件
 * 提供友好的空状态展示和操作引导
 */
export function EmptyState(props: EmptyStateProps);
```

### 接口定义

#### API 接口增强

```typescript
// 文件: frontend/src/types/ai.ts

// 新增: 实时处理进度
export interface AIProcessingProgress {
  photoId: string;
  photoName: string;
  processedCount: number;
  totalCount: number;
  detectedFaces: number;
  newPersonIds: string[];
  status: 'processing' | 'completed' | 'error';
  error?: string;
}

// 新增: 人物详情（包含最近照片）
export interface PersonWithRecentPhotos extends Person {
  recentPhotos: Photo[];
}

// 新增: 增强的人物列表响应
export interface PersonsResponseEnhanced {
  items: PersonWithRecentPhotos[];
  pagination: Pagination;
  stats: {
    totalPersons: number;
    namedPersons: number;
    unnamedPersons: number;
    totalFaces: number;
  };
}
```

## 数据模型

### 数据库模型（无变更）

现有数据库模型保持不变，主要涉及：

- `Persons` - 人物表
- `Faces` - 人脸表
- `FileItems` - 文件表
- `MediaMetadata` - 媒体元数据表
- `ImageEmbeddings` - 图像嵌入向量表

### 前端状态模型

```typescript
// 文件: frontend/src/stores/aiAlbumStore.ts

interface AIAlbumState {
  // 视图状态
  viewMode: 'persons' | 'person-detail' | 'search' | 'tags';
  selectedPersonId: string | null;
  
  // 选择状态
  selectedPersonIds: Set<string>;
  
  // 实时处理状态
  processingProgress: AIProcessingProgress | null;
  isProcessing: boolean;
  
  // UI 状态
  showWelcomeGuide: boolean;
  sidebarCollapsed: boolean;
  
  // 操作方法
  setViewMode: (mode: ViewMode) => void;
  selectPerson: (id: string) => void;
  togglePersonSelection: (id: string) => void;
  clearSelection: () => void;
  setProcessingProgress: (progress: AIProcessingProgress | null) => void;
}
```

## 正确性属性

*正确性属性是指在系统所有有效执行中都应该保持为真的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范和机器可验证正确性保证之间的桥梁。*



基于验收标准的分析，以下是本功能的核心正确性属性：

### 属性 1：增量聚类正确性

*对于任意*新检测到的人脸嵌入向量，如果与现有人物的代表性嵌入向量的余弦距离小于阈值（0.6），则该人脸应被关联到该现有人物；否则应创建新的人物记录。

**验证: 需求 1.1, 1.2**

### 属性 2：人物列表显示完整性

*对于任意*用户的人物列表查询，返回的人物数量应等于数据库中该用户拥有的、至少关联一个人脸的人物记录数量。

**验证: 需求 1.3**

### 属性 3：响应式网格布局

*对于任意*视口宽度，人物网格的列数应满足：移动端（<640px）2列，平板（640-1024px）3-4列，桌面端（>1024px）4-6列。

**验证: 需求 2.3**

### 属性 4：处理状态显示正确性

*对于任意* AI 处理状态数据，进度条显示的百分比应等于 (已处理照片数 / 总照片数) * 100，且模型状态列表应正确反映每个模型的加载状态。

**验证: 需求 3.1, 3.3**

### 属性 5：人物卡片信息完整性

*对于任意*人物数据，人物卡片应显示：封面照片（或默认头像）、名称（或"未命名"占位符）、照片数量，以及最多 4 张最近照片的缩略图预览。

**验证: 需求 4.1, 4.3**

### 属性 6：多选模式功能

*对于任意*人物列表，用户应能选择多个人物，选中状态应正确反映在 UI 上，且选中的人物 ID 集合应与用户操作一致。

**验证: 需求 4.5**

### 属性 7：搜索结果排序

*对于任意*语义搜索结果列表，结果应按相似度分数降序排列，即对于任意相邻的两个结果 results[i] 和 results[i+1]，应满足 results[i].score >= results[i+1].score。

**验证: 需求 5.3**

### 属性 8：搜索历史管理

*对于任意*搜索历史记录和新搜索词，添加新搜索词后：(1) 新词应出现在历史记录的第一位；(2) 如果新词已存在，应移动到第一位而非重复添加；(3) 历史记录长度不应超过最大限制（10条）。

**验证: 需求 5.5**

### 属性 9：人物详情视图数据正确性

*对于任意*人物详情视图，应显示：(1) 该人物的所有关联照片，按拍摄时间倒序排列；(2) 人物信息卡片包含名称、照片数量；(3) 支持批量选择照片。

**验证: 需求 7.1, 7.2, 7.4**

### 属性 10：实时更新机制

*对于任意* SignalR 推送的处理进度消息，前端应在收到消息后立即更新：(1) 处理进度显示；(2) 如果有新识别的人物，自动添加到人物列表；(3) 处理完成后刷新统计数据。

**验证: 需求 8.1, 8.2, 8.3, 8.5**

### 属性 11：移动端响应式布局

*对于任意*移动端视口（宽度 < 640px），人物网格应显示 2 列，卡片尺寸应适配触摸操作（最小触摸目标 44x44px）。

**验证: 需求 9.2**

### 属性 12：虚拟滚动性能

*对于任意*大量数据（>100 个人物），虚拟滚动应只渲染可视区域内的元素，DOM 节点数量应保持在合理范围内（<50 个可见项）。

**验证: 需求 10.1**

### 属性 13：图片懒加载

*对于任意*图片列表，只有进入可视区域的图片才应发起加载请求，未进入可视区域的图片不应加载。

**验证: 需求 10.2**

### 属性 14：数据缓存

*对于任意*已加载的数据，在缓存有效期内重复请求应使用缓存数据，不应发起新的网络请求。

**验证: 需求 10.4**

## 错误处理

### 后端错误处理

| 错误场景 | 错误码 | 处理方式 |
|---------|--------|---------|
| AI 模型未加载 | `AI_MODEL_NOT_LOADED` | 返回 400，提示用户下载模型 |
| 照片文件不存在 | `FILE_NOT_FOUND` | 返回 404，记录错误日志 |
| 人脸检测失败 | `FACE_DETECTION_FAILED` | 标记照片为已处理（无人脸），继续处理下一张 |
| 聚类失败 | `CLUSTERING_FAILED` | 保留人脸记录，不关联人物，记录错误日志 |
| 数据库操作失败 | `DATABASE_ERROR` | 返回 500，记录详细错误日志 |

### 前端错误处理

| 错误场景 | 处理方式 |
|---------|---------|
| API 请求失败 | 显示 toast 错误提示，提供重试按钮 |
| 图片加载失败 | 显示默认占位图，记录错误 |
| SignalR 连接断开 | 自动重连，显示连接状态指示器 |
| 数据解析错误 | 显示友好错误提示，记录错误详情 |

### 错误恢复策略

```typescript
// 文件: frontend/src/lib/error-recovery.ts

/**
 * 错误恢复策略配置
 */
export const errorRecoveryConfig = {
  // API 请求重试配置
  apiRetry: {
    maxRetries: 3,
    retryDelay: 1000,
    backoffMultiplier: 2,
  },
  
  // SignalR 重连配置
  signalRReconnect: {
    maxRetries: 5,
    retryDelay: 2000,
    backoffMultiplier: 1.5,
  },
  
  // 图片加载重试配置
  imageRetry: {
    maxRetries: 2,
    retryDelay: 500,
  },
};
```

## 测试策略

### 双重测试方法

本功能采用单元测试和属性测试相结合的测试策略：

- **单元测试**：验证特定示例、边界情况和错误条件
- **属性测试**：验证所有输入的通用属性

### 单元测试

#### 后端单元测试

```csharp
// 文件: backend/tests/Nexus.Infrastructure.Tests/AI/AIServiceTests.cs

[Fact]
public async Task ProcessNewPhotoAsync_WithFaces_ShouldCreatePersonRecords()
{
    // 测试照片处理后是否正确创建人物记录
}

[Fact]
public async Task IncrementalClusterAsync_SimilarFace_ShouldMatchExistingPerson()
{
    // 测试相似人脸是否正确匹配到现有人物
}

[Fact]
public async Task IncrementalClusterAsync_DifferentFace_ShouldCreateNewPerson()
{
    // 测试不同人脸是否创建新人物
}
```

#### 前端单元测试

```typescript
// 文件: frontend/src/components/ai/__tests__/PersonGrid.test.tsx

describe('PersonGrid', () => {
  it('should render all persons', () => {
    // 测试是否渲染所有人物
  });
  
  it('should show empty state when no persons', () => {
    // 测试空状态显示
  });
  
  it('should handle multi-select correctly', () => {
    // 测试多选功能
  });
});
```

### 属性测试

#### 属性测试配置

- **测试框架**：后端使用 FsCheck，前端使用 fast-check
- **最小迭代次数**：100 次
- **标签格式**：`Feature: ai-album-redesign, Property {number}: {property_text}`

#### 后端属性测试

```csharp
// 文件: backend/tests/Nexus.Infrastructure.Tests/AI/AIServicePropertyTests.cs

/// <summary>
/// Feature: ai-album-redesign, Property 1: 增量聚类正确性
/// </summary>
[Property(MaxTest = 100)]
public Property IncrementalClustering_ShouldMatchOrCreatePerson(
    float[] newEmbedding,
    List<float[]> existingEmbeddings)
{
    // 属性测试：验证增量聚类的正确性
}

/// <summary>
/// Feature: ai-album-redesign, Property 2: 人物列表显示完整性
/// </summary>
[Property(MaxTest = 100)]
public Property GetPersons_ShouldReturnAllPersonsWithFaces(
    List<Person> persons,
    List<Face> faces)
{
    // 属性测试：验证人物列表的完整性
}
```

#### 前端属性测试

```typescript
// 文件: frontend/src/lib/__tests__/ai-utils.property.test.ts

import * as fc from 'fast-check';

/**
 * Feature: ai-album-redesign, Property 7: 搜索结果排序
 */
test('sortByScore should sort results in descending order', () => {
  fc.assert(
    fc.property(
      fc.array(fc.record({
        id: fc.string(),
        name: fc.string(),
        thumbnailUrl: fc.string(),
        score: fc.float({ min: 0, max: 1 }),
        takenAt: fc.string(),
      })),
      (results) => {
        const sorted = sortByScore(results);
        for (let i = 0; i < sorted.length - 1; i++) {
          expect(sorted[i].score).toBeGreaterThanOrEqual(sorted[i + 1].score);
        }
      }
    ),
    { numRuns: 100 }
  );
});

/**
 * Feature: ai-album-redesign, Property 8: 搜索历史管理
 */
test('addToSearchHistory should maintain correct order and limit', () => {
  fc.assert(
    fc.property(
      fc.array(fc.string({ minLength: 1 }), { maxLength: 20 }),
      fc.string({ minLength: 1 }),
      (history, newQuery) => {
        const result = addToSearchHistory(history, newQuery);
        // 新词应在第一位
        expect(result[0]).toBe(newQuery.trim());
        // 长度不超过限制
        expect(result.length).toBeLessThanOrEqual(MAX_SEARCH_HISTORY_LENGTH);
        // 无重复
        expect(new Set(result).size).toBe(result.length);
      }
    ),
    { numRuns: 100 }
  );
});
```

### 集成测试

```typescript
// 文件: frontend/src/app/(dashboard)/ai-album/__tests__/page.integration.test.tsx

describe('AI Album Page Integration', () => {
  it('should display persons after AI processing completes', async () => {
    // 集成测试：验证 AI 处理完成后人物显示
  });
  
  it('should update in real-time via SignalR', async () => {
    // 集成测试：验证 SignalR 实时更新
  });
});
```

### 测试覆盖率目标

| 测试类型 | 覆盖率目标 |
|---------|-----------|
| 后端单元测试 | ≥ 80% |
| 后端属性测试 | 所有正确性属性 |
| 前端单元测试 | ≥ 75% |
| 前端属性测试 | 所有正确性属性 |
| 集成测试 | 核心用户流程 |
