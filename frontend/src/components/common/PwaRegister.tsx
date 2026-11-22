'use client';

import { useEffect } from 'react';

/**
 * PWA 注册组件
 * 生产环境注册 Service Worker（离线缓存 + 安装到桌面/主屏能力）
 */
export function PwaRegister() {
  useEffect(() => {
    if (process.env.NODE_ENV !== 'production') return;
    if (!('serviceWorker' in navigator)) return;

    const register = () => {
      navigator.serviceWorker.register('/sw.js', { scope: '/' }).catch(() => {
        // Service Worker 注册失败不影响正常使用（静默降级）
      });
    };

    if (document.readyState === 'complete') {
      register();
    } else {
      window.addEventListener('load', register);
      return () => window.removeEventListener('load', register);
    }
  }, []);

  return null;
}
