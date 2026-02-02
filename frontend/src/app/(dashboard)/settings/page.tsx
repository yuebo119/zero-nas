"use client";

import { useState } from "react";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import {
  Settings,
  Shield,
  Bell,
  User,
  Server,
} from "lucide-react";
import { useAuthStore } from "@/stores/authStore";
import {
  SystemConfigPanel,
  SecuritySettingsPanel,
  NotificationSettingsPanel,
  UserPreferencesPanel,
} from "@/components/settings";

/**
 * 系统设置页面
 * 提供系统配置和个人偏好设置功能
 * 
 * 验收标准:
 * - 14.1: 管理员能够配置站点名称和基本信息
 * - 14.2: 管理员能够开启或关闭用户注册功能
 * - 14.3: 管理员能够设置默认存储配额和最大文件大小限制
 * - 14.4: 管理员能够配置允许上传的文件类型
 * - 14.5: 管理员能够开启维护模式
 * - 14.6: 用户能够配置个人偏好：主题、语言、通知设置
 */
export default function SettingsPage() {
  const { user } = useAuthStore();
  const isAdmin = user?.role === "admin";
  const [activeTab, setActiveTab] = useState(isAdmin ? "system" : "preferences");

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3">
          <Settings className="h-8 w-8 text-primary" />
          <div>
            <h1 className="text-2xl font-bold">系统设置</h1>
            <p className="text-muted-foreground">
              {isAdmin ? "管理系统配置和个人偏好" : "管理您的个人偏好设置"}
            </p>
          </div>
        </div>
      </div>

      {/* 设置选项卡 */}
      <Tabs value={activeTab} onValueChange={setActiveTab} className="w-full">
        <TabsList className="grid w-full grid-cols-2 lg:grid-cols-4 mb-6">
          {isAdmin && (
            <>
              <TabsTrigger value="system" className="flex items-center gap-2">
                <Server className="h-4 w-4" />
                <span className="hidden sm:inline">系统配置</span>
                <span className="sm:hidden">系统</span>
              </TabsTrigger>
              <TabsTrigger value="security" className="flex items-center gap-2">
                <Shield className="h-4 w-4" />
                <span className="hidden sm:inline">安全设置</span>
                <span className="sm:hidden">安全</span>
              </TabsTrigger>
              <TabsTrigger value="notification" className="flex items-center gap-2">
                <Bell className="h-4 w-4" />
                <span className="hidden sm:inline">通知设置</span>
                <span className="sm:hidden">通知</span>
              </TabsTrigger>
            </>
          )}
          <TabsTrigger value="preferences" className="flex items-center gap-2">
            <User className="h-4 w-4" />
            <span className="hidden sm:inline">个人偏好</span>
            <span className="sm:hidden">偏好</span>
          </TabsTrigger>
        </TabsList>

        {/* 系统配置面板（管理员） */}
        {isAdmin && (
          <TabsContent value="system" className="mt-0">
            <SystemConfigPanel />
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
