"use client";

/**
 * 目录配置面板
 * 
 * 提供各模块根目录的配置管理界面
 */

import { useState, useEffect, useCallback } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import {
  Folder,
  FolderOpen,
  HardDrive,
  Download,
  Archive,
  Image,
  Loader2,
  CheckCircle2,
  XCircle,
  Search,
  AlertTriangle,
  Brain,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Card } from "@/components/ui/card";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { DirectoryPicker } from "@/components/common";
import {
  useRootDirectory,
  useSetRootDirectory,
  useValidatePath,
  useDirectories,
  useUpdateDirectories,
} from "@/hooks/useSettings";
import { useMediaDirectories } from "@/hooks/useMedia";
import { useModelStatus } from "@/hooks/useAI";
import { cn } from "@/lib/utils";

/**
 * 验证状态类型
 */
type ValidationStatus = "idle" | "validating" | "valid" | "invalid";

/**
 * 目录配置项接口
 */
interface DirectoryConfigItem {
  id: string;
  label: string;
  description: string;
  icon: React.ElementType;
  iconColor: string;
  path: string;
  isConfigured: boolean;
  onSave: (path: string) => Promise<void>;
  isSaving: boolean;
}

/**
 * 目录配置面板组件
 */
export function DirectoryConfigPanel() {
  const t = useTranslations('settings');
  const tc = useTranslations('common');

  // 文件管理根目录
  const { data: rootDirData, isLoading: isLoadingRootDir } = useRootDirectory();
  const setRootDirectory = useSetRootDirectory();

  // 各模块目录配置（服务端持久化）
  const { data: directoriesData } = useDirectories();
  const updateDirectories = useUpdateDirectories();
  
  // 媒体目录（AI相册）
  const { data: mediaDirData, isLoading: isLoadingMediaDir } = useMediaDirectories();
  
  // AI模型状态
  const { data: modelStatusData } = useModelStatus();
  
  // 本地状态
  const [fileManagerPath, setFileManagerPath] = useState("");
  const [storagePath, setStoragePath] = useState("");
  const [downloadPath, setDownloadPath] = useState("");
  const [backupPath, setBackupPath] = useState("");
  const [aiModelPath, setAiModelPath] = useState("");
  
  // 验证状态
  const [validationStates, setValidationStates] = useState<Record<string, ValidationStatus>>({});
  const [validationErrors, setValidationErrors] = useState<Record<string, string>>({});
  
  // 目录选择器状态
  const [pickerOpen, setPickerOpen] = useState(false);
  const [activeConfigId, setActiveConfigId] = useState<string | null>(null);
  
  // 验证路径 mutation
  const validatePath = useValidatePath();

  // 初始化数据
  useEffect(() => {
    if (rootDirData) {
      setFileManagerPath(rootDirData.path || "");
    }
  }, [rootDirData]);

  // 从服务端加载各模块目录配置；服务端没有值时回退读取历史 localStorage 值
  // （一次性迁移：保存后以服务端为准，localStorage 不再写入）
  useEffect(() => {
    if (!directoriesData) return;
    setStoragePath(directoriesData.storageRoot ?? localStorage.getItem("nexus_storage_root") ?? "");
    setDownloadPath(directoriesData.downloadDirectory ?? localStorage.getItem("nexus_download_dir") ?? "");
    setBackupPath(directoriesData.backupDirectory ?? localStorage.getItem("nexus_backup_dir") ?? "");
    setAiModelPath(directoriesData.aiModelsDirectory ?? localStorage.getItem("nexus_ai_model_path") ?? "");
  }, [directoriesData]);

  // AI模型路径：如果服务端与历史记录都没有值，使用后端返回的默认路径
  useEffect(() => {
    if (!aiModelPath && modelStatusData?.modelsPath) {
      setAiModelPath(modelStatusData.modelsPath);
    }
  }, [modelStatusData?.modelsPath, aiModelPath]);

  /**
   * 验证路径
   */
  const handleValidate = useCallback(async (configId: string, path: string): Promise<boolean> => {
    if (!path.trim()) {
      setValidationStates(prev => ({ ...prev, [configId]: "invalid" }));
      setValidationErrors(prev => ({ ...prev, [configId]: t('directories.enterDirectoryPath') }));
      return false;
    }

    setValidationStates(prev => ({ ...prev, [configId]: "validating" }));
    setValidationErrors(prev => {
      const newErrors = { ...prev };
      delete newErrors[configId];
      return newErrors;
    });

    try {
      const result = await validatePath.mutateAsync({ path: path.trim() });
      
      if (result.isValid && result.isAccessible) {
        setValidationStates(prev => ({ ...prev, [configId]: "valid" }));
        return true;
      } else {
        setValidationStates(prev => ({ ...prev, [configId]: "invalid" }));
        setValidationErrors(prev => ({ 
          ...prev, 
          [configId]: result.errorMessage || t('directories.pathInvalidOrInaccessible')
        }));
        return false;
      }
    } catch {
      setValidationStates(prev => ({ ...prev, [configId]: "invalid" }));
      setValidationErrors(prev => ({ ...prev, [configId]: t('directories.validationFailed') }));
      return false;
    }
  }, [validatePath, t]);

  /**
   * 保存文件管理根目录
   */
  const handleSaveFileManager = useCallback(async (path: string) => {
    const isValid = await handleValidate("fileManager", path);
    if (!isValid) return;

    try {
      await setRootDirectory.mutateAsync({ path: path.trim() });
      toast.success(t('directories.toast.fileManagerSaved'));
    } catch {
      toast.error(t('directories.toast.saveFailed'));
    }
  }, [handleValidate, setRootDirectory, t]);

  /**
   * 保存存储管理根目录
   */
  const handleSaveStorage = useCallback(async (path: string) => {
    const isValid = await handleValidate("storage", path);
    if (!isValid) return;

    try {
      await updateDirectories.mutateAsync({ storageRoot: path.trim() });
      toast.success(t('directories.toast.storageSaved'));
    } catch {
      toast.error(t('directories.toast.saveFailed'));
    }
  }, [handleValidate, updateDirectories, t]);

  /**
   * 保存下载中心目录
   */
  const handleSaveDownload = useCallback(async (path: string) => {
    const isValid = await handleValidate("download", path);
    if (!isValid) return;

    try {
      await updateDirectories.mutateAsync({ downloadDirectory: path.trim() });
      toast.success(t('directories.toast.downloadSaved'));
    } catch {
      toast.error(t('directories.toast.saveFailed'));
    }
  }, [handleValidate, updateDirectories, t]);

  /**
   * 保存备份还原目录
   */
  const handleSaveBackup = useCallback(async (path: string) => {
    const isValid = await handleValidate("backup", path);
    if (!isValid) return;

    try {
      await updateDirectories.mutateAsync({ backupDirectory: path.trim() });
      toast.success(t('directories.toast.backupSaved'));
    } catch {
      toast.error(t('directories.toast.saveFailed'));
    }
  }, [handleValidate, updateDirectories, t]);

  /**
   * 保存AI模型目录
   */
  const handleSaveAiModel = useCallback(async (path: string) => {
    const isValid = await handleValidate("aiModel", path);
    if (!isValid) return;

    try {
      await updateDirectories.mutateAsync({ aiModelsDirectory: path.trim() });
      toast.success(t('directories.toast.aiModelSaved'));
    } catch {
      toast.error(t('directories.toast.saveFailed'));
    }
  }, [handleValidate, updateDirectories, t]);

  /**
   * 打开目录选择器
   */
  const handleOpenPicker = (configId: string) => {
    setActiveConfigId(configId);
    setPickerOpen(true);
  };

  /**
   * 处理目录选择
   */
  const handleDirectorySelect = (path: string) => {
    if (!activeConfigId) return;

    switch (activeConfigId) {
      case "fileManager":
        setFileManagerPath(path);
        break;
      case "storage":
        setStoragePath(path);
        break;
      case "download":
        setDownloadPath(path);
        break;
      case "backup":
        setBackupPath(path);
        break;
      case "aiModel":
        setAiModelPath(path);
        break;
    }

    // 重置验证状态
    setValidationStates(prev => ({ ...prev, [activeConfigId]: "idle" }));
    setValidationErrors(prev => {
      const newErrors = { ...prev };
      delete newErrors[activeConfigId];
      return newErrors;
    });
  };

  /**
   * 获取验证状态图标
   */
  const getValidationIcon = (configId: string) => {
    const status = validationStates[configId];
    switch (status) {
      case "validating":
        return <Loader2 className="h-4 w-4 animate-spin text-muted-foreground" />;
      case "valid":
        return <CheckCircle2 className="h-4 w-4 text-green-500" />;
      case "invalid":
        return <XCircle className="h-4 w-4 text-destructive" />;
      default:
        return null;
    }
  };

  // 加载状态
  if (isLoadingRootDir || isLoadingMediaDir) {
    return (
      <div className="flex items-center justify-center py-8">
        <Loader2 className="h-8 w-8 animate-spin text-primary" />
      </div>
    );
  }

  // 目录配置列表
  const directoryConfigs: DirectoryConfigItem[] = [
    {
      id: "fileManager",
      label: t('directories.items.fileManager.label'),
      description: t('directories.items.fileManager.description'),
      icon: Folder,
      iconColor: "text-blue-500",
      path: fileManagerPath,
      isConfigured: rootDirData?.isConfigured || false,
      onSave: handleSaveFileManager,
      isSaving: setRootDirectory.isPending,
    },
    {
      id: "media",
      label: t('directories.items.media.label'),
      description: t('directories.items.media.description'),
      icon: Image,
      iconColor: "text-purple-500",
      path: mediaDirData?.directories?.[0]?.path || "",
      isConfigured: mediaDirData?.isConfigured || false,
      onSave: async () => {
        toast.info(t('directories.goToMediaCenterToast'));
      },
      isSaving: false,
    },
    {
      id: "storage",
      label: t('directories.items.storage.label'),
      description: t('directories.items.storage.description'),
      icon: HardDrive,
      iconColor: "text-orange-500",
      path: storagePath,
      isConfigured: !!storagePath,
      onSave: handleSaveStorage,
      isSaving: false,
    },
    {
      id: "download",
      label: t('directories.items.download.label'),
      description: t('directories.items.download.description'),
      icon: Download,
      iconColor: "text-green-500",
      path: downloadPath,
      isConfigured: !!downloadPath,
      onSave: handleSaveDownload,
      isSaving: false,
    },
    {
      id: "backup",
      label: t('directories.items.backup.label'),
      description: t('directories.items.backup.description'),
      icon: Archive,
      iconColor: "text-amber-500",
      path: backupPath,
      isConfigured: !!backupPath,
      onSave: handleSaveBackup,
      isSaving: false,
    },
    {
      id: "aiModel",
      label: t('directories.items.aiModel.label'),
      description: t('directories.items.aiModel.description'),
      icon: Brain,
      iconColor: "text-pink-500",
      path: aiModelPath,
      isConfigured: !!aiModelPath,
      onSave: handleSaveAiModel,
      isSaving: false,
    },
  ];

  return (
    <div className="space-y-6">
      <Alert>
        <FolderOpen className="h-4 w-4" />
        <AlertDescription>
          {t('directories.alert')}
        </AlertDescription>
      </Alert>

      {directoryConfigs.map((config) => (
        <DirectoryConfigCard
          key={config.id}
          config={config}
          validationStatus={validationStates[config.id]}
          validationError={validationErrors[config.id]}
          validationIcon={getValidationIcon(config.id)}
          onPathChange={(path) => {
            switch (config.id) {
              case "fileManager":
                setFileManagerPath(path);
                break;
              case "storage":
                setStoragePath(path);
                break;
              case "download":
                setDownloadPath(path);
                break;
              case "backup":
                setBackupPath(path);
                break;
              case "aiModel":
                setAiModelPath(path);
                break;
            }
            setValidationStates(prev => ({ ...prev, [config.id]: "idle" }));
          }}
          onBrowse={() => handleOpenPicker(config.id)}
          onValidate={() => handleValidate(config.id, config.path)}
          isValidating={validatePath.isPending && activeConfigId === config.id}
          t={t}
          tc={tc}
        />
      ))}

      {/* 目录选择器 */}
      <DirectoryPicker
        open={pickerOpen}
        onOpenChange={setPickerOpen}
        onSelect={handleDirectorySelect}
        initialPath={
          activeConfigId === "fileManager" ? fileManagerPath :
          activeConfigId === "storage" ? storagePath :
          activeConfigId === "download" ? downloadPath :
          activeConfigId === "backup" ? backupPath :
          activeConfigId === "aiModel" ? aiModelPath : ""
        }
        title={t('directories.selectDirectory')}
        description={t('directories.browseDescription')}
      />
    </div>
  );
}

/**
 * 目录配置卡片组件
 */
interface DirectoryConfigCardProps {
  config: DirectoryConfigItem;
  validationStatus?: ValidationStatus;
  validationError?: string;
  validationIcon: React.ReactNode;
  onPathChange: (path: string) => void;
  onBrowse: () => void;
  onValidate: () => void;
  isValidating: boolean;
  t: ReturnType<typeof useTranslations>;
  tc: ReturnType<typeof useTranslations>;
}

function DirectoryConfigCard({
  config,
  validationStatus,
  validationError,
  validationIcon,
  onPathChange,
  onBrowse,
  onValidate,
  isValidating,
  t,
  tc,
}: DirectoryConfigCardProps) {
  const Icon = config.icon;
  const isMediaConfig = config.id === "media";

  return (
    <Card className="p-4 sm:p-6">
      <div className="flex items-start gap-4">
        <div className={cn("p-2 rounded-lg bg-muted", config.iconColor)}>
          <Icon className="h-5 w-5" />
        </div>
        <div className="flex-1 space-y-4">
          <div>
            <h3 className="font-semibold flex items-center gap-2">
              {config.label}
              {config.isConfigured && (
                <span className="text-xs px-2 py-0.5 rounded-full bg-green-100 text-green-700 dark:bg-green-900 dark:text-green-300">
                  {t('directories.configured')}
                </span>
              )}
            </h3>
            <p className="text-sm text-muted-foreground mt-1">
              {config.description}
            </p>
          </div>

          {isMediaConfig ? (
            // 媒体目录特殊处理
            <div className="space-y-2">
              {config.path ? (
                <div className="flex items-center gap-2 p-2 rounded-md bg-muted">
                  <FolderOpen className="h-4 w-4 text-muted-foreground" />
                  <span className="text-sm truncate">{config.path}</span>
                </div>
              ) : (
                <p className="text-sm text-muted-foreground">{t('directories.notConfiguredMedia')}</p>
              )}
              <Button
                variant="outline"
                size="sm"
                onClick={() => config.onSave("")}
              >
                {t('directories.goToMediaCenter')}
              </Button>
            </div>
          ) : (
            // 其他目录配置
            <div className="space-y-3">
              <div className="flex gap-2">
                <div className="relative flex-1">
                  <Input
                    placeholder={t('directories.inputPlaceholder')}
                    value={config.path}
                    onChange={(e) => onPathChange(e.target.value)}
                    className={cn(
                      "pr-8",
                      validationStatus === "valid" && "border-green-500 focus-visible:ring-green-500",
                      validationStatus === "invalid" && "border-destructive focus-visible:ring-destructive"
                    )}
                  />
                  <div className="absolute right-2 top-1/2 -translate-y-1/2">
                    {validationIcon}
                  </div>
                </div>
                <Button
                  variant="outline"
                  onClick={onBrowse}
                  type="button"
                >
                  <Search className="h-4 w-4 mr-1" />
                  {t('directories.browse')}
                </Button>
              </div>

              {validationError && (
                <Alert variant="destructive" className="py-2">
                  <AlertTriangle className="h-4 w-4" />
                  <AlertDescription>{validationError}</AlertDescription>
                </Alert>
              )}

              {validationStatus === "valid" && (
                <Alert className="py-2 border-green-500 bg-green-50 dark:bg-green-950">
                  <CheckCircle2 className="h-4 w-4 text-green-500" />
                  <AlertDescription className="text-green-700 dark:text-green-300">
                    {t('directories.pathValid')}
                  </AlertDescription>
                </Alert>
              )}

              <div className="flex gap-2">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={onValidate}
                  disabled={!config.path.trim() || isValidating}
                >
                  {isValidating ? (
                    <Loader2 className="h-4 w-4 animate-spin mr-1" />
                  ) : null}
                  {t('directories.validatePath')}
                </Button>
                <Button
                  size="sm"
                  onClick={() => config.onSave(config.path)}
                  disabled={config.isSaving || (validationStatus !== "valid" && validationStatus !== "idle")}
                >
                  {config.isSaving ? (
                    <Loader2 className="h-4 w-4 animate-spin mr-1" />
                  ) : null}
                  {tc('actions.save')}
                </Button>
              </div>
            </div>
          )}
        </div>
      </div>
    </Card>
  );
}
