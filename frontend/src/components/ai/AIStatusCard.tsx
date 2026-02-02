'use client';

import { Brain, Users, Image, Clock, CheckCircle, AlertCircle, Loader2, Cpu } from 'lucide-react';
import { Progress } from '@/components/ui/progress';
import type { AIProcessingStatus, ModelStatus } from '@/types/ai';

interface AIStatusCardProps {
  status: AIProcessingStatus;
  modelStatus?: ModelStatus;
}

/**
 * AI 处理状态卡片
 * 显示 AI 处理进度和模型状态
 * Requirements: 9.1, 9.2
 */
export function AIStatusCard({ status, modelStatus }: AIStatusCardProps) {
  const progressPercent = status.totalPhotos > 0
    ? Math.round((status.processedPhotos / status.totalPhotos) * 100)
    : 0;

  // 模型名称映射
  const modelNameMap: Record<string, string> = {
    FaceDetection: '人脸检测',
    FaceRecognition: '人脸识别',
    ClipImage: '图像编码',
    ClipText: '文本编码',
    SemanticSearch: '语义搜索',
  };

  return (
    <div className="rounded-xl border bg-card p-6">
      {/* 标题 */}
      <div className="flex items-center gap-3 mb-6">
        <div className={`p-2 rounded-lg ${status.isProcessing ? 'bg-primary/20' : 'bg-primary/10'}`}>
          {status.isProcessing ? (
            <Loader2 className="w-6 h-6 text-primary animate-spin" />
          ) : (
            <Brain className="w-6 h-6 text-primary" />
          )}
        </div>
        <div>
          <h3 className="font-semibold">AI 处理状态</h3>
          <p className="text-sm text-muted-foreground">
            {status.isProcessing ? (
              <span className="text-primary">正在处理中...</span>
            ) : (
              '空闲'
            )}
          </p>
        </div>
      </div>

      {/* 处理进度 */}
      <div className="mb-6">
        <div className="flex items-center justify-between mb-2">
          <span className="text-sm text-muted-foreground">处理进度</span>
          <span className="text-sm font-medium">{progressPercent}%</span>
        </div>
        <Progress value={progressPercent} className="h-2" />
        <p className="text-xs text-muted-foreground mt-2">
          已处理 {status.processedPhotos} / {status.totalPhotos} 张照片
        </p>
      </div>

      {/* 统计数据 */}
      <div className="grid grid-cols-2 gap-4 mb-6">
        <div className="flex items-center gap-3 p-3 rounded-lg bg-muted/50">
          <div className="p-2 rounded-lg bg-blue-500/10">
            <Image className="w-5 h-5 text-blue-500" />
          </div>
          <div>
            <p className="text-xl font-bold">{status.totalPhotos}</p>
            <p className="text-xs text-muted-foreground">总照片</p>
          </div>
        </div>

        <div className="flex items-center gap-3 p-3 rounded-lg bg-muted/50">
          <div className="p-2 rounded-lg bg-green-500/10">
            <Users className="w-5 h-5 text-green-500" />
          </div>
          <div>
            <p className="text-xl font-bold">{status.identifiedPersons}</p>
            <p className="text-xs text-muted-foreground">识别人物</p>
          </div>
        </div>

        <div className="flex items-center gap-3 p-3 rounded-lg bg-muted/50">
          <div className="p-2 rounded-lg bg-purple-500/10">
            <CheckCircle className="w-5 h-5 text-purple-500" />
          </div>
          <div>
            <p className="text-xl font-bold">{status.detectedFaces}</p>
            <p className="text-xs text-muted-foreground">检测人脸</p>
          </div>
        </div>

        <div className="flex items-center gap-3 p-3 rounded-lg bg-muted/50">
          <div className="p-2 rounded-lg bg-orange-500/10">
            <Clock className="w-5 h-5 text-orange-500" />
          </div>
          <div>
            <p className="text-xl font-bold">{status.pendingPhotos}</p>
            <p className="text-xs text-muted-foreground">待处理</p>
          </div>
        </div>
      </div>

      {/* 模型状态 */}
      {modelStatus && (
        <div className="pt-4 border-t">
          <div className="flex items-center gap-2 mb-3">
            <Cpu className="w-4 h-4 text-muted-foreground" />
            <h4 className="text-sm font-medium">AI 模型状态</h4>
          </div>
          
          {modelStatus.isInitialized ? (
            <div className="space-y-2">
              {Object.entries(modelStatus.models).map(([name, loaded]) => (
                <div key={name} className="flex items-center justify-between py-1">
                  <span className="text-sm text-muted-foreground">
                    {modelNameMap[name] || name}
                  </span>
                  {loaded ? (
                    <span className="flex items-center text-xs text-green-500 bg-green-500/10 px-2 py-0.5 rounded-full">
                      <CheckCircle className="w-3 h-3 mr-1" />
                      已加载
                    </span>
                  ) : (
                    <span className="flex items-center text-xs text-muted-foreground bg-muted px-2 py-0.5 rounded-full">
                      <AlertCircle className="w-3 h-3 mr-1" />
                      未加载
                    </span>
                  )}
                </div>
              ))}
            </div>
          ) : (
            <div className="text-center py-4 text-sm text-muted-foreground">
              <AlertCircle className="w-8 h-8 mx-auto mb-2 text-yellow-500" />
              <p>AI 模型未初始化</p>
              <p className="text-xs mt-1">请确保模型文件已正确配置</p>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
