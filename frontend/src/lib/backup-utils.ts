/**
 * 备份恢复工具函数
 * 
 * 提供备份恢复功能相关的工具函数，包括统计计算、数据格式化等。
 * 
 * Feature: backup-restore-enhancement
 */

import type { BackupStats } from '@/types/backup';

/**
 * 计算备份成功率
 * 
 * 根据成功备份数和总备份数计算成功率百分比。
 * 当总备份数为 0 时返回 0，避免除零错误。
 * 
 * @param successfulBackups - 成功的备份数量（非负整数）
 * @param totalBackups - 总备份数量（非负整数）
 * @returns 成功率百分比（0-100 之间的数值）
 * 
 * @example
 * calculateSuccessRate(8, 10) // => 80
 * calculateSuccessRate(0, 10) // => 0
 * calculateSuccessRate(10, 10) // => 100
 * calculateSuccessRate(0, 0) // => 0
 * calculateSuccessRate(5, 0) // => 0（边界情况：总数为0时返回0）
 * 
 * **验证: 需求 1.3**
 */
export function calculateSuccessRate(
  successfulBackups: number,
  totalBackups: number
): number {
  // 当总备份数为 0 时，返回 0 避免除零错误
  if (totalBackups === 0) {
    return 0;
  }

  // 确保输入为非负数
  const safeSuccessful = Math.max(0, successfulBackups);
  const safeTotal = Math.max(0, totalBackups);

  // 如果安全处理后总数为 0，返回 0
  if (safeTotal === 0) {
    return 0;
  }

  // 计算成功率：(成功数 / 总数) * 100
  const rate = (safeSuccessful / safeTotal) * 100;

  // 确保结果在 0-100 范围内
  return Math.min(100, Math.max(0, rate));
}

/**
 * 从 BackupStats 对象计算成功率
 * 
 * 便捷函数，直接从 BackupStats 对象中提取数据并计算成功率。
 * 
 * @param stats - BackupStats 对象
 * @returns 成功率百分比（0-100 之间的数值）
 * 
 * @example
 * const stats: BackupStats = { successfulBackups: 8, totalBackups: 10, ... };
 * calculateSuccessRateFromStats(stats) // => 80
 * 
 * **验证: 需求 1.3**
 */
export function calculateSuccessRateFromStats(stats: BackupStats): number {
  return calculateSuccessRate(stats.successfulBackups, stats.totalBackups);
}

/**
 * 格式化成功率为显示字符串
 * 
 * 将成功率数值格式化为带百分号的字符串，支持指定小数位数。
 * 
 * @param rate - 成功率数值（0-100）
 * @param decimals - 小数位数，默认 1
 * @returns 格式化后的字符串（如 "80.0%"）
 * 
 * @example
 * formatSuccessRate(80) // => "80.0%"
 * formatSuccessRate(80.567, 2) // => "80.57%"
 * formatSuccessRate(100) // => "100.0%"
 */
export function formatSuccessRate(rate: number, decimals: number = 1): string {
  const safeDecimals = Math.max(0, Math.floor(decimals));
  return `${rate.toFixed(safeDecimals)}%`;
}
