import * as React from "react";

import { cn } from "@/lib/utils";

/**
 * Input 输入框组件属性类型
 */
export type InputProps = React.InputHTMLAttributes<HTMLInputElement>;

/**
 * Input 输入框组件
 * 
 * 基于 shadcn/ui 的输入框组件
 * 
 * @example
 * <Input type="text" placeholder="请输入..." />
 * <Input type="email" disabled />
 */
const Input = React.forwardRef<HTMLInputElement, InputProps>(
  ({ className, type, ...props }, ref) => {
    return (
      <input
        type={type}
        className={cn(
          "flex h-9 w-full rounded-md border border-input bg-transparent px-3 py-1 text-base shadow-sm transition-colors file:border-0 file:bg-transparent file:text-sm file:font-medium file:text-foreground placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50 md:text-sm",
          className
        )}
        ref={ref}
        {...props}
      />
    );
  }
);
Input.displayName = "Input";

export { Input };
