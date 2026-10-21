'use client';

/**
 * 安全评分卡片组件
 * 
 * 显示安全评分和对应的安全等级，以及各项安全设置状态。
 * 
 * @see 需求 5.1 - 显示安全评分和对应的安全等级
 * @see 需求 5.2 - 安全评分根据各项安全设置动态计算
 * @see 需求 5.3 - 安全等级使用不同颜色标识
 * @see 需求 5.4 - 显示各项安全设置的状态
 */

import { useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { Shield, ShieldCheck, ShieldAlert, ShieldX, Check, X } from 'lucide-react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import { getSecurityLevel, formatSecurityScore, getScoreProgressColorClass } from '@/lib/security-utils';
import type { SecurityStatus } from '@/types/security';

/**
 * 组件属性接口
 */
interface SecurityScoreCardProps {
  /** 安全状态数据 */
  status: SecurityStatus | undefined;
  /** 是否正在加载 */
  isLoading: boolean;
}

/**
 * 根据分数获取对应的图标组件
 * 
 * @param score - 安全评分
 * @returns 图标组件
 */
function getScoreIcon(score: number) {
  if (score >= 80) return ShieldCheck;
  if (score >= 60) return Shield;
  if (score >= 40) return ShieldAlert;
  return ShieldX;
}

/**
 * 安全评分卡片组件
 */
export function SecurityScoreCard({ status, isLoading }: SecurityScoreCardProps) {
  const t = useTranslations('security.scoreCard');
  const tSecurity = useTranslations('security');

  // 使用工具函数计算安全等级信息
  const score = status?.securityScore ?? 0;
  
  const levelInfo = useMemo(() => {
    return getSecurityLevel(score);
  }, [score]);

  const formattedScore = useMemo(() => {
    return formatSecurityScore(score);
  }, [score]);

  const progressColorClass = useMemo(() => {
    return getScoreProgressColorClass(score);
  }, [score]);

  const ScoreIcon = getScoreIcon(score);

  /**
   * 安全设置项配置
   */
  const securityItems: Array<{
    key: string;
    labelKey: string;
    isCount?: boolean;
  }> = [
    { key: 'twoFactorEnabled', labelKey: 'twoFactor' },
    { key: 'firewallEnabled', labelKey: 'firewall' },
    { key: 'activeSessions', labelKey: 'activeSessions', isCount: true },
    { key: 'blockedIPs', labelKey: 'blockedIPs', isCount: true },
  ];

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-lg">{t('title')}</CardTitle>
      </CardHeader>
      <CardContent>
        {isLoading ? (
          <div className="space-y-4">
            <div className="h-24 bg-muted animate-pulse rounded-lg" />
            <div className="h-2 bg-muted animate-pulse rounded" />
            <div className="grid grid-cols-2 gap-4">
              {[1, 2, 3, 4].map((i) => (
                <div key={i} className="h-6 bg-muted animate-pulse rounded" />
              ))}
            </div>
          </div>
        ) : (
          <div className="space-y-4">
            {/* 评分图标和数值 */}
            <div className="flex items-center justify-center">
              <div className="relative">
                <ScoreIcon className={`h-24 w-24 ${levelInfo.color}`} />
                <div className="absolute inset-0 flex items-center justify-center">
                  <span className={`text-2xl font-bold ${levelInfo.color}`}>
                    {formattedScore}
                  </span>
                </div>
              </div>
            </div>

            {/* 安全等级标签 - 需求 5.3 */}
            <div className="text-center">
              <span className={`text-lg font-medium ${levelInfo.color}`}>
                {resolveLevelLabel(levelInfo.level, levelInfo.label, tSecurity)}
              </span>
            </div>

            {/* 进度条 */}
            <div className="relative">
              <Progress value={score} className="h-2" />
              <div 
                className={`absolute top-0 left-0 h-2 rounded-full transition-all ${progressColorClass}`}
                style={{ width: `${score}%` }}
              />
            </div>

            {/* 安全设置状态 - 需求 5.4 */}
            <div className="grid grid-cols-2 gap-4 text-sm">
              {securityItems.map(({ key, labelKey, isCount }) => {
                const value = status?.[key as keyof SecurityStatus];
                const isEnabled = typeof value === 'boolean' ? value : false;
                const count = typeof value === 'number' ? value : 0;

                return (
                  <div key={key} className="flex justify-between items-center">
                    <span className="text-muted-foreground">{t(labelKey)}</span>
                    {isCount ? (
                      <span className="font-medium">{count}</span>
                    ) : (
                      <span className={`flex items-center gap-1 ${
                        isEnabled ? 'text-green-500' : 'text-red-500'
                      }`}>
                        {isEnabled ? (
                          <>
                            <Check className="h-3 w-3" />
                            {t('enabled')}
                          </>
                        ) : (
                          <>
                            <X className="h-3 w-3" />
                            {t('notEnabled')}
                          </>
                        )}
                      </span>
                    )}
                  </div>
                );
              })}
            </div>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

/**
 * 安全等级标签本地化（按 level 字段：safe/good/fair/danger）。
 */
function resolveLevelLabel(
  level: string,
  fallback: string,
  t: ReturnType<typeof useTranslations>
): string {
  const key = `scoreLevels.${level}`;
  const resolved = t(key as Parameters<typeof t>[0]);
  return resolved === key ? fallback : resolved;
}
