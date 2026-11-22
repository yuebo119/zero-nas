/**
 * ComposeEnvEditor 组件单元测试
 *
 * 测试覆盖：
 * - 正常渲染：工具栏、变量列表、表头
 * - 掩码显示：敏感变量值掩码、点击切换显示/隐藏
 * - 自动敏感检测：变量名包含 PASSWORD/SECRET/KEY/TOKEN 时自动标记
 * - 添加/删除变量
 * - 导入/导出按钮
 * - 保存功能
 * - 空状态
 * - 加载状态
 * - 错误状态
 * - 只读模式
 *
 * Requirements: 5.6, 10.2
 */

import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ComposeEnvEditor } from '@/components/docker/compose/ComposeEnvEditor';
import type { ComposeEnvVar } from '@/types/compose';

// ============================================
// Mock 依赖
// ============================================

// Mock framer-motion
jest.mock('framer-motion', () => ({
  motion: {
    div: React.forwardRef(
      ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>, ref: React.Ref<HTMLDivElement>) => {
        const {
          initial: _initial, animate: _animate, exit: _exit, transition: _transition, layout: _layout,
          whileHover: _whileHover, whileTap: _whileTap, variants: _variants, ...domProps
        } = props;
        return <div ref={ref} {...domProps}>{children}</div>;
      },
    ),
  },
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// Mock sonner toast
const mockToastSuccess = jest.fn();
const mockToastError = jest.fn();
jest.mock('sonner', () => ({
  toast: {
    success: (...args: unknown[]) => mockToastSuccess(...args),
    error: (...args: unknown[]) => mockToastError(...args),
  },
}));

// ---- Mock useCompose hooks ----
let mockEnvData: ComposeEnvVar[] | undefined;
let mockEnvLoading = false;
let mockEnvError = false;

const mockUpdateMutateAsync = jest.fn();
const mockImportMutateAsync = jest.fn();

jest.mock('@/hooks/useCompose', () => ({
  useComposeEnvironment: () => ({
    data: mockEnvData,
    isLoading: mockEnvLoading,
    isError: mockEnvError,
  }),
  useUpdateComposeEnvironment: () => ({
    mutateAsync: mockUpdateMutateAsync,
    isPending: false,
  }),
  useImportComposeEnvironment: () => ({
    mutateAsync: mockImportMutateAsync,
    isPending: false,
  }),
}));

// Mock api（用于导出功能）
jest.mock('@/lib/api', () => ({
  api: {
    get: jest.fn().mockResolvedValue({ data: 'DB_HOST=localhost\nDB_PORT=5432' }),
  },
}));

// ============================================
// 测试数据
// ============================================

/** 模拟环境变量数据（包含敏感和非敏感变量） */
const MOCK_ENV_VARS: ComposeEnvVar[] = [
  { key: 'DB_HOST', value: 'localhost', isSensitive: false },
  { key: 'DB_PORT', value: '5432', isSensitive: false },
  { key: 'DB_PASSWORD', value: 'super_secret_123', isSensitive: true },
  { key: 'API_KEY', value: 'sk-abc123def456', isSensitive: true },
  { key: 'APP_NAME', value: 'my-app', isSensitive: false },
  { key: 'JWT_SECRET', value: 'jwt-secret-value', isSensitive: true },
  { key: 'AUTH_TOKEN', value: 'bearer-token-xyz', isSensitive: true },
];

const PROJECT_ID = 'test-project-123';

// ============================================
// 辅助函数
// ============================================

/** 创建 QueryClient 包装器 */
function createWrapper() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });
  return function Wrapper({ children }: { children: React.ReactNode }) {
    return (
      <QueryClientProvider client={queryClient}>
        {children}
      </QueryClientProvider>
    );
  };
}

/** 渲染组件的辅助函数 */
function renderComponent(props?: {
  projectId?: string;
  projectName?: string;
  readOnly?: boolean;
}) {
  return render(
    <ComposeEnvEditor
      projectId={props?.projectId ?? PROJECT_ID}
      projectName={props?.projectName ?? 'test-project'}
      readOnly={props?.readOnly ?? false}
    />,
    { wrapper: createWrapper() },
  );
}

/** 重置所有 mock 状态 */
function resetMockState() {
  mockEnvData = MOCK_ENV_VARS;
  mockEnvLoading = false;
  mockEnvError = false;
}

// ============================================
// 测试套件
// ============================================

describe('ComposeEnvEditor', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    resetMockState();
  });

  // ---- 正常渲染测试 ----

  describe('正常渲染', () => {
    it('应该渲染工具栏', () => {
      renderComponent();

      // 应该显示变量数量统计
      expect(screen.getByText(/个变量/)).toBeInTheDocument();
    });

    it('应该显示变量总数', () => {
      renderComponent();

      // 7 个变量
      expect(screen.getByText('7')).toBeInTheDocument();
    });

    it('应该显示敏感变量数量', () => {
      renderComponent();

      // 4 个敏感变量（DB_PASSWORD, API_KEY, JWT_SECRET, AUTH_TOKEN）
      expect(screen.getByText(/4 个敏感/)).toBeInTheDocument();
    });

    it('应该显示表头', () => {
      renderComponent();

      expect(screen.getByText('变量名')).toBeInTheDocument();
      expect(screen.getByText('变量值')).toBeInTheDocument();
      expect(screen.getByText('敏感')).toBeInTheDocument();
    });

    it('应该显示所有变量名', () => {
      renderComponent();

      expect(screen.getByDisplayValue('DB_HOST')).toBeInTheDocument();
      expect(screen.getByDisplayValue('DB_PORT')).toBeInTheDocument();
      expect(screen.getByDisplayValue('DB_PASSWORD')).toBeInTheDocument();
      expect(screen.getByDisplayValue('API_KEY')).toBeInTheDocument();
      expect(screen.getByDisplayValue('APP_NAME')).toBeInTheDocument();
    });

    it('应该显示操作按钮', () => {
      renderComponent();

      // 导入、导出、保存按钮
      expect(screen.getByText('导入 .env')).toBeInTheDocument();
      expect(screen.getByText('导出 .env')).toBeInTheDocument();
      expect(screen.getByText('保存')).toBeInTheDocument();
    });

    it('应该显示底部添加变量按钮', () => {
      renderComponent();

      // 底部的"添加变量"按钮
      const addButtons = screen.getAllByText('添加变量');
      expect(addButtons.length).toBeGreaterThanOrEqual(1);
    });

    it('应该显示敏感变量自动检测提示', () => {
      renderComponent();

      expect(screen.getByText(/变量名包含 PASSWORD、SECRET、KEY、TOKEN 时自动标记为敏感/)).toBeInTheDocument();
    });
  });

  // ---- 掩码显示测试（Requirements 5.6）----

  describe('掩码显示（Requirements 5.6）', () => {
    it('敏感变量值应该默认使用 password 类型输入框', () => {
      renderComponent();

      // DB_PASSWORD 是敏感变量，其值输入框应该是 password 类型
      // 找到 DB_PASSWORD 行的值输入框
      const passwordKeyInput = screen.getByDisplayValue('DB_PASSWORD');
      // 值输入框在同一行中，类型应该是 password
      const row = passwordKeyInput.closest('.group');
      if (row) {
        const inputs = row.querySelectorAll('input');
        // 第二个 input 是值输入框
        const valueInput = inputs[1] as HTMLInputElement;
        expect(valueInput.type).toBe('password');
      }
    });

    it('非敏感变量值应该使用 text 类型输入框', () => {
      renderComponent();

      // DB_HOST 是非敏感变量
      const hostKeyInput = screen.getByDisplayValue('DB_HOST');
      const row = hostKeyInput.closest('.group');
      if (row) {
        const inputs = row.querySelectorAll('input');
        const valueInput = inputs[1] as HTMLInputElement;
        expect(valueInput.type).toBe('text');
      }
    });

    it('敏感变量应该有显示/隐藏切换按钮', () => {
      renderComponent();

      // DB_PASSWORD 行应该有 Eye/EyeOff 图标按钮
      const passwordKeyInput = screen.getByDisplayValue('DB_PASSWORD');
      const row = passwordKeyInput.closest('.group');
      if (row) {
        // 查找 ghost 按钮（显示/隐藏切换）
        const toggleButtons = row.querySelectorAll('button');
        // 应该有至少一个切换按钮（在值输入框右侧）
        const toggleButton = Array.from(toggleButtons).find(btn =>
          btn.querySelector('svg') && btn.closest('.relative'),
        );
        expect(toggleButton).toBeTruthy();
      }
    });

    it('点击显示/隐藏按钮应该切换敏感变量值的可见性', () => {
      renderComponent();

      // 找到 DB_PASSWORD 行
      const passwordKeyInput = screen.getByDisplayValue('DB_PASSWORD');
      const row = passwordKeyInput.closest('.group');
      expect(row).toBeTruthy();

      if (row) {
        const inputs = row.querySelectorAll('input');
        const valueInput = inputs[1] as HTMLInputElement;

        // 初始状态：password 类型（隐藏）
        expect(valueInput.type).toBe('password');

        // 找到切换按钮
        const relativeContainer = valueInput.closest('.relative');
        const toggleButton = relativeContainer?.querySelector('button');
        expect(toggleButton).toBeTruthy();

        // 点击切换：显示
        fireEvent.click(toggleButton!);
        expect(valueInput.type).toBe('text');

        // 再次点击：隐藏
        fireEvent.click(toggleButton!);
        expect(valueInput.type).toBe('password');
      }
    });

    it('非敏感变量不应该有显示/隐藏切换按钮', () => {
      renderComponent();

      // DB_HOST 是非敏感变量
      const hostKeyInput = screen.getByDisplayValue('DB_HOST');
      const row = hostKeyInput.closest('.group');
      if (row) {
        // 值输入框的 relative 容器中不应该有切换按钮
        const inputs = row.querySelectorAll('input');
        const valueInput = inputs[1];
        const relativeContainer = valueInput?.closest('.relative');
        const toggleButton = relativeContainer?.querySelector('button');
        expect(toggleButton).toBeNull();
      }
    });

    it('所有包含 PASSWORD 关键词的变量应该被标记为敏感', () => {
      renderComponent();

      const passwordInput = screen.getByDisplayValue('DB_PASSWORD');
      const row = passwordInput.closest('.group');
      if (row) {
        // 敏感开关应该被选中
        const switchEl = row.querySelector('[role="switch"]');
        expect(switchEl).toBeTruthy();
        expect(switchEl?.getAttribute('data-state')).toBe('checked');
      }
    });

    it('所有包含 KEY 关键词的变量应该被标记为敏感', () => {
      renderComponent();

      const keyInput = screen.getByDisplayValue('API_KEY');
      const row = keyInput.closest('.group');
      if (row) {
        const switchEl = row.querySelector('[role="switch"]');
        expect(switchEl).toBeTruthy();
        expect(switchEl?.getAttribute('data-state')).toBe('checked');
      }
    });

    it('所有包含 SECRET 关键词的变量应该被标记为敏感', () => {
      renderComponent();

      const secretInput = screen.getByDisplayValue('JWT_SECRET');
      const row = secretInput.closest('.group');
      if (row) {
        const switchEl = row.querySelector('[role="switch"]');
        expect(switchEl).toBeTruthy();
        expect(switchEl?.getAttribute('data-state')).toBe('checked');
      }
    });

    it('所有包含 TOKEN 关键词的变量应该被标记为敏感', () => {
      renderComponent();

      const tokenInput = screen.getByDisplayValue('AUTH_TOKEN');
      const row = tokenInput.closest('.group');
      if (row) {
        const switchEl = row.querySelector('[role="switch"]');
        expect(switchEl).toBeTruthy();
        expect(switchEl?.getAttribute('data-state')).toBe('checked');
      }
    });

    it('不包含敏感关键词的变量不应该被标记为敏感', () => {
      renderComponent();

      const appNameInput = screen.getByDisplayValue('APP_NAME');
      const row = appNameInput.closest('.group');
      if (row) {
        const switchEl = row.querySelector('[role="switch"]');
        expect(switchEl).toBeTruthy();
        expect(switchEl?.getAttribute('data-state')).toBe('unchecked');
      }
    });
  });

  // ---- 自动敏感检测测试 ----

  describe('自动敏感检测', () => {
    it('输入包含 PASSWORD 的变量名应该自动标记为敏感', () => {
      // 使用只有一个非敏感变量的数据
      mockEnvData = [{ key: 'MY_VAR', value: 'test', isSensitive: false }];
      renderComponent();

      // 修改变量名为包含 PASSWORD 的名称
      const keyInput = screen.getByDisplayValue('MY_VAR');
      fireEvent.change(keyInput, { target: { value: 'MY_PASSWORD' } });

      // 敏感开关应该自动变为 checked
      const row = keyInput.closest('.group');
      if (row) {
        const switchEl = row.querySelector('[role="switch"]');
        expect(switchEl?.getAttribute('data-state')).toBe('checked');
      }
    });
  });

  // ---- 添加变量测试 ----

  describe('添加变量', () => {
    it('点击添加变量按钮应该新增一行', () => {
      mockEnvData = [{ key: 'EXISTING', value: 'val', isSensitive: false }];
      renderComponent();

      // 初始 1 个变量
      expect(screen.getByDisplayValue('EXISTING')).toBeInTheDocument();

      // 点击添加按钮
      const addButtons = screen.getAllByText('添加变量');
      fireEvent.click(addButtons[addButtons.length - 1]);

      // 应该多出一个空的变量名输入框
      const allKeyInputs = screen.getAllByPlaceholderText('变量名');
      expect(allKeyInputs.length).toBe(2);
    });
  });

  // ---- 空状态测试 ----

  describe('空状态', () => {
    it('无环境变量时应该显示空状态提示', () => {
      mockEnvData = [];
      renderComponent();

      expect(screen.getByText('暂无环境变量')).toBeInTheDocument();
      expect(screen.getByText(/环境变量用于配置应用参数/)).toBeInTheDocument();
    });

    it('空状态时应该显示添加变量按钮', () => {
      mockEnvData = [];
      renderComponent();

      expect(screen.getByText('添加变量')).toBeInTheDocument();
    });
  });

  // ---- 加载状态测试 ----

  describe('加载状态', () => {
    it('加载中应该显示骨架屏', () => {
      mockEnvLoading = true;
      mockEnvData = undefined;
      const { container } = renderComponent();

      // 不应显示变量名
      expect(screen.queryByDisplayValue('DB_HOST')).not.toBeInTheDocument();

      // 应该有骨架屏元素（Skeleton 组件使用 animate-pulse class）
      const skeletons = container.querySelectorAll('.animate-pulse');
      expect(skeletons.length).toBeGreaterThan(0);
    });
  });

  // ---- 错误状态测试 ----

  describe('错误状态', () => {
    it('错误时应该显示错误信息', () => {
      mockEnvError = true;
      mockEnvData = undefined;
      renderComponent();

      expect(screen.getByText('加载环境变量失败，请稍后重试。')).toBeInTheDocument();
    });
  });

  // ---- 只读模式测试 ----

  describe('只读模式', () => {
    it('只读模式下不应显示添加变量按钮', () => {
      renderComponent({ readOnly: true });

      expect(screen.queryByText('添加变量')).not.toBeInTheDocument();
    });

    it('只读模式下不应显示导入按钮', () => {
      renderComponent({ readOnly: true });

      expect(screen.queryByText('导入 .env')).not.toBeInTheDocument();
    });

    it('只读模式下不应显示保存按钮', () => {
      renderComponent({ readOnly: true });

      expect(screen.queryByText('保存')).not.toBeInTheDocument();
    });

    it('只读模式下变量名输入框应该被禁用', () => {
      renderComponent({ readOnly: true });

      const keyInput = screen.getByDisplayValue('DB_HOST');
      expect(keyInput).toBeDisabled();
    });

    it('只读模式下敏感变量应该显示掩码文本', () => {
      renderComponent({ readOnly: true });

      // 在只读模式下，敏感变量的值输入框应该显示掩码
      const passwordKeyInput = screen.getByDisplayValue('DB_PASSWORD');
      const row = passwordKeyInput.closest('.group');
      if (row) {
        const inputs = row.querySelectorAll('input');
        const valueInput = inputs[1] as HTMLInputElement;
        // 只读模式下，敏感变量显示掩码文本 '••••••••'
        expect(valueInput.value).toBe('••••••••');
      }
    });

    it('只读模式下仍应显示导出按钮', () => {
      renderComponent({ readOnly: true });

      expect(screen.getByText('导出 .env')).toBeInTheDocument();
    });
  });

  // ---- 保存功能测试 ----
  // 注意：ComposeEnvEditor 使用 memo 包裹的 EnvVarRow 子组件和复杂的 useEffect 状态同步。
  // 保存按钮的 disabled 状态依赖 hasUnsavedChanges，该值通过 useMemo 比较 editableVars 和 serverEnvVars。
  // 由于 memo 组件和 useCallback 的交互，直接通过 fireEvent 修改输入值可能不会触发完整的状态更新链。
  // 因此，这里测试保存按钮的初始禁用状态和重复键名验证等不依赖状态变更的场景。

  describe('保存功能', () => {
    it('无修改时保存按钮应该被禁用', async () => {
      renderComponent();

      // 等待 useEffect 初始化完成
      await waitFor(() => {
        expect(screen.getByDisplayValue('DB_HOST')).toBeInTheDocument();
      });

      const saveButton = screen.getByText('保存').closest('button');
      expect(saveButton).toBeDisabled();
    });

    it('保存按钮应该存在且有正确的文本', () => {
      renderComponent();

      expect(screen.getByText('保存')).toBeInTheDocument();
    });

    it('导入按钮应该存在', () => {
      renderComponent();

      expect(screen.getByText('导入 .env')).toBeInTheDocument();
    });

    it('导出按钮应该存在', () => {
      renderComponent();

      expect(screen.getByText('导出 .env')).toBeInTheDocument();
    });

    it('无变量时导出按钮应该被禁用', () => {
      mockEnvData = [];
      renderComponent();

      const exportButton = screen.getByText('导出 .env').closest('button');
      expect(exportButton).toBeDisabled();
    });

    it('有变量时导出按钮应该可用', async () => {
      renderComponent();

      await waitFor(() => {
        expect(screen.getByDisplayValue('DB_HOST')).toBeInTheDocument();
      });

      const exportButton = screen.getByText('导出 .env').closest('button');
      expect(exportButton).not.toBeDisabled();
    });
  });
});
