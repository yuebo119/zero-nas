/**
 * ffmpeg 检测与一键安装类型定义
 */

export type FfmpegInstallTarget = 'project' | 'system';

export type FfmpegInstallState =
  | 'idle'
  | 'downloading'
  | 'extracting'
  | 'verifying'
  | 'completed'
  | 'failed'
  | 'cancelled';

export interface FfmpegInstallProgress {
  state: FfmpegInstallState;
  target: FfmpegInstallTarget | string;
  downloadedBytes: number;
  totalBytes: number;
  percent: number;
  message: string;
  error: string | null;
  installedPath: string | null;
  version: string | null;
  startedAt: string | null;
  completedAt: string | null;
}

export interface FfmpegStatus {
  available: boolean;
  executablePath: string | null;
  source: 'env' | 'project' | 'system' | 'path' | string | null;
  version: string | null;
  projectInstallDirectory: string;
  systemInstallDirectory: string;
  recommendedTarget: FfmpegInstallTarget | string;
  canAutoInstall: boolean;
  platformNote: string | null;
  progress: FfmpegInstallProgress;
}
