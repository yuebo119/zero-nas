"use client";

/**
 * 系统设置页面
 */

import { useState, useMemo, useCallback } from "react";
import { useTranslations } from "next-intl";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import {
  Settings,
  Shield,
  Bell,
  User,
  Server,
  FolderCog,
  Clock,
  Database,
  Globe,
  UserCog,
  ArrowUpCircle,
} from "lucide-react";
import { useAuthStore } from "@/stores/authStore";
import {
  SystemConfigPanel,
  SecuritySettingsPanel,
  NotificationSettingsPanel,
  UserPreferencesPanel,
  DirectoryConfigPanel,
  TimeZoneSettingsPanel,
  DatabaseConfigPanel,
  RemoteAccessPanel,
  ProfilePanel,
  UpdatePanel,
} from "@/components/settings";

type TabValue = 'system' | 'update' | 'directories' | 'database' | 'timezone' | 'security' | 'notification' | 'remote' | 'preferences' | 'profile';

/**
 * 系统设置页面组件
 */
export default function SettingsPage() {
  const t = useTranslations('settings');
  const { user } = useAuthStore();
  const isAdmin = user?.role === "admin";
  
  // 根据用户角色确定默认标签页
  const defaultTab = useMemo(() => {
    return isAdmin ? "system" : "preferences";
  }, [isAdmin]);
  
  const [activeTab, setActiveTab] = useState<TabValue>(defaultTab);

  // 标签页配置（使用翻译）
  const adminTabs = useMemo(() => [
    { value: 'system' as const, label: t('tabs.system.label'), shortLabel: t('tabs.system.shortLabel'), icon: Server },
    { value: 'update' as const, label: t('tabs.update.label'), shortLabel: t('tabs.update.shortLabel'), icon: ArrowUpCircle },
    { value: 'directories' as const, label: t('tabs.directories.label'), shortLabel: t('tabs.directories.shortLabel'), icon: FolderCog },
    { value: 'database' as const, label: t('tabs.database.label'), shortLabel: t('tabs.database.shortLabel'), icon: Database },
    { value: 'timezone' as const, label: t('tabs.timezone.label'), shortLabel: t('tabs.timezone.shortLabel'), icon: Clock },
    { value: 'security' as const, label: t('tabs.security.label'), shortLabel: t('tabs.security.shortLabel'), icon: Shield },
    { value: 'notification' as const, label: t('tabs.notification.label'), shortLabel: t('tabs.notification.shortLabel'), icon: Bell },
    { value: 'remote' as const, label: t('tabs.remote.label'), shortLabel: t('tabs.remote.shortLabel'), icon: Globe },
  ], [t]);

  const userTabs = useMemo(() => [
    { value: 'preferences' as const, label: t('tabs.preferences.label'), shortLabel: t('tabs.preferences.shortLabel'), icon: User },
    { value: 'profile' as const, label: t('tabs.profile.label'), shortLabel: t('tabs.profile.shortLabel'), icon: UserCog },
  ], [t]);

  // 合并标签页配置
  const tabs = useMemo(() => {
    return isAdmin ? [...adminTabs, ...userTabs] : userTabs;
  }, [isAdmin, adminTabs, userTabs]);

  // 计算标签页网格列数
  const gridCols = useMemo(() => {
    const count = tabs.length;
    if (count <= 2) return 'grid-cols-2';
    if (count <= 3) return 'grid-cols-3';
    if (count <= 4) return 'grid-cols-4';
    if (count <= 5) return 'grid-cols-5';
    return 'grid-cols-6';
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
            <h1 className="text-2xl font-bold">{t('title')}</h1>
            <p className="text-sm text-muted-foreground">
              {isAdmin ? t('adminDescription') : t('userDescription')}
            </p>
          </div>
        </div>
      </div>

      {/* 设置选项卡 */}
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

        {/* 系统更新面板（管理员） */}
        {isAdmin && (
          <TabsContent value="update" className="mt-0">
            <UpdatePanel />
          </TabsContent>
        )}

        {/* 目录配置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="directories" className="mt-0">
            <DirectoryConfigPanel />
          </TabsContent>
        )}

        {/* 数据库配置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="database" className="mt-0">
            <DatabaseConfigPanel />
          </TabsContent>
        )}

        {/* 时区设置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="timezone" className="mt-0">
            <TimeZoneSettingsPanel />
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

        {/* 外网访问面板（管理员） */}
        {isAdmin && (
          <TabsContent value="remote" className="mt-0">
            <RemoteAccessPanel />
          </TabsContent>
        )}

        {/* 个人偏好设置面板 */}
        <TabsContent value="preferences" className="mt-0">
          <UserPreferencesPanel />
        </TabsContent>

        {/* 个人资料与密码面板 */}
        <TabsContent value="profile" className="mt-0">
          <ProfilePanel />
        </TabsContent>
      </Tabs>
    </div>
  );
}
