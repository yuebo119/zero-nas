'use client';

// 长按手势 Hook

import { useCallback, useRef } from 'react';

interface LongPressHandlers {
  onMouseDown: (e: React.MouseEvent) => void;
  onMouseUp: (e: React.MouseEvent) => void;
  onMouseLeave: (e: React.MouseEvent) => void;
  onTouchStart: (e: React.TouchEvent) => void;
  onTouchEnd: (e: React.TouchEvent) => void;
}

interface UseLongPressOptions {
  onLongPress: () => void;
  onClick?: () => void;
  delay?: number; // 长按触发时间（毫秒）
}

export function useLongPress(options: UseLongPressOptions): LongPressHandlers {
  const { onLongPress, onClick, delay = 500 } = options;
  
  const timerRef = useRef<NodeJS.Timeout | null>(null);
  const isLongPressRef = useRef(false);

  const start = useCallback(() => {
    isLongPressRef.current = false;
    timerRef.current = setTimeout(() => {
      isLongPressRef.current = true;
      onLongPress();
    }, delay);
  }, [onLongPress, delay]);

  const stop = useCallback((shouldTriggerClick = true) => {
    if (timerRef.current) {
      clearTimeout(timerRef.current);
      timerRef.current = null;
    }
    
    if (shouldTriggerClick && !isLongPressRef.current && onClick) {
      onClick();
    }
  }, [onClick]);

  const onMouseDown = useCallback((_e: React.MouseEvent) => {
    start();
  }, [start]);

  const onMouseUp = useCallback((_e: React.MouseEvent) => {
    stop();
  }, [stop]);

  const onMouseLeave = useCallback((_e: React.MouseEvent) => {
    stop(false);
  }, [stop]);

  const onTouchStart = useCallback((_e: React.TouchEvent) => {
    start();
  }, [start]);

  const onTouchEnd = useCallback((_e: React.TouchEvent) => {
    stop();
  }, [stop]);

  return {
    onMouseDown,
    onMouseUp,
    onMouseLeave,
    onTouchStart,
    onTouchEnd,
  };
}
