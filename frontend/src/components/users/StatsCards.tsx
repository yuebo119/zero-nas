'use client';

import { useTranslations } from 'next-intl';
import { motion } from 'framer-motion';
import { Users, UserCheck, Shield, UserX } from 'lucide-react';
import { Card, CardContent } from '@/components/ui/card';
import { cn } from '@/lib/utils';
import type { UserStats } from '@/types/user';

/**
 * 统计卡片组件 Props
 */
interface StatsCardsProps {
  /** 统计数据 */
  stats: UserStats | null;
  /** 是否加载中 */
  isLoading?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 卡片动画变体
 */
const cardVariants = {
  hidden: { opacity: 0, y: 20 },
  visible: (i: number) => ({
    opacity: 1,
    y: 0,
    transition: { delay: i * 0.1, duration: 0.3 },
  }),
};

/**
 * 统计卡片组件
 */
export function StatsCards({ stats, isLoading, className }: StatsCardsProps) {
  const t = useTranslations('users');

  const STAT_ITEMS = [
    {
      key: 'totalUsers' as const,
      label: t('stats.totalUsers'),
      icon: Users,
      color: 'text-blue-500',
      bgColor: 'bg-blue-500/10',
    },
    {
      key: 'activeUsers' as const,
      label: t('stats.activeUsers'),
      icon: UserCheck,
      color: 'text-green-500',
      bgColor: 'bg-green-500/10',
    },
    {
      key: 'adminCount' as const,
      label: t('stats.adminCount'),
      icon: Shield,
      color: 'text-purple-500',
      bgColor: 'bg-purple-500/10',
    },
    {
      key: 'disabledCount' as const,
      label: t('stats.disabledCount'),
      icon: UserX,
      color: 'text-muted-foreground',
      bgColor: 'bg-muted',
    },
  ];

  return (
    <div className={cn('grid grid-cols-2 md:grid-cols-4 gap-4', className)}>
      {STAT_ITEMS.map((item, index) => (
        <motion.div
          key={item.key}
          custom={index}
          variants={cardVariants}
          initial="hidden"
          animate="visible"
        >
          <Card>
            <CardContent className="p-4">
              <div className="flex items-center gap-3">
                <div className={cn('p-2 rounded-lg', item.bgColor)}>
                  <item.icon className={cn('h-5 w-5', item.color)} />
                </div>
                <div>
                  <p className="text-2xl font-bold">
                    {isLoading ? '-' : stats?.[item.key] ?? 0}
                  </p>
                  <p className="text-xs text-muted-foreground">{item.label}</p>
                </div>
              </div>
            </CardContent>
          </Card>
        </motion.div>
      ))}
    </div>
  );
}
