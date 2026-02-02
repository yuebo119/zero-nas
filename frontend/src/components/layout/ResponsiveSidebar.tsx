'use client';

// 响应式侧边栏组件

import { useState, useEffect } from 'react';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import {
  Menu,
  X,
  Home,
  FolderOpen,
  Image,
  Download,
  Settings,
  Shield,
  Database,
  Users,
  FileText,
  Container,
  HardDrive,
  Brain,
  Trash2,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Sheet, SheetContent, SheetTrigger } from '@/components/ui/sheet';
import { ScrollArea } from '@/components/ui/scroll-area';
import { cn } from '@/lib/utils';
import { useIsMobile } from '@/hooks/useMediaQuery';

interface NavItem {
  title: string;
  href: string;
  icon: React.ComponentType<{ className?: string }>;
  badge?: string;
}

const navItems: NavItem[] = [
  { title: '仪表盘', href: '/', icon: Home },
  { title: '文件管理', href: '/files', icon: FolderOpen },
  { title: '媒体中心', href: '/media', icon: Image },
  { title: 'AI 相册', href: '/ai-album', icon: Brain },
  { title: '下载中心', href: '/download', icon: Download },
  { title: '存储分析', href: '/storage', icon: HardDrive },
  { title: '回收站', href: '/recycle-bin', icon: Trash2 },
];

const adminItems: NavItem[] = [
  { title: '用户管理', href: '/users', icon: Users },
  { title: 'Docker', href: '/docker', icon: Container },
  { title: '备份恢复', href: '/backup', icon: Database },
  { title: '审计日志', href: '/audit', icon: FileText },
  { title: '安全中心', href: '/security', icon: Shield },
  { title: '系统设置', href: '/settings', icon: Settings },
];

interface SidebarContentProps {
  onItemClick?: () => void;
}

function SidebarContent({ onItemClick }: SidebarContentProps) {
  const pathname = usePathname();

  return (
    <ScrollArea className="h-full py-4">
      <div className="px-3 space-y-6">
        {/* Logo */}
        <div className="px-3 py-2">
          <h2 className="text-lg font-bold">Nexus NAS</h2>
        </div>

        {/* 主导航 */}
        <div className="space-y-1">
          <p className="px-3 text-xs font-medium text-muted-foreground uppercase tracking-wider">
            主菜单
          </p>
          {navItems.map((item) => (
            <Link
              key={item.href}
              href={item.href}
              onClick={onItemClick}
              className={cn(
                'flex items-center gap-3 px-3 py-2 rounded-lg text-sm transition-colors',
                pathname === item.href
                  ? 'bg-primary text-primary-foreground'
                  : 'hover:bg-muted'
              )}
            >
              <item.icon className="h-4 w-4" />
              {item.title}
              {item.badge && (
                <span className="ml-auto text-xs bg-primary/20 px-2 py-0.5 rounded">
                  {item.badge}
                </span>
              )}
            </Link>
          ))}
        </div>

        {/* 管理导航 */}
        <div className="space-y-1">
          <p className="px-3 text-xs font-medium text-muted-foreground uppercase tracking-wider">
            系统管理
          </p>
          {adminItems.map((item) => (
            <Link
              key={item.href}
              href={item.href}
              onClick={onItemClick}
              className={cn(
                'flex items-center gap-3 px-3 py-2 rounded-lg text-sm transition-colors',
                pathname === item.href
                  ? 'bg-primary text-primary-foreground'
                  : 'hover:bg-muted'
              )}
            >
              <item.icon className="h-4 w-4" />
              {item.title}
            </Link>
          ))}
        </div>
      </div>
    </ScrollArea>
  );
}

interface ResponsiveSidebarProps {
  children: React.ReactNode;
}

export function ResponsiveSidebar({ children }: ResponsiveSidebarProps) {
  const isMobile = useIsMobile();
  const [open, setOpen] = useState(false);
  const [collapsed, setCollapsed] = useState(false);

  // 移动端关闭侧边栏
  useEffect(() => {
    if (!isMobile) {
      setOpen(false);
    }
  }, [isMobile]);

  if (isMobile) {
    return (
      <div className="min-h-screen">
        {/* 移动端顶部栏 */}
        <header className="sticky top-0 z-40 flex h-14 items-center gap-4 border-b bg-background px-4">
          <Sheet open={open} onOpenChange={setOpen}>
            <SheetTrigger asChild>
              <Button variant="ghost" size="icon">
                <Menu className="h-5 w-5" />
              </Button>
            </SheetTrigger>
            <SheetContent side="left" className="w-64 p-0">
              <SidebarContent onItemClick={() => setOpen(false)} />
            </SheetContent>
          </Sheet>
          <h1 className="font-semibold">Nexus NAS</h1>
        </header>
        <main className="p-4">{children}</main>
      </div>
    );
  }

  return (
    <div className="flex min-h-screen">
      {/* 桌面端侧边栏 */}
      <aside
        className={cn(
          'sticky top-0 h-screen border-r bg-background transition-all duration-300',
          collapsed ? 'w-16' : 'w-64'
        )}
      >
        {collapsed ? (
          <div className="flex flex-col items-center py-4 gap-2">
            <Button
              variant="ghost"
              size="icon"
              onClick={() => setCollapsed(false)}
              className="mb-4"
            >
              <Menu className="h-5 w-5" />
            </Button>
            {[...navItems, ...adminItems].map((item) => (
              <Link
                key={item.href}
                href={item.href}
                className="p-2 rounded-lg hover:bg-muted"
                title={item.title}
              >
                <item.icon className="h-5 w-5" />
              </Link>
            ))}
          </div>
        ) : (
          <>
            <div className="absolute right-2 top-4">
              <Button
                variant="ghost"
                size="icon"
                onClick={() => setCollapsed(true)}
              >
                <X className="h-4 w-4" />
              </Button>
            </div>
            <SidebarContent />
          </>
        )}
      </aside>
      <main className="flex-1 p-6">{children}</main>
    </div>
  );
}
