'use client';

/**
 * 权限拒绝页面
 * 当用户访问无权限的页面时显示
 * 
 * Requirements: 8.4
 */

import { useRouter } from '@/i18n/navigation';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useAuthStore } from '@/stores/authStore';
import { ShieldX, Home, ArrowLeft, LogOut } from 'lucide-react';

export default function AccessDeniedPage() {
  const router = useRouter();
  const { user, logout } = useAuthStore();

  const handleGoHome = () => {
    router.push('/dashboard');
  };

  const handleGoBack = () => {
    router.back();
  };

  const handleLogout = async () => {
    await logout();
    router.push('/login');
  };

  return (
    <div className="flex items-center justify-center min-h-[calc(100vh-200px)]">
      <Card className="w-full max-w-md">
        <CardHeader className="text-center">
          <div className="mx-auto mb-4 flex h-16 w-16 items-center justify-center rounded-full bg-destructive/10">
            <ShieldX className="h-8 w-8 text-destructive" />
          </div>
          <CardTitle className="text-2xl">访问被拒绝</CardTitle>
          <CardDescription>
            您没有权限访问此页面
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          {user && (
            <div className="text-center text-sm text-muted-foreground">
              <p>当前登录用户: <span className="font-medium">{user.username}</span></p>
              <p>用户角色: <span className="font-medium capitalize">{user.role}</span></p>
            </div>
          )}

          <div className="text-center text-sm text-muted-foreground">
            <p>如果您认为这是一个错误，请联系系统管理员。</p>
          </div>

          <div className="flex flex-col gap-2">
            <Button onClick={handleGoHome} className="w-full">
              <Home className="mr-2 h-4 w-4" />
              返回首页
            </Button>
            <Button variant="outline" onClick={handleGoBack} className="w-full">
              <ArrowLeft className="mr-2 h-4 w-4" />
              返回上一页
            </Button>
            <Button variant="ghost" onClick={handleLogout} className="w-full">
              <LogOut className="mr-2 h-4 w-4" />
              切换账号
            </Button>
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
