"use client";

/**
 * 目录配置面板
 * 
 * 提供各模块根目录的配置管理界面：
 * - 文件管理根目录
 * - AI相册根目录（媒体目录）
 * - 存储管理根目录（默认整个系统磁盘）
 * - 下载中心目录
 * - 备份还原目录
 */

import { useState, useEffect, useCallback } from "react";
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
  // 文件管理根目录
  const { data: rootDirData, isLoading: isLoadingRootDir } = useRootDirectory();
  const setRootDirectory = useSetRootDirectory();
  
  // 媒体目录（AI相册）
  const { data: mediaDirData, isLoading: isLoadingMediaDir } = useMediaDirectories();
  
  // AI模型状态（获取默认模型路径）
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

  // 从 localStorage 加载其他目录配置
  useEffect(() => {
    const savedStorage = localStorage.getItem("nexus_storage_root");
    const savedDownload = localStorage.getItem("nexus_download_dir");
    const savedBackup = localStorage.getItem("nexus_backup_dir");
    const savedAiModel = localStorage.getItem("nexus_ai_model_path");
    
    if (savedStorage) setStoragePath(savedStorage);
    if (savedDownload) setDownloadPath(savedDownload);
    if (savedBackup) setBackupPath(savedBackup);
    if (savedAiModel) setAiModelPath(savedAiModel);
  }, []);

  // AI模型路径：如果没有保存的值，使用后端返回的默认路径
  useEffect(() => {
    const savedAiModel = localStorage.getItem("nexus_ai_model_path");
    if (!savedAiModel && modelStatusData?.modelsPath && !aiModelPath) {
      setAiModelPath(modelStatusData.modelsPath);
    }
  }, [modelStatusData?.modelsPath, aiModelPath]);

  /**
   * 验证路径
   */
  const handleValidate = useCallback(async (configId: string, path: string): Promise<boolean> => {
    if (!path.trim()) {
      setValidationStates(prev => ({ ...prev, [configId]: "invalid" }));
      setValidationErrors(prev => ({ ...prev, [configId]: "请输入目录路径" }));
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
          [configId]: result.errorMessage || "路径无效或不可访问" 
        }));
        return false;
      }
    } catch {
      setValidationStates(prev => ({ ...prev, [configId]: "invalid" }));
      setValidationErrors(prev => ({ ...prev, [configId]: "验证失败，请检查路径是否正确" }));
      return false;
    }
  }, [validatePath]);

  /**
   * 保存文件管理根目录
   */
  const handleSaveFileManager = useCallback(async (path: string) => {
    const isValid = await handleValidate("fileManager", path);
    if (!isValid) return;

    try {
      await setRootDirectory.mutateAsync({ path: path.trim() });
      toast.success("文件管理根目录已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  }, [handleValidate, setRootDirectory]);

  /**
   * 保存存储管理根目录
   */
  const handleSaveStorage = useCallback(async (path: string) => {
    const isValid = await handleValidate("storage", path);
    if (!isValid) return;

    localStorage.setItem("nexus_storage_root", path.trim());
    toast.success("存储管理根目录已保存");
  }, [handleValidate]);

  /**
   * 保存下载中心目录
   */
  const handleSaveDownload = useCallback(async (path: string) => {
    const isValid = await handleValidate("download", path);
    if (!isValid) return;

    localStorage.setItem("nexus_download_dir", path.trim());
    toast.success("下载中心目录已保存");
  }, [handleValidate]);

  /**
   * 保存备份还原目录
   */
  const handleSaveBackup = useCallback(async (path: string) => {
    const isValid = await handleValidate("backup", path);
    if (!isValid) return;

    localStorage.setItem("nexus_backup_dir", path.trim());
    toast.success("备份还原目录已保存");
  }, [handleValidate]);

  /**
   * 保存AI模型目录
   */
  const handleSaveAiModel = useCallback(async (path: string) => {
    const isValid = await handleValidate("aiModel", path);
    if (!isValid) return;

    localStorage.setItem("nexus_ai_model_path", path.trim());
    toast.success("AI模型目录已保存，重启后端服务后生效");
  }, [handleValidate]);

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
      label: "文件管理根目录",
      description: "文件管理模块的根目录，所有文件操作都在此目录下进行",
      icon: Folder,
      iconColor: "text-blue-500",
      path: fileManagerPath,
      isConfigured: rootDirData?.isConfigured || false,
      onSave: handleSaveFileManager,
      isSaving: setRootDirectory.isPending,
    },
    {
      id: "media",
      label: "AI相册/媒体目录",
      description: "AI相册和媒体中心的扫描目录，请在媒体中心页面配置",
      icon: Image,
      iconColor: "text-purple-500",
      path: mediaDirData?.directories?.[0]?.path || "",
      isConfigured: mediaDirData?.isConfigured || false,
      onSave: async () => {
        toast.info("请前往媒体中心页面配置媒体目录");
      },
      isSaving: false,
    },
    {
      id: "storage",
      label: "存储管理根目录",
      description: "存储分析模块的扫描根目录，默认为整个系统磁盘",
      icon: HardDrive,
      iconColor: "text-orange-500",
      path: storagePath,
      isConfigured: !!storagePath,
      onSave: handleSaveStorage,
      isSaving: false,
    },
    {
      id: "download",
      label: "下载中心目录",
      description: "下载任务的默认保存目录",
      icon: Download,
      iconColor: "text-green-500",
      path: downloadPath,
      isConfigured: !!downloadPath,
      onSave: handleSaveDownload,
      isSaving: false,
    },
    {
      id: "backup",
      label: "备份还原目录",
      description: "备份文件的默认存储目录",
      icon: Archive,
      iconColor: "text-amber-500",
      path: backupPath,
      isConfigured: !!backupPath,
      onSave: handleSaveBackup,
      isSaving: false,
    },
    {
      id: "aiModel",
      label: "AI模型目录",
      description: "ONNX AI模型文件存储目录，包含人脸检测、人脸识别、CLIP等模型",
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
          配置各模块的根目录路径。这些设置将影响对应模块的文件操作范围。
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
        title="选择目录"
        description="浏览并选择目录"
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
                  已配置
                </span>
              )}
            </h3>
            <p className="text-sm text-muted-foreground mt-1">
              {config.description}
            </p>
          </div>

          {isMediaConfig ? (
            // 媒体目录特殊处理：显示已配置的目录列表
            <div className="space-y-2">
              {config.path ? (
                <div className="flex items-center gap-2 p-2 rounded-md bg-muted">
                  <FolderOpen className="h-4 w-4 text-muted-foreground" />
                  <span className="text-sm truncate">{config.path}</span>
                </div>
              ) : (
                <p className="text-sm text-muted-foreground">尚未配置媒体目录</p>
              )}
              <Button
                variant="outline"
                size="sm"
                onClick={() => config.onSave("")}
              >
                前往媒体中心配置
              </Button>
            </div>
          ) : (
            // 其他目录配置
            <div className="space-y-3">
              <div className="flex gap-2">
                <div className="relative flex-1">
                  <Input
                    placeholder="点击浏览按钮选择目录..."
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
                  浏览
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
                    路径验证通过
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
                  验证路径
                </Button>
                <Button
                  size="sm"
                  onClick={() => config.onSave(config.path)}
                  disabled={config.isSaving || (validationStatus !== "valid" && validationStatus !== "idle")}
                >
                  {config.isSaving ? (
                    <Loader2 className="h-4 w-4 animate-spin mr-1" />
                  ) : null}
                  保存
                </Button>
              </div>
            </div>
          )}
        </div>
      </div>
    </Card>
  );
}
