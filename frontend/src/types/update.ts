/**
 * 系统更新（升级检测、升级包下载与升级流程）类型定义
 */

export type UpdateDownloadState =
  | 'idle'
  | 'downloading'
  | 'verifying'
  | 'completed'
  | 'failed'
  | 'cancelled';

export interface UpdateReleaseAsset {
  name: string;
  size: number;
  downloadUrl: string | null;
  digest: string | null;
}

export interface UpdateRelease {
  version: string;
  tagName: string;
  name: string;
  notes: string | null;
  publishedAt: string | null;
  htmlUrl: string;
  prerelease: boolean;
  packageName: string | null;
  packageUrl: string | null;
  packageSize: number | null;
  packageDigest: string | null;
  packageSource: string | null;
  assets: UpdateReleaseAsset[];
}

export interface UpdateDownloadProgress {
  state: UpdateDownloadState;
  version: string | null;
  fileName: string | null;
  downloadedBytes: number;
  totalBytes: number;
  percent: number;
  message: string;
  error: string | null;
  savedPath: string | null;
  sha256: string | null;
  verified: boolean;
  checksumSource: string | null;
  startedAt: string | null;
  completedAt: string | null;
}

export interface UpdateUpgradeStep {
  id: string;
  commands: string[];
}

export interface UpdateEnvironment {
  deploymentMode: string;
  operatingSystem: string;
  architecture: string;
  dataDirectory: string;
  updateDirectory: string;
}

export interface UpdateStatus {
  currentVersion: string;
  enabled: boolean;
  updateAvailable: boolean;
  checking: boolean;
  checkedAt: string | null;
  repository: string;
  includePrereleases: boolean;
  checkIntervalMinutes: number;
  latestRelease: UpdateRelease | null;
  error: string | null;
  environment: UpdateEnvironment;
  upgradeSteps: UpdateUpgradeStep[];
  download: UpdateDownloadProgress;
}

export interface UpdateUpgradeScript {
  fileName: string;
  content: string;
  deploymentMode: string;
  version: string;
}
