"use client";

import { Toaster } from "sonner";

/**
 * 认证路由组布局
 * 
 * 用于登录、注册等认证相关页面的布局
 * 这些页面不需要侧边栏和顶部导航
 * 
 * 特性：
 * - 渐变背景
 * - Toast 通知支持
 * - 响应式设计
 */
export default function AuthLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <div className="min-h-screen bg-gradient-to-br from-background via-background to-muted/20">
      {/* Toast 通知容器 */}
      <Toaster 
        position="top-center" 
        richColors 
        closeButton
        toastOptions={{
          duration: 4000,
        }}
      />
      
      {/* 背景装饰 */}
      <div className="fixed inset-0 -z-10 overflow-hidden">
        {/* 渐变圆形装饰 */}
        <div className="absolute -top-40 -right-40 w-80 h-80 bg-primary/5 rounded-full blur-3xl" />
        <div className="absolute -bottom-40 -left-40 w-80 h-80 bg-primary/5 rounded-full blur-3xl" />
      </div>
      
      {children}
    </div>
  );
}
