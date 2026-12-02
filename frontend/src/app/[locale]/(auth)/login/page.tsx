"use client";

import { useSearchParams } from "next/navigation";
import { useState, useEffect, useCallback, Suspense } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { useAuth } from "@/hooks/useAuth";
import { handleApiError, showSuccess, getTranslatedErrorMessage } from "@/lib/errorHandler";
import { useAuthStore } from "@/stores/authStore";
import { useTranslations } from "next-intl";
import { Link, useRouter } from "@/i18n/navigation";
import Image from "next/image";
import { api } from "@/lib/api";

/**
 * 登录页面内容组件
 * 
 * 提供用户登录功能，包括：
 * - 用户名/密码登录
 * - 记住我选项
 * - 错误提示
 * - 登录成功后跳转
 * 
 * 国际化：使用 useTranslations 从 auth 命名空间获取翻译文本
 */
function LoginContent() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const { login } = useAuth();
  const { isAuthenticated, isLoading: authLoading } = useAuthStore();
  const t = useTranslations('auth.login');
  
  const [isLoading, setIsLoading] = useState(false);
  const [formData, setFormData] = useState({
    username: "",
    password: "",
    rememberMe: false,
  });
  const [error, setError] = useState<string | null>(null);
  // 账号启用 2FA 时后端返回 AUTH_2FA_REQUIRED，此开关切换到第二步输入
  const [needsTwoFactor, setNeedsTwoFactor] = useState(false);
  const [twoFactorCode, setTwoFactorCode] = useState("");
  const [needsCaptcha, setNeedsCaptcha] = useState(false);
  const [captcha, setCaptcha] = useState<{ challengeId: string; svgDataUrl: string } | null>(null);
  const [captchaAnswer, setCaptchaAnswer] = useState("");
  const [captchaLoading, setCaptchaLoading] = useState(false);

  const loadCaptcha = useCallback(async () => {
    if (!formData.username.trim()) return;
    setCaptchaLoading(true);
    try {
      const response = await api.get<{ data: { challengeId: string; svgDataUrl: string } }>(
        '/auth/captcha',
        { params: { username: formData.username.trim() } },
      );
      setCaptcha(response.data.data);
      setCaptchaAnswer('');
    } catch {
      setError(t('failedRetry'));
    } finally {
      setCaptchaLoading(false);
    }
  }, [formData.username, t]);

  // 获取重定向地址。
  // 只接受站内绝对路径：外部 URL、协议相对 //evil、含反斜杠的变体一律回退到 dashboard。
  // 直接 router.replace(searchParams.get("redirect")) 会形成登录后的开放重定向。
  const rawRedirect = searchParams.get("redirect");
  const redirectTo =
    rawRedirect &&
    rawRedirect.startsWith("/") &&
    !rawRedirect.startsWith("//") &&
    !rawRedirect.includes("\\")
      ? rawRedirect
      : "/dashboard";

  // 如果已登录，直接跳转
  useEffect(() => {
    if (isAuthenticated && !authLoading) {
      router.replace(redirectTo);
    }
  }, [isAuthenticated, authLoading, router, redirectTo]);

  // 处理表单提交
  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setIsLoading(true);
    
    try {
      // 验证表单
      if (!formData.username.trim()) {
        setError(t('validation.usernameRequired'));
        setIsLoading(false);
        return;
      }
      
      if (!formData.password) {
        setError(t('validation.passwordRequired'));
        setIsLoading(false);
        return;
      }
      
      // 调用登录 API
      await login({
        username: formData.username.trim(),
        password: formData.password,
        rememberMe: formData.rememberMe,
        ...(needsTwoFactor && twoFactorCode.trim()
          ? { twoFactorCode: twoFactorCode.trim() }
          : {}),
        ...(needsCaptcha && captcha
          ? { captchaId: captcha.challengeId, captchaAnswer: captchaAnswer.trim() }
          : {}),
      });
      
      // 登录成功
      showSuccess(t('success'));
      
      // 跳转到目标页面
      router.replace(redirectTo);
    } catch (err: unknown) {
      // 处理错误
      const apiError = err as { code?: string; message?: string };

      // 需要两步验证：切到第二步输入，不退化成普通错误
      if (apiError.code === "AUTH_2FA_REQUIRED") {
        setNeedsTwoFactor(true);
        setError(null);
        return;
      }

      if (apiError.code === "AUTH_CAPTCHA_REQUIRED") {
        setNeedsCaptcha(true);
        setError(null);
        if (!captcha) await loadCaptcha();
        return;
      }

      if (apiError.code === "AUTH_CAPTCHA_INVALID") {
        setError(getTranslatedErrorMessage(apiError.code) || apiError.message || t('failed'));
        await loadCaptcha();
        return;
      }

      if (apiError.code) {
        // 使用翻译后的错误码映射获取友好消息
        setError(getTranslatedErrorMessage(apiError.code) || apiError.message || t('failed'));
      } else {
        handleApiError(err);
        setError(t('failedRetry'));
      }
    } finally {
      setIsLoading(false);
    }
  };

  // 处理输入变化
  const handleChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const { name, value, type, checked } = e.target;
    setFormData((prev) => ({
      ...prev,
      [name]: type === "checkbox" ? checked : value,
    }));
    // 清除错误提示
    if (error) {
      setError(null);
    }
  };

  // 如果正在检查认证状态，显示加载
  if (authLoading) {
    return (
      <div className="min-h-screen flex items-center justify-center p-4 bg-background">
        <div className="flex flex-col items-center gap-4">
          <div className="w-8 h-8 border-2 border-primary border-t-transparent rounded-full animate-spin" />
          <p className="text-sm text-muted-foreground">{t('checkingStatus')}</p>
        </div>
      </div>
    );
  }

  return (
    <div className="min-h-screen flex items-center justify-center p-4 bg-background">
      <Card className="w-full max-w-md">
        <CardHeader className="space-y-1 text-center">
          {/* Logo */}
          <div className="flex justify-center mb-4">
            <div className="w-12 h-12 rounded-xl bg-gradient-to-br from-primary to-primary/60 flex items-center justify-center">
              <svg
                className="w-7 h-7 text-primary-foreground"
                fill="none"
                stroke="currentColor"
                viewBox="0 0 24 24"
              >
                <path
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  strokeWidth={2}
                  d="M5 8h14M5 8a2 2 0 110-4h14a2 2 0 110 4M5 8v10a2 2 0 002 2h10a2 2 0 002-2V8m-9 4h4"
                />
              </svg>
            </div>
          </div>
          <CardTitle className="text-2xl font-bold">{t('title')}</CardTitle>
          <CardDescription>
            {t('description')}
          </CardDescription>
        </CardHeader>
        
        <form onSubmit={handleSubmit}>
          <CardContent className="space-y-4">
            {/* 错误提示 */}
            {error && (
              <div className="p-3 rounded-md bg-destructive/10 border border-destructive/20">
                <p className="text-sm text-destructive flex items-center gap-2">
                  <svg className="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 8v4m0 4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
                  </svg>
                  {error}
                </p>
              </div>
            )}
            
            {/* 用户名 */}
            <div className="space-y-2">
              <Label htmlFor="username">{t('username')}</Label>
              <Input
                id="username"
                name="username"
                type="text"
                placeholder={t('usernamePlaceholder')}
                value={formData.username}
                onChange={handleChange}
                required
                disabled={isLoading}
                autoComplete="username"
                autoFocus
              />
            </div>
            
            {/* 密码 */}
            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <Label htmlFor="password">{t('password')}</Label>
                <Link
                  href="/forgot-password"
                  className="text-sm text-primary hover:underline"
                  tabIndex={-1}
                >
                  {t('forgotPassword')}
                </Link>
              </div>
              <Input
                id="password"
                name="password"
                type="password"
                placeholder={t('passwordPlaceholder')}
                value={formData.password}
                onChange={handleChange}
                required
                disabled={isLoading}
                autoComplete="current-password"
              />
            </div>
            
            {/* 两步验证码：仅在服务端返回 AUTH_2FA_REQUIRED 后出现 */}
            {needsTwoFactor && (
              <div className="space-y-2">
                <Label htmlFor="twoFactorCode">{t('twoFactorCode')}</Label>
                <Input
                  id="twoFactorCode"
                  name="twoFactorCode"
                  type="text"
                  inputMode="numeric"
                  autoComplete="one-time-code"
                  placeholder={t('twoFactorPlaceholder')}
                  value={twoFactorCode}
                  onChange={(e) => setTwoFactorCode(e.target.value)}
                  required
                  disabled={isLoading}
                  autoFocus
                />
                <p className="text-xs text-muted-foreground">{t('twoFactorRequired')}</p>
              </div>
            )}

            {needsCaptcha && (
              <div className="space-y-2">
                <Label htmlFor="captchaAnswer">{t('captcha')}</Label>
                <div className="flex items-center gap-2">
                  {captcha && (
                    <Image
                      src={captcha.svgDataUrl}
                      alt={t('captcha')}
                      width={180}
                      height={56}
                      unoptimized
                      className="rounded border border-input"
                    />
                  )}
                  <Button type="button" variant="outline" size="sm" onClick={loadCaptcha} disabled={captchaLoading || isLoading}>
                    {t('captchaRefresh')}
                  </Button>
                </div>
                <Input
                  id="captchaAnswer"
                  name="captchaAnswer"
                  type="text"
                  inputMode="numeric"
                  autoComplete="off"
                  placeholder={t('captchaPlaceholder')}
                  value={captchaAnswer}
                  onChange={(event) => setCaptchaAnswer(event.target.value)}
                  required
                  disabled={isLoading || captchaLoading}
                />
                <p className="text-xs text-muted-foreground">{t('captchaRequired')}</p>
              </div>
            )}

            {/* 记住我 */}
            <div className="flex items-center space-x-2">
              <input
                id="rememberMe"
                name="rememberMe"
                type="checkbox"
                checked={formData.rememberMe}
                onChange={handleChange}
                disabled={isLoading}
                className="h-4 w-4 rounded border-input accent-primary"
              />
              <Label htmlFor="rememberMe" className="text-sm font-normal cursor-pointer">
                {t('rememberMe')}
              </Label>
            </div>
          </CardContent>
          
          <CardFooter className="flex flex-col space-y-4">
            {/* 登录按钮 */}
            <Button
              type="submit"
              className="w-full"
              disabled={isLoading}
            >
              {isLoading ? (
                <span className="flex items-center gap-2">
                  <svg className="w-4 h-4 animate-spin" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15" />
                  </svg>
                  {t('submitting')}
                </span>
              ) : (
                t('submit')
              )}
            </Button>
            
            {/* 注册链接 */}
            <p className="text-sm text-center text-muted-foreground">
              {t('noAccount')}{" "}
              <Link href="/register" className="text-primary hover:underline font-medium">
                {t('registerNow')}
              </Link>
            </p>
          </CardFooter>
        </form>
      </Card>
    </div>
  );
}

/**
 * 登录页面
 * 使用 Suspense 包装以支持 useSearchParams
 */
export default function LoginPage() {
  return (
    <Suspense fallback={
      <div className="min-h-screen flex items-center justify-center p-4 bg-background">
        <div className="w-8 h-8 border-2 border-primary border-t-transparent rounded-full animate-spin" />
      </div>
    }>
      <LoginContent />
    </Suspense>
  );
}
