'use client';

/**
 * 分享链接管理页面
 * 用于查看、管理用户创建的所有分享链接
 * 功能：统计信息、搜索筛选、编辑分享设置
 */

import { useState, useCallback, useMemo, useEffect } from 'react';
import { useRouter } from '@/i18n/navigation';
import { useShareList, useDeleteShare, useUpdateShare, copyShareLink } from '@/hooks/useShare';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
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
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { Pagination } from '@/components/common';
import { Badge } from '@/components/ui/badge';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import {
  Copy,
  Trash2,
  ExternalLink,
  RefreshCw,
  Link2,
  Lock,
  Download,
  AlertCircle,
  FileIcon,
  FolderIcon,
  Package,
  Plus,
  Search,
  Filter,
  Edit,
  CheckCircle,
  XCircle,
  BarChart3,
  Eye,
  Calendar,
  Shield,
  Unlock,
} from 'lucide-react';
import type { ShareLinkDto, UpdateShareRequest } from '@/types/file';


/**
 * 格式化日期时间
 */
function formatDateTime(dateString: string): string {
  return new Date(dateString).toLocaleString('zh-CN', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

/**
 * 格式化日期（仅日期）
 */
function formatDate(dateString: string): string {
  return new Date(dateString).toLocaleDateString('zh-CN');
}

/**
 * 格式化文件大小
 */
function formatFileSize(bytes?: number): string {
  if (!bytes || bytes === 0) return '-';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
}

/**
 * 检查分享是否已过期
 */
function isExpired(expiresAt?: string): boolean {
  if (!expiresAt) return false;
  return new Date(expiresAt) < new Date();
}

/**
 * 获取分享状态
 */
function getShareStatus(share: ShareLinkDto): {
  label: string;
  variant: 'default' | 'secondary' | 'destructive' | 'outline';
  type: 'active' | 'expired' | 'exhausted';
} {
  if (isExpired(share.expiresAt)) {
    return { label: '已过期', variant: 'destructive', type: 'expired' };
  }
  if (share.maxDownloads && share.accessCount >= share.maxDownloads) {
    return { label: '已用尽', variant: 'secondary', type: 'exhausted' };
  }
  return { label: '有效', variant: 'default', type: 'active' };
}

/**
 * 获取文件类型图标
 */
function FileTypeIcon({ fileType }: { fileType?: string }) {
  if (fileType === 'batch') return <Package className="h-4 w-4 text-blue-500" />;
  if (fileType === 'folder') return <FolderIcon className="h-4 w-4 text-yellow-500" />;
  return <FileIcon className="h-4 w-4 text-gray-500" />;
}

/**
 * 统计卡片组件
 */
function StatsCard({ 
  icon, 
  label, 
  value, 
  color,
}: { 
  icon: React.ReactNode; 
  label: string; 
  value: number | string;
  color: string;
}) {
  return (
    <Card>
      <CardContent className="p-4">
        <div className="flex items-center gap-4">
          <div className={`w-12 h-12 rounded-xl ${color} flex items-center justify-center`}>
            {icon}
          </div>
          <div>
            <p className="text-2xl font-bold">{value}</p>
            <p className="text-sm text-muted-foreground">{label}</p>
          </div>
        </div>
      </CardContent>
    </Card>
  );
}

/**
 * 筛选状态类型
 */
type FilterStatus = 'all' | 'active' | 'expired' | 'exhausted' | 'password';


export default function SharesPage() {
  const router = useRouter();
  const [page, setPage] = useState(1);
  const [deleteShareId, setDeleteShareId] = useState<string | null>(null);
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const [searchQuery, setSearchQuery] = useState('');
  const [filterStatus, setFilterStatus] = useState<FilterStatus>('all');
  const [editingShare, setEditingShare] = useState<ShareLinkDto | null>(null);
  
  // 编辑表单状态
  const [editForm, setEditForm] = useState({
    expiresAt: '',
    maxDownloads: '',
    hasPassword: false,
    newPassword: '',
    removePassword: false,
  });

  // 获取分享列表
  const { data, isLoading, refetch } = useShareList(page, 100);
  const deleteShare = useDeleteShare();
  const updateShare = useUpdateShare();

  // 搜索词/筛选条件变化时回到第一页（筛选是客户端过滤，只作用于当前页数据）
  useEffect(() => {
    setPage(1);
  }, [searchQuery, filterStatus]);

  // 计算统计信息
  const stats = useMemo(() => {
    const shares = data?.items || [];
    const total = shares.length;
    const active = shares.filter(s => getShareStatus(s).type === 'active').length;
    const expired = shares.filter(s => getShareStatus(s).type === 'expired').length;
    const exhausted = shares.filter(s => getShareStatus(s).type === 'exhausted').length;
    const withPassword = shares.filter(s => s.hasPassword).length;
    const totalAccess = shares.reduce((sum, s) => sum + s.accessCount, 0);
    
    return { total, active, expired, exhausted, withPassword, totalAccess };
  }, [data?.items]);

  // 筛选和搜索
  const filteredShares = useMemo(() => {
    let shares = data?.items || [];
    
    // 搜索筛选
    if (searchQuery) {
      const query = searchQuery.toLowerCase();
      shares = shares.filter(s => 
        s.fileName?.toLowerCase().includes(query) ||
        s.token.toLowerCase().includes(query)
      );
    }
    
    // 状态筛选
    if (filterStatus !== 'all') {
      shares = shares.filter(s => {
        const status = getShareStatus(s);
        if (filterStatus === 'password') return s.hasPassword;
        return status.type === filterStatus;
      });
    }
    
    return shares;
  }, [data?.items, searchQuery, filterStatus]);

  // 复制分享链接
  const handleCopy = useCallback(async (share: ShareLinkDto) => {
    const success = await copyShareLink(share.token);
    if (success) {
      setCopiedId(share.id);
      setTimeout(() => setCopiedId(null), 2000);
    }
  }, []);

  // 打开分享链接
  const handleOpenShare = useCallback((share: ShareLinkDto) => {
    const baseUrl = typeof window !== 'undefined' ? window.location.origin : '';
    window.open(`${baseUrl}/s/${share.token}`, '_blank');
  }, []);

  // 删除分享链接
  const handleDelete = useCallback(async () => {
    if (!deleteShareId) return;
    try {
      await deleteShare.mutateAsync(deleteShareId);
      setDeleteShareId(null);
    } catch (error) {
      console.error('删除分享链接失败:', error);
    }
  }, [deleteShareId, deleteShare]);

  // 打开编辑对话框
  const handleOpenEdit = useCallback((share: ShareLinkDto) => {
    setEditingShare(share);
    setEditForm({
      expiresAt: share.expiresAt ? new Date(share.expiresAt).toISOString().slice(0, 16) : '',
      maxDownloads: share.maxDownloads?.toString() || '',
      hasPassword: share.hasPassword,
      newPassword: '',
      removePassword: false,
    });
  }, []);

  // 保存编辑
  const handleSaveEdit = useCallback(async () => {
    if (!editingShare) return;
    
    const updateData: UpdateShareRequest = {};
    
    if (editForm.expiresAt) {
      updateData.expiresAt = new Date(editForm.expiresAt).toISOString();
    }
    
    if (editForm.maxDownloads) {
      updateData.maxDownloads = parseInt(editForm.maxDownloads);
    }
    
    if (editForm.removePassword) {
      updateData.removePassword = true;
    } else if (editForm.newPassword) {
      updateData.password = editForm.newPassword;
    }
    
    try {
      await updateShare.mutateAsync({ shareId: editingShare.id, data: updateData });
      setEditingShare(null);
    } catch (error) {
      console.error('更新分享链接失败:', error);
    }
  }, [editingShare, editForm, updateShare]);

  // 跳转到文件管理创建新分享
  const handleCreateShare = useCallback(() => {
    router.push('/files');
  }, [router]);


  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold">分享管理</h1>
          <p className="text-muted-foreground">管理您创建的所有文件分享链接</p>
        </div>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" onClick={() => refetch()} disabled={isLoading}>
            <RefreshCw className={`h-4 w-4 mr-2 ${isLoading ? 'animate-spin' : ''}`} />
            刷新
          </Button>
          <Button size="sm" onClick={handleCreateShare}>
            <Plus className="h-4 w-4 mr-2" />
            创建分享
          </Button>
        </div>
      </div>

      {/* 统计卡片 */}
      <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-4">
        <StatsCard
          icon={<Link2 className="h-6 w-6 text-blue-600" />}
          label="总分享数"
          value={stats.total}
          color="bg-blue-100 dark:bg-blue-900/30"
        />
        <StatsCard
          icon={<CheckCircle className="h-6 w-6 text-green-600" />}
          label="有效分享"
          value={stats.active}
          color="bg-green-100 dark:bg-green-900/30"
        />
        <StatsCard
          icon={<XCircle className="h-6 w-6 text-red-600" />}
          label="已过期"
          value={stats.expired}
          color="bg-red-100 dark:bg-red-900/30"
        />
        <StatsCard
          icon={<Download className="h-6 w-6 text-orange-600" />}
          label="已用尽"
          value={stats.exhausted}
          color="bg-orange-100 dark:bg-orange-900/30"
        />
        <StatsCard
          icon={<Eye className="h-6 w-6 text-purple-600" />}
          label="总访问量"
          value={stats.totalAccess}
          color="bg-purple-100 dark:bg-purple-900/30"
        />
        <StatsCard
          icon={<Lock className="h-6 w-6 text-amber-600" />}
          label="密码保护"
          value={stats.withPassword}
          color="bg-amber-100 dark:bg-amber-900/30"
        />
      </div>

      {/* 搜索和筛选 */}
      <Card>
        <CardContent className="p-4">
          <div className="flex flex-col md:flex-row gap-4">
            <div className="relative flex-1">
              <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
              <Input
                placeholder="搜索文件名或分享链接..."
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                className="pl-9"
              />
            </div>
            <div className="flex items-center gap-2">
              <Filter className="h-4 w-4 text-muted-foreground" />
              <Select value={filterStatus} onValueChange={(v) => setFilterStatus(v as FilterStatus)}>
                <SelectTrigger className="w-[140px]">
                  <SelectValue placeholder="筛选状态" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">全部状态</SelectItem>
                  <SelectItem value="active">有效</SelectItem>
                  <SelectItem value="expired">已过期</SelectItem>
                  <SelectItem value="exhausted">已用尽</SelectItem>
                  <SelectItem value="password">密码保护</SelectItem>
                </SelectContent>
              </Select>
            </div>
          </div>
        </CardContent>
      </Card>


      {/* 分享列表卡片 */}
      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="flex items-center gap-2 text-lg">
            <BarChart3 className="h-5 w-5" />
            分享链接列表
            <Badge variant="secondary" className="ml-2">{filteredShares.length} 个</Badge>
          </CardTitle>
        </CardHeader>
        <CardContent>
          {isLoading ? (
            <div className="flex items-center justify-center py-12">
              <div className="flex flex-col items-center gap-3">
                <div className="h-8 w-8 animate-spin rounded-full border-2 border-primary border-t-transparent" />
                <p className="text-sm text-muted-foreground">加载中...</p>
              </div>
            </div>
          ) : filteredShares.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-12 text-center">
              <Link2 className="h-12 w-12 text-muted-foreground/50 mb-4" />
              <h3 className="text-lg font-medium">
                {searchQuery || filterStatus !== 'all' ? '没有找到匹配的分享' : '暂无分享链接'}
              </h3>
              <p className="text-sm text-muted-foreground mt-1 mb-4">
                {searchQuery || filterStatus !== 'all' ? '尝试调整搜索条件或筛选器' : '您还没有创建任何分享链接'}
              </p>
              {!searchQuery && filterStatus === 'all' && (
                <Button onClick={handleCreateShare}>
                  <Plus className="h-4 w-4 mr-2" />
                  去文件管理创建分享
                </Button>
              )}
            </div>
          ) : (
            <TooltipProvider>
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>文件名</TableHead>
                    <TableHead>大小</TableHead>
                    <TableHead>状态</TableHead>
                    <TableHead>属性</TableHead>
                    <TableHead>访问/限制</TableHead>
                    <TableHead>过期时间</TableHead>
                    <TableHead>创建时间</TableHead>
                    <TableHead className="text-right">操作</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {filteredShares.map((share) => {
                    const status = getShareStatus(share);
                    const expired = isExpired(share.expiresAt);
                    return (
                      <TableRow key={share.id} className={expired ? 'opacity-60' : ''}>
                        <TableCell>
                          <div className="flex items-center gap-2">
                            <FileTypeIcon fileType={share.fileType} />
                            <span className="font-medium truncate max-w-[180px]">{share.fileName || '未知文件'}</span>
                            {share.isBatch && <Badge variant="outline" className="text-xs">批量</Badge>}
                          </div>
                        </TableCell>
                        <TableCell className="text-muted-foreground">{formatFileSize(share.fileSize)}</TableCell>
                        <TableCell><Badge variant={status.variant}>{status.label}</Badge></TableCell>
                        <TableCell>
                          <div className="flex items-center gap-2">
                            {share.hasPassword ? (
                              <Tooltip>
                                <TooltipTrigger><Lock className="h-4 w-4 text-amber-500" /></TooltipTrigger>
                                <TooltipContent>需要密码访问</TooltipContent>
                              </Tooltip>
                            ) : (
                              <Tooltip>
                                <TooltipTrigger><Unlock className="h-4 w-4 text-muted-foreground/50" /></TooltipTrigger>
                                <TooltipContent>无密码保护</TooltipContent>
                              </Tooltip>
                            )}
                          </div>
                        </TableCell>
                        <TableCell>
                          <span className="tabular-nums font-medium">
                            {share.accessCount}
                            {share.maxDownloads && <span className="text-muted-foreground font-normal">/{share.maxDownloads}</span>}
                          </span>
                          {!share.maxDownloads && <span className="text-muted-foreground text-xs ml-1">无限制</span>}
                        </TableCell>
                        <TableCell className="text-muted-foreground">
                          {share.expiresAt ? (
                            <span className={expired ? 'text-destructive' : ''}>{formatDate(share.expiresAt)}</span>
                          ) : (
                            <span className="text-xs">永不过期</span>
                          )}
                        </TableCell>
                        <TableCell className="text-muted-foreground text-sm">{formatDateTime(share.createdAt)}</TableCell>
                        <TableCell className="text-right">
                          <div className="flex items-center justify-end gap-1">
                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button variant="ghost" size="icon" onClick={() => handleCopy(share)}>
                                  <Copy className="h-4 w-4" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>{copiedId === share.id ? '已复制' : '复制链接'}</TooltipContent>
                            </Tooltip>
                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button variant="ghost" size="icon" onClick={() => handleOpenShare(share)}>
                                  <ExternalLink className="h-4 w-4" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>打开链接</TooltipContent>
                            </Tooltip>
                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button variant="ghost" size="icon" onClick={() => handleOpenEdit(share)}>
                                  <Edit className="h-4 w-4" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>编辑设置</TooltipContent>
                            </Tooltip>
                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button variant="ghost" size="icon" onClick={() => setDeleteShareId(share.id)} className="text-destructive hover:text-destructive">
                                  <Trash2 className="h-4 w-4" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>删除分享</TooltipContent>
                            </Tooltip>
                          </div>
                        </TableCell>
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </TooltipProvider>
          )}

          {/* 分页 */}
          {data && data.pagination.totalPages > 1 && (
            <Pagination
              page={data.pagination.page}
              totalPages={data.pagination.totalPages}
              total={data.pagination.total}
              onPageChange={setPage}
            />
          )}
        </CardContent>
      </Card>


      {/* 编辑分享对话框 */}
      <Dialog open={!!editingShare} onOpenChange={() => setEditingShare(null)}>
        <DialogContent className="sm:max-w-[425px]">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <Edit className="h-5 w-5" />
              编辑分享设置
            </DialogTitle>
            <DialogDescription>修改分享链接的过期时间、下载限制和密码设置</DialogDescription>
          </DialogHeader>
          {editingShare && (
            <div className="space-y-6 py-4">
              <div className="flex items-center gap-3 p-3 rounded-lg bg-muted/50">
                <FileTypeIcon fileType={editingShare.fileType} />
                <div className="flex-1 min-w-0">
                  <p className="font-medium truncate">{editingShare.fileName}</p>
                  <p className="text-sm text-muted-foreground">{formatFileSize(editingShare.fileSize)}</p>
                </div>
              </div>
              <div className="space-y-2">
                <Label className="flex items-center gap-2">
                  <Calendar className="h-4 w-4" />
                  过期时间
                </Label>
                <Input
                  type="datetime-local"
                  value={editForm.expiresAt}
                  onChange={(e) => setEditForm(f => ({ ...f, expiresAt: e.target.value }))}
                />
                <p className="text-xs text-muted-foreground">留空表示永不过期</p>
              </div>
              <div className="space-y-2">
                <Label className="flex items-center gap-2">
                  <Download className="h-4 w-4" />
                  最大下载次数
                </Label>
                <Input
                  type="number"
                  min="1"
                  placeholder="不限制"
                  value={editForm.maxDownloads}
                  onChange={(e) => setEditForm(f => ({ ...f, maxDownloads: e.target.value }))}
                />
                <p className="text-xs text-muted-foreground">当前已下载 {editingShare.accessCount} 次</p>
              </div>
              <div className="space-y-4">
                <Label className="flex items-center gap-2">
                  <Shield className="h-4 w-4" />
                  密码保护
                </Label>
                {editingShare.hasPassword ? (
                  <div className="space-y-3">
                    <div className="flex items-center justify-between">
                      <span className="text-sm">当前已设置密码</span>
                      <div className="flex items-center gap-2">
                        <Switch
                          checked={editForm.removePassword}
                          onCheckedChange={(checked) => setEditForm(f => ({ ...f, removePassword: checked, newPassword: checked ? '' : f.newPassword }))}
                        />
                        <span className="text-sm text-muted-foreground">移除密码</span>
                      </div>
                    </div>
                    {!editForm.removePassword && (
                      <Input
                        type="password"
                        placeholder="输入新密码（留空保持不变）"
                        value={editForm.newPassword}
                        onChange={(e) => setEditForm(f => ({ ...f, newPassword: e.target.value }))}
                      />
                    )}
                  </div>
                ) : (
                  <Input
                    type="password"
                    placeholder="设置访问密码（可选）"
                    value={editForm.newPassword}
                    onChange={(e) => setEditForm(f => ({ ...f, newPassword: e.target.value }))}
                  />
                )}
              </div>
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setEditingShare(null)}>取消</Button>
            <Button onClick={handleSaveEdit} disabled={updateShare.isPending}>
              {updateShare.isPending ? '保存中...' : '保存更改'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* 删除确认对话框 */}
      <AlertDialog open={!!deleteShareId} onOpenChange={() => setDeleteShareId(null)}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle className="flex items-center gap-2">
              <AlertCircle className="h-5 w-5 text-destructive" />
              确认删除分享链接
            </AlertDialogTitle>
            <AlertDialogDescription>
              删除后，此分享链接将立即失效，已获得链接的用户将无法再访问。此操作无法撤销。
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleDelete}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {deleteShare.isPending ? '删除中...' : '确认删除'}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </div>
  );
}
