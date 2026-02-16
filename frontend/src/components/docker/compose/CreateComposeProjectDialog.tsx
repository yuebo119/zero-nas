'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Loader2, Plus } from 'lucide-react';
import { useCreateComposeProject } from '@/hooks/useCompose';

interface CreateComposeProjectDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSuccess?: () => void;
}

export function CreateComposeProjectDialog({
  open,
  onOpenChange,
  onSuccess,
}: CreateComposeProjectDialogProps) {
  const t = useTranslations('docker');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [composeContent, setComposeContent] = useState('');
  const createProject = useCreateComposeProject();

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!name.trim()) return;

    try {
      await createProject.mutateAsync({
        name: name.trim(),
        description: description.trim() || undefined,
        composeContent: composeContent.trim() || 'version: "3"\nservices:\n  app:\n    image: nginx:latest\n    ports:\n      - "8080:80"',
      });
      setName('');
      setDescription('');
      setComposeContent('');
      onOpenChange(false);
      onSuccess?.();
    } catch {
      // Error handled by mutation
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-lg">
        <form onSubmit={handleSubmit}>
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <Plus className="h-5 w-5" />
              {t('compose.createProject')}
            </DialogTitle>
            <DialogDescription>
              {t('compose.createProjectDesc')}
            </DialogDescription>
          </DialogHeader>

          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="project-name">{t('compose.projectName')}</Label>
              <Input
                id="project-name"
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder={t('compose.projectNamePlaceholder')}
                required
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="project-desc">{t('compose.description')}</Label>
              <Input
                id="project-desc"
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                placeholder={t('compose.descriptionPlaceholder')}
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="compose-content">{t('compose.composeFile')}</Label>
              <textarea
                id="compose-content"
                className="flex min-h-32 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-50 font-mono"
                value={composeContent}
                onChange={(e) => setComposeContent(e.target.value)}
                placeholder="version: &quot;3&quot;\nservices:\n  ..."
              />
            </div>
          </div>

          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
              {t('compose.cancel')}
            </Button>
            <Button type="submit" disabled={!name.trim() || createProject.isPending}>
              {createProject.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
              {t('compose.create')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
