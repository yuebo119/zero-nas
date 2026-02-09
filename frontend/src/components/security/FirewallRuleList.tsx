'use client';

/**
 * 防火墙规则列表组件
 * 
 * 显示防火墙规则列表，支持添加、编辑、删除和启用/禁用操作。
 * 
 * @see 需求 6.1 - 显示防火墙规则列表
 * @see 需求 6.4 - 用户可以启用/禁用规则
 * @see 需求 6.5 - 用户可以删除规则
 * @see 需求 15.2 - 移动端表格响应式显示
 */

import { useState, useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { Plus, Trash2, Edit, Shield, MoreVertical } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Switch } from '@/components/ui/switch';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import type { FirewallRule } from '@/types/security';

interface FirewallRuleListProps {
  rules: FirewallRule[];
  isLoading: boolean;
  onToggle: (id: string, enabled: boolean) => void;
  onEdit: (rule: FirewallRule) => void;
  onDelete: (id: string) => void;
  onAdd: () => void;
}

/**
 * 移动端规则卡片组件
 * 在小屏幕上以卡片形式显示规则
 */
function MobileRuleCard({
  rule,
  onToggle,
  onEdit,
  onDelete,
}: {
  rule: FirewallRule;
  onToggle: (id: string, enabled: boolean) => void;
  onEdit: (rule: FirewallRule) => void;
  onDelete: (id: string) => void;
}) {
  const t = useTranslations('security.firewallRules');
  const tCommon = useTranslations('common.actions');

  return (
    <div className="p-4 border rounded-lg space-y-3">
      <div className="flex items-start justify-between">
        <div className="flex-1 min-w-0">
          <div className="flex items-center gap-2 flex-wrap">
            <span className="font-medium truncate">{rule.name}</span>
            <Badge variant={rule.type === 'Allow' ? 'default' : 'destructive'} className="text-xs">
              {rule.type === 'Allow' ? t('allow') : t('block')}
            </Badge>
          </div>
          {rule.description && (
            <p className="text-xs text-muted-foreground mt-1 line-clamp-2">{rule.description}</p>
          )}
        </div>
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="ghost" size="icon" className="h-8 w-8 shrink-0">
              <MoreVertical className="h-4 w-4" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem onClick={() => onEdit(rule)}>
              <Edit className="h-4 w-4 mr-2" />
              {tCommon('edit')}
            </DropdownMenuItem>
            <DropdownMenuItem 
              onClick={() => onDelete(rule.id)}
              className="text-destructive focus:text-destructive"
            >
              <Trash2 className="h-4 w-4 mr-2" />
              {tCommon('delete')}
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
      <div className="flex items-center justify-between text-sm">
        <code className="text-xs bg-muted px-2 py-1 rounded truncate max-w-[60%]">
          {rule.ipAddress}
        </code>
        <div className="flex items-center gap-2">
          <span className="text-xs text-muted-foreground">{t('hitCount', { count: rule.hitCount })}</span>
          <Switch
            checked={rule.isEnabled}
            onCheckedChange={(checked) => onToggle(rule.id, checked)}
          />
        </div>
      </div>
    </div>
  );
}

export function FirewallRuleList({
  rules,
  isLoading,
  onToggle,
  onEdit,
  onDelete,
  onAdd,
}: FirewallRuleListProps) {
  const t = useTranslations('security.firewallRules');
  const tCommon = useTranslations('common.actions');

  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
  });

  // 确认删除处理
  const handleConfirmDelete = useMemo(() => {
    return () => {
      onDelete(deleteDialog.id);
      setDeleteDialog({ open: false, id: '', name: '' });
    };
  }, [deleteDialog.id, onDelete]);

  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3].map((i) => (
          <div key={i} className="h-12 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  return (
    <>
      <div className="flex justify-between items-center mb-4">
        <h3 className="text-lg font-medium">{t('title')}</h3>
        <Button size="sm" onClick={onAdd}>
          <Plus className="h-4 w-4 mr-2" />
          <span className="hidden sm:inline">{t('addRule')}</span>
          <span className="sm:hidden">{t('addRuleShort')}</span>
        </Button>
      </div>

      {rules.length === 0 ? (
        <div className="text-center py-8 text-muted-foreground">
          <Shield className="h-12 w-12 mx-auto mb-4 opacity-50" />
          <p>{t('noRules')}</p>
        </div>
      ) : (
        <>
          {/* 移动端卡片视图 */}
          <div className="md:hidden space-y-3">
            {rules.map((rule) => (
              <MobileRuleCard
                key={rule.id}
                rule={rule}
                onToggle={onToggle}
                onEdit={onEdit}
                onDelete={(id) => setDeleteDialog({ open: true, id, name: rule.name })}
              />
            ))}
          </div>

          {/* 桌面端表格视图 */}
          <div className="hidden md:block">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>{t('name')}</TableHead>
                  <TableHead>{t('type')}</TableHead>
                  <TableHead>{t('ipAddress')}</TableHead>
                  <TableHead>{t('hits')}</TableHead>
                  <TableHead>{t('enabled')}</TableHead>
                  <TableHead className="text-right">{t('operations')}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {rules.map((rule) => (
                  <TableRow key={rule.id}>
                    <TableCell>
                      <div>
                        <div className="font-medium">{rule.name}</div>
                        {rule.description && (
                          <div className="text-xs text-muted-foreground">{rule.description}</div>
                        )}
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge variant={rule.type === 'Allow' ? 'default' : 'destructive'}>
                        {rule.type === 'Allow' ? t('allow') : t('block')}
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <code className="text-sm">{rule.ipAddress}</code>
                      {rule.ipRange && (
                        <span className="text-xs text-muted-foreground ml-2">({rule.ipRange})</span>
                      )}
                    </TableCell>
                    <TableCell>{rule.hitCount}</TableCell>
                    <TableCell>
                      <Switch
                        checked={rule.isEnabled}
                        onCheckedChange={(checked) => onToggle(rule.id, checked)}
                      />
                    </TableCell>
                    <TableCell className="text-right">
                      <div className="flex items-center justify-end gap-1">
                        <Button variant="ghost" size="icon" onClick={() => onEdit(rule)}>
                          <Edit className="h-4 w-4" />
                        </Button>
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => setDeleteDialog({ open: true, id: rule.id, name: rule.name })}
                          className="text-destructive hover:text-destructive"
                        >
                          <Trash2 className="h-4 w-4" />
                        </Button>
                      </div>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
        </>
      )}

      <AlertDialog
        open={deleteDialog.open}
        onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('deleteTitle')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('deleteConfirm', { name: deleteDialog.name })}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{tCommon('cancel')}</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleConfirmDelete}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {tCommon('delete')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
