"use client";

import { useState, useEffect } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { useAuth } from "@/hooks/useAuth";
import { handleApiError, showSuccess, getTranslatedErrorMessage } from "@/lib/errorHandler";
import { ROUTES } from "@/lib/constants";
import { useAuthStore } from "@/stores/authStore";
import { useTranslations } from "next-intl";
import { Link, useRouter } from "@/i18n/navigation";

/**
 * 密码强度等级
 */
type PasswordStrength = "weak" | "medium" | "strong";

/**
 * 密码强度检查结果
 */
interface PasswordCheck {
  strength: PasswordStrength;
  score: number;
  checks: {
    length: boolean;
    lowercase: boolean;
    uppercase: boolean;
    number: boolean;
    special: boolean;
  };
}

/**
 * 检查密码强度
 * @param password - 密码
 * @returns 密码强度检查结果
 */
function checkPasswordStrength(password: string): PasswordCheck {
  const checks = {
    length: password.length >= 8,
    lowercase: /[a-z]/.test(password),
    uppercase: /[A-Z]/.test(password),
    number: /\d/.test(password),
    special: /[!@#$%^&*(),.?":{}|<>]/.test(password),
  };
  
  const score = Object.values(checks).filter(Boolean).length;
  
  let strength: PasswordStrength = "weak";
  if (score >= 4) {
    strength = "strong";
  } else if (score >= 3) {
    strength = "medium";
  }
  
  return { strength, score, checks };
}

/**
 * 注册页面
 * 
 * 提供用户注册功能，包括：
 * - 用户名、邮箱、密码输入
 * - 密码强度检测
 * - 密码确认
 * - 表单验证
 * - 注册成功后自动登录
 * 
 * 国际化：使用 useTranslations 从 auth 命名空间获取翻译文本
 */
export default function RegisterPage() {
  const router = useRouter();
  const { register } = useAuth();
  const { isAuthenticated, isLoading: authLoading } = useAuthStore();
  const t = useTranslations('auth.register');
  
  const [isLoading, setIsLoading] = useState(false);
  const [formData, setFormData] = useState({
    username: "",
    email: "",
    password: "",
    confirmPassword: "",
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [apiError, setApiError] = useState<string | null>(null);
  const [passwordStrength, setPasswordStrength] = useState<PasswordCheck | null>(null);

  // 如果已登录，直接跳转到仪表盘
  useEffect(() => {
    if (isAuthenticated && !authLoading) {
      router.replace(ROUTES.DASHBOARD);
    }
  }, [isAuthenticated, authLoading, router]);

  // 监听密码变化，更新密码强度
  useEffect(() => {
    if (formData.password) {
      setPasswordStrength(checkPasswordStrength(formData.password));
    } else {
      setPasswordStrength(null);
    }
  }, [formData.password]);

  /**
   * 验证表单
   * @returns 是否验证通过
   */
  const validateForm = (): boolean => {
    const newErrors: Record<string, string> = {};
    
    // 验证用户名
    if (!formData.username.trim()) {
      newErrors.username = t('validation.usernameRequired');
    } else if (formData.username.length < 3) {
      newErrors.username = t('validation.usernameMinLength');
    } else if (formData.username.length > 20) {
      newErrors.username = t('validation.usernameMaxLength');
    } else if (!/^[a-zA-Z0-9_]+$/.test(formData.username)) {
      newErrors.username = t('validation.usernameFormat');
    }
    
    // 验证邮箱
    if (!formData.email.trim()) {
      newErrors.email = t('validation.emailRequired');
    } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(formData.email)) {
      newErrors.email = t('validation.emailInvalid');
    }
    
    // 验证密码
    if (!formData.password) {
      newErrors.password = t('validation.passwordRequired');
    } else if (formData.password.length < 8) {
      newErrors.password = t('validation.passwordMinLength');
    } else if (!/(?=.*[a-z])(?=.*[A-Z])(?=.*\d)/.test(formData.password)) {
      newErrors.password = t('validation.passwordFormat');
    }
    
    // 验证确认密码
    if (!formData.confirmPassword) {
      newErrors.confirmPassword = t('validation.confirmPasswordRequired');
    } else if (formData.password !== formData.confirmPassword) {
      newErrors.confirmPassword = t('validation.passwordMismatch');
    }
    
    setErrors(newErrors);
    return Object.keys(newErrors).length === 0;
  };

  /**
   * 处理表单提交
   */
  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setApiError(null);
    
    // 验证表单
    if (!validateForm()) {
      return;
    }
    
    setIsLoading(true);
    
    try {
      // 调用注册 API
      await register({
        username: formData.username.trim(),
        email: formData.email.trim().toLowerCase(),
        password: formData.password,
      });
      
      // 注册成功
      showSuccess(t('success'));
      
      // 跳转到仪表盘
      router.replace(ROUTES.DASHBOARD);
    } catch (err: unknown) {
      // 处理错误
      const error = err as { code?: string; message?: string };
      
      if (error.code) {
        // 使用翻译后的错误码映射获取友好消息
        const message = getTranslatedErrorMessage(error.code) || error.message || t('failed');
        setApiError(message);
        
        // 根据错误码设置对应字段的错误
        if (error.code === "AUTH_USERNAME_EXISTS") {
          setErrors((prev) => ({ ...prev, username: t('validation.usernameExists') }));
        } else if (error.code === "AUTH_EMAIL_EXISTS") {
          setErrors((prev) => ({ ...prev, email: t('validation.emailExists') }));
        } else if (error.code === "AUTH_WEAK_PASSWORD") {
          setErrors((prev) => ({ ...prev, password: t('validation.passwordWeak') }));
        }
      } else {
        handleApiError(err);
        setApiError(t('failedRetry'));
      }
    } finally {
      setIsLoading(false);
    }
  };

  /**
   * 处理输入变化
   */
  const handleChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const { name, value } = e.target;
    setFormData((prev) => ({
      ...prev,
      [name]: value,
    }));
    
    // 清除对应字段的错误
    if (errors[name]) {
      setErrors((prev) => {
        const newErrors = { ...prev };
        delete newErrors[name];
        return newErrors;
      });
    }
    
    // 清除 API 错误
    if (apiError) {
      setApiError(null);
    }
  };

  /**
   * 获取密码强度颜色
   */
  const getStrengthColor = (strength: PasswordStrength): string => {
    switch (strength) {
      case "strong":
        return "bg-green-500";
      case "medium":
        return "bg-yellow-500";
      default:
        return "bg-red-500";
    }
  };

  /**
   * 获取密码强度文本（国际化）
   */
  const getStrengthText = (strength: PasswordStrength): string => {
    switch (strength) {
      case "strong":
        return t('passwordStrength.strong');
      case "medium":
        return t('passwordStrength.medium');
      default:
        return t('passwordStrength.weak');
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
            {/* API 错误提示 */}
            {apiError && (
              <div className="p-3 rounded-md bg-destructive/10 border border-destructive/20">
                <p className="text-sm text-destructive flex items-center gap-2">
                  <svg className="w-4 h-4 flex-shrink-0" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 8v4m0 4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
                  </svg>
                  {apiError}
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
                className={errors.username ? "border-destructive" : ""}
              />
              {errors.username && (
                <p className="text-sm text-destructive">{errors.username}</p>
              )}
              <p className="text-xs text-muted-foreground">
                {t('usernameHint')}
              </p>
            </div>
            
            {/* 邮箱 */}
            <div className="space-y-2">
              <Label htmlFor="email">{t('email')}</Label>
              <Input
                id="email"
                name="email"
                type="email"
                placeholder={t('emailPlaceholder')}
                value={formData.email}
                onChange={handleChange}
                required
                disabled={isLoading}
                autoComplete="email"
                className={errors.email ? "border-destructive" : ""}
              />
              {errors.email && (
                <p className="text-sm text-destructive">{errors.email}</p>
              )}
            </div>
            
            {/* 密码 */}
            <div className="space-y-2">
              <Label htmlFor="password">{t('password')}</Label>
              <Input
                id="password"
                name="password"
                type="password"
                placeholder={t('passwordPlaceholder')}
                value={formData.password}
                onChange={handleChange}
                required
                disabled={isLoading}
                autoComplete="new-password"
                className={errors.password ? "border-destructive" : ""}
              />
              {errors.password && (
                <p className="text-sm text-destructive">{errors.password}</p>
              )}
              
              {/* 密码强度指示器 */}
              {passwordStrength && (
                <div className="space-y-2">
                  <div className="flex items-center gap-2">
                    <div className="flex-1 h-1.5 bg-muted rounded-full overflow-hidden">
                      <div 
                        className={`h-full transition-all duration-300 ${getStrengthColor(passwordStrength.strength)}`}
                        style={{ width: `${(passwordStrength.score / 5) * 100}%` }}
                      />
                    </div>
                    <span className={`text-xs font-medium ${
                      passwordStrength.strength === "strong" ? "text-green-500" :
                      passwordStrength.strength === "medium" ? "text-yellow-500" : "text-red-500"
                    }`}>
                      {getStrengthText(passwordStrength.strength)}
                    </span>
                  </div>
                  
                  {/* 密码要求检查列表 */}
                  <div className="grid grid-cols-2 gap-1 text-xs">
                    <div className={`flex items-center gap-1 ${passwordStrength.checks.length ? "text-green-500" : "text-muted-foreground"}`}>
                      {passwordStrength.checks.length ? "✓" : "○"} {t('passwordStrength.minLength')}
                    </div>
                    <div className={`flex items-center gap-1 ${passwordStrength.checks.lowercase ? "text-green-500" : "text-muted-foreground"}`}>
                      {passwordStrength.checks.lowercase ? "✓" : "○"} {t('passwordStrength.lowercase')}
                    </div>
                    <div className={`flex items-center gap-1 ${passwordStrength.checks.uppercase ? "text-green-500" : "text-muted-foreground"}`}>
                      {passwordStrength.checks.uppercase ? "✓" : "○"} {t('passwordStrength.uppercase')}
                    </div>
                    <div className={`flex items-center gap-1 ${passwordStrength.checks.number ? "text-green-500" : "text-muted-foreground"}`}>
                      {passwordStrength.checks.number ? "✓" : "○"} {t('passwordStrength.number')}
                    </div>
                  </div>
                </div>
              )}
            </div>
            
            {/* 确认密码 */}
            <div className="space-y-2">
              <Label htmlFor="confirmPassword">{t('confirmPassword')}</Label>
              <Input
                id="confirmPassword"
                name="confirmPassword"
                type="password"
                placeholder={t('confirmPasswordPlaceholder')}
                value={formData.confirmPassword}
                onChange={handleChange}
                required
                disabled={isLoading}
                autoComplete="new-password"
                className={errors.confirmPassword ? "border-destructive" : ""}
              />
              {errors.confirmPassword && (
                <p className="text-sm text-destructive">{errors.confirmPassword}</p>
              )}
            </div>
          </CardContent>
          
          <CardFooter className="flex flex-col space-y-4">
            {/* 注册按钮 */}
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
            
            {/* 登录链接 */}
            <p className="text-sm text-center text-muted-foreground">
              {t('hasAccount')}{" "}
              <Link href="/login" className="text-primary hover:underline font-medium">
                {t('loginNow')}
              </Link>
            </p>
          </CardFooter>
        </form>
      </Card>
    </div>
  );
}
