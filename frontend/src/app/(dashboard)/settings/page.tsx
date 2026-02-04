"use client";

/**
 * 系统设置页面
 * 
 * 提供系统配置和个人偏好设置功能。
 * 
 * @see 需求 12.1 - 用户可以选择主题风格
 * @see 需求 12.2 - 用户可以选择颜色模式
 * @see 需求 12.3 - 用户可以选择界面语言
 * @see 需求 15.3 - 移动端标签页简化显示
 */

import { useState, useMemo, useCallback } from "react";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import {
  Settings,
  Shield,
  Bell,
  User,
  Server,
  FolderCog,
} from "lucide-react";
import { useAuthStore } from "@/stores/authStore";
import {
  SystemConfigPanel,
  SecuritySettingsPanel,
  NotificationSettingsPanel,
  UserPreferencesPanel,
  DirectoryConfigPanel,
} from "@/components/settings";

/**
 * 标签页配置
 */
const ADMIN_TABS = [
  { value: 'system', label: '系统配置', shortLabel: '系统', icon: Server },
  { value: 'directories', label: '目录配置', shortLabel: '目录', icon: FolderCog },
  { value: 'security', label: '安全设置', shortLabel: '安全', icon: Shield },
  { value: 'notification', label: '通知设置', shortLabel: '通知', icon: Bell },
] as const;

const USER_TABS = [
  { value: 'preferences', label: '个人偏好', shortLabel: '偏好', icon: User },
] as const;

type TabValue = typeof ADMIN_TABS[number]['value'] | typeof USER_TABS[number]['value'];

/**
 * 系统设置页面组件
 */
export default function SettingsPage() {
  const { user } = useAuthStore();
  const isAdmin = user?.role === "admin";
  
  // 根据用户角色确定默认标签页
  const defaultTab = useMemo(() => {
    return isAdmin ? "system" : "preferences";
  }, [isAdmin]);
  
  const [activeTab, setActiveTab] = useState<TabValue>(defaultTab);

  // 合并标签页配置
  const tabs = useMemo(() => {
    return isAdmin ? [...ADMIN_TABS, ...USER_TABS] : USER_TABS;
  }, [isAdmin]);

  // 计算标签页网格列数
  const gridCols = useMemo(() => {
    const count = tabs.length;
    if (count <= 2) return 'grid-cols-2';
    if (count <= 3) return 'grid-cols-3';
    return 'grid-cols-4';
  }, [tabs.length]);

  /**
   * 处理标签页切换
   */
  const handleTabChange = useCallback((value: string) => {
    setActiveTab(value as TabValue);
  }, []);

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3">
          <div className="p-2 rounded-lg bg-primary/10">
            <Settings className="h-6 w-6 text-primary" />
          </div>
          <div>
            <h1 className="text-2xl font-bold">系统设置</h1>
            <p className="text-sm text-muted-foreground">
              {isAdmin ? "管理系统配置和个人偏好" : "管理您的个人偏好设置"}
            </p>
          </div>
        </div>
      </div>

      {/* 设置选项卡 - 需求 15.3: 移动端标签页简化显示 */}
      <Tabs value={activeTab} onValueChange={handleTabChange} className="w-full">
        <TabsList className={`grid w-full ${gridCols} lg:w-auto lg:inline-flex mb-6`}>
          {tabs.map(({ value, label, shortLabel, icon: Icon }) => (
            <TabsTrigger 
              key={value} 
              value={value} 
              className="flex items-center gap-2"
            >
              <Icon className="h-4 w-4" />
              {/* 移动端显示短标签，桌面端显示完整标签 */}
              <span className="hidden sm:inline">{label}</span>
              <span className="sm:hidden">{shortLabel}</span>
            </TabsTrigger>
          ))}
        </TabsList>

        {/* 系统配置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="system" className="mt-0">
            <SystemConfigPanel />
          </TabsContent>
        )}

        {/* 目录配置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="directories" className="mt-0">
            <DirectoryConfigPanel />
          </TabsContent>
        )}

        {/* 安全设置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="security" className="mt-0">
            <SecuritySettingsPanel />
          </TabsContent>
        )}

        {/* 通知设置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="notification" className="mt-0">
            <NotificationSettingsPanel />
          </TabsContent>
        )}

        {/* 个人偏好设置面板 */}
        <TabsContent value="preferences" className="mt-0">
          <UserPreferencesPanel />
        </TabsContent>
      </Tabs>
    </div>
  );
}
