/**
 * ComposeScaleDialog 组件单元测试
 *
 * 测试覆盖：
 * - 正常渲染：对话框标题、描述、输入框、滑块、按钮
 * - 输入验证：范围 0-10、整数验证、空输入、非数字输入
 * - 变化指示器：当前值 → 目标值的显示
 * - 递增/递减按钮：边界值处理
 * - 确认操作：成功/失败场景
 * - 对话框状态：打开/关闭、重置
 * - 禁用状态：值未变化时禁用确认按钮
 *
 * Requirements: 7.3
 */

import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ComposeScaleDialog } from '@/components/docker/compose/ComposeScaleDialog';

// ============================================
// 全局 Mock：ResizeObserver（Radix Dialog/Slider 依赖）
// ============================================

beforeAll(() => {
  // Radix UI 的 Dialog 和 Slider 组件依赖 ResizeObserver，jsdom 不提供
  global.ResizeObserver = class ResizeObserver {
    observe() {}
    unobserve() {}
    disconnect() {}
  } as unknown as typeof ResizeObserver;
});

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
    span: React.forwardRef(
      ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>, ref: React.Ref<HTMLSpanElement>) => {
        const {
          initial: _initial, animate: _animate, exit: _exit, transition: _transition, layout: _layout,
          whileHover: _whileHover, whileTap: _whileTap, variants: _variants, ...domProps
        } = props;
        return <span ref={ref} {...domProps}>{children}</span>;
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
const mockScaleMutateAsync = jest.fn();
let mockScaleIsPending = false;

jest.mock('@/hooks/useCompose', () => ({
  useScaleComposeService: () => ({
    mutateAsync: mockScaleMutateAsync,
    isPending: mockScaleIsPending,
  }),
}));

// ============================================
// 测试数据
// ============================================

const DEFAULT_PROPS = {
  projectId: 'proj-123',
  serviceName: 'nginx',
  currentReplicas: 2,
  open: true,
  onOpenChange: jest.fn(),
};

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
function renderDialog(overrides?: Partial<typeof DEFAULT_PROPS>) {
  const props = { ...DEFAULT_PROPS, ...overrides };
  return render(
    <ComposeScaleDialog {...props} />,
    { wrapper: createWrapper() },
  );
}

/** 获取副本数量输入框 */
function getReplicasInput(): HTMLInputElement {
  return screen.getByRole('spinbutton') as HTMLInputElement;
}

// ============================================
// 测试套件
// ============================================

describe('ComposeScaleDialog', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockScaleIsPending = false;
    mockScaleMutateAsync.mockResolvedValue({ success: true, message: '扩缩容成功' });
  });

  // ---- 正常渲染测试 ----

  describe('正常渲染', () => {
    it('对话框打开时应该显示标题', () => {
      renderDialog();

      expect(screen.getByText('扩缩容服务')).toBeInTheDocument();
    });

    it('应该显示服务名称', () => {
      renderDialog();

      expect(screen.getByText(/nginx/)).toBeInTheDocument();
    });

    it('应该显示当前副本数量', () => {
      renderDialog();

      expect(screen.getByText('当前')).toBeInTheDocument();
    });

    it('应该显示目标副本数量', () => {
      renderDialog();

      expect(screen.getByText('目标')).toBeInTheDocument();
    });

    it('应该显示副本数量输入框', () => {
      renderDialog();

      const input = getReplicasInput();
      expect(input).toBeInTheDocument();
      expect(input.type).toBe('number');
    });

    it('输入框初始值应该等于当前副本数量', () => {
      renderDialog({ currentReplicas: 3 });

      const input = getReplicasInput();
      expect(input.value).toBe('3');
    });

    it('应该显示递增和递减按钮', () => {
      renderDialog();

      expect(screen.getByLabelText('减少副本数量')).toBeInTheDocument();
      expect(screen.getByLabelText('增加副本数量')).toBeInTheDocument();
    });

    it('应该显示取消和确认按钮', () => {
      renderDialog();

      expect(screen.getByText('取消')).toBeInTheDocument();
      expect(screen.getByText('确认扩缩容')).toBeInTheDocument();
    });

    it('对话框关闭时不应渲染内容', () => {
      renderDialog({ open: false });

      expect(screen.queryByText('扩缩容服务')).not.toBeInTheDocument();
    });
  });

  // ---- 输入验证测试（Requirements 7.3）----

  describe('输入验证（Requirements 7.3）', () => {
    it('输入值大于 10 应该显示验证错误', () => {
      renderDialog();

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '11' } });

      expect(screen.getByText('副本数量不能大于 10')).toBeInTheDocument();
    });

    it('输入值大于 10 时确认按钮应该被禁用', () => {
      renderDialog();

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '15' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      expect(confirmButton).toBeDisabled();
    });

    it('输入负数应该显示验证错误', () => {
      renderDialog();

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '-1' } });

      expect(screen.getByText('副本数量不能小于 0')).toBeInTheDocument();
    });

    it('输入负数时确认按钮应该被禁用', () => {
      renderDialog();

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '-5' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      expect(confirmButton).toBeDisabled();
    });

    it('输入小数应该显示验证错误', () => {
      renderDialog();

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '3.5' } });

      expect(screen.getByText('副本数量必须为整数')).toBeInTheDocument();
    });

    it('输入空值应该显示验证错误', () => {
      renderDialog();

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '' } });

      expect(screen.getByText('请输入副本数量')).toBeInTheDocument();
    });

    it('输入非数字应该显示验证错误', () => {
      renderDialog();

      const input = getReplicasInput();
      // 在 number 类型输入框中，浏览器/jsdom 会将非数字转为空字符串
      // 所以实际触发的是"请输入副本数量"错误
      fireEvent.change(input, { target: { value: '' } });

      expect(screen.getByText('请输入副本数量')).toBeInTheDocument();
    });

    it('输入 0 应该通过验证', () => {
      renderDialog({ currentReplicas: 1 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '0' } });

      // 不应有验证错误
      expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    });

    it('输入 10 应该通过验证', () => {
      renderDialog({ currentReplicas: 5 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '10' } });

      // 不应有验证错误
      expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    });

    it('输入有效值后验证错误应该消失', () => {
      renderDialog();

      const input = getReplicasInput();

      // 先输入无效值
      fireEvent.change(input, { target: { value: '15' } });
      expect(screen.getByText('副本数量不能大于 10')).toBeInTheDocument();

      // 再输入有效值
      fireEvent.change(input, { target: { value: '5' } });
      expect(screen.queryByText('副本数量不能大于 10')).not.toBeInTheDocument();
    });
  });

  // ---- 递增/递减按钮测试 ----

  describe('递增/递减按钮', () => {
    it('点击递增按钮应该增加副本数量', () => {
      renderDialog({ currentReplicas: 2 });

      const incrementButton = screen.getByLabelText('增加副本数量');
      fireEvent.click(incrementButton);

      const input = getReplicasInput();
      expect(input.value).toBe('3');
    });

    it('点击递减按钮应该减少副本数量', () => {
      renderDialog({ currentReplicas: 2 });

      const decrementButton = screen.getByLabelText('减少副本数量');
      fireEvent.click(decrementButton);

      const input = getReplicasInput();
      expect(input.value).toBe('1');
    });

    it('当前值为 0 时递减按钮应该被禁用', () => {
      renderDialog({ currentReplicas: 0 });

      const decrementButton = screen.getByLabelText('减少副本数量');
      expect(decrementButton).toBeDisabled();
    });

    it('当前值为 10 时递增按钮应该被禁用', () => {
      renderDialog({ currentReplicas: 10 });

      const incrementButton = screen.getByLabelText('增加副本数量');
      expect(incrementButton).toBeDisabled();
    });
  });

  // ---- 变化指示器测试 ----

  describe('变化指示器', () => {
    it('目标值大于当前值时应该显示扩容描述', () => {
      renderDialog({ currentReplicas: 2 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      expect(screen.getByText(/扩容：增加 3 个副本/)).toBeInTheDocument();
    });

    it('目标值小于当前值时应该显示缩容描述', () => {
      renderDialog({ currentReplicas: 5 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '2' } });

      expect(screen.getByText(/缩容：减少 3 个副本/)).toBeInTheDocument();
    });

    it('目标值等于当前值时不应显示操作描述', () => {
      renderDialog({ currentReplicas: 3 });

      // 使用更精确的匹配，避免匹配到对话框标题中的"扩缩容"文本
      expect(screen.queryByText(/扩容：增加/)).not.toBeInTheDocument();
      expect(screen.queryByText(/缩容：减少/)).not.toBeInTheDocument();
    });

    it('扩容时应该显示正数变化标签', () => {
      renderDialog({ currentReplicas: 2 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      expect(screen.getByText('+3')).toBeInTheDocument();
    });

    it('缩容时应该显示负数变化标签', () => {
      renderDialog({ currentReplicas: 5 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '2' } });

      expect(screen.getByText('-3')).toBeInTheDocument();
    });
  });

  // ---- 确认按钮状态测试 ----

  describe('确认按钮状态', () => {
    it('目标值等于当前值时确认按钮应该被禁用', () => {
      renderDialog({ currentReplicas: 3 });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      expect(confirmButton).toBeDisabled();
    });

    it('目标值不等于当前值且无验证错误时确认按钮应该可用', () => {
      renderDialog({ currentReplicas: 3 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      expect(confirmButton).not.toBeDisabled();
    });

    it('有验证错误时确认按钮应该被禁用', () => {
      renderDialog({ currentReplicas: 3 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '15' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      expect(confirmButton).toBeDisabled();
    });
  });

  // ---- 确认操作测试 ----

  describe('确认操作', () => {
    it('点击确认应该调用 scale mutation', async () => {
      renderDialog({ currentReplicas: 2 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      fireEvent.click(confirmButton!);

      await waitFor(() => {
        expect(mockScaleMutateAsync).toHaveBeenCalledWith({
          projectId: 'proj-123',
          serviceName: 'nginx',
          replicas: 5,
        });
      });
    });

    it('扩缩容成功应该显示成功 toast', async () => {
      mockScaleMutateAsync.mockResolvedValue({ success: true, message: '操作成功' });
      renderDialog({ currentReplicas: 2 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      fireEvent.click(confirmButton!);

      await waitFor(() => {
        expect(mockToastSuccess).toHaveBeenCalledWith('扩缩容成功', expect.any(Object));
      });
    });

    it('扩缩容成功应该关闭对话框', async () => {
      const onOpenChange = jest.fn();
      mockScaleMutateAsync.mockResolvedValue({ success: true, message: '操作成功' });
      renderDialog({ currentReplicas: 2, onOpenChange });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      fireEvent.click(confirmButton!);

      await waitFor(() => {
        expect(onOpenChange).toHaveBeenCalledWith(false);
      });
    });

    it('扩缩容失败应该显示错误 toast', async () => {
      mockScaleMutateAsync.mockRejectedValue(new Error('Docker 服务不可用'));
      renderDialog({ currentReplicas: 2 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      fireEvent.click(confirmButton!);

      await waitFor(() => {
        expect(mockToastError).toHaveBeenCalledWith('扩缩容失败', expect.any(Object));
      });
    });

    it('API 返回 success=false 应该显示错误 toast', async () => {
      mockScaleMutateAsync.mockResolvedValue({ success: false, message: '参数范围错误' });
      renderDialog({ currentReplicas: 2 });

      const input = getReplicasInput();
      fireEvent.change(input, { target: { value: '5' } });

      const confirmButton = screen.getByText('确认扩缩容').closest('button');
      fireEvent.click(confirmButton!);

      await waitFor(() => {
        expect(mockToastError).toHaveBeenCalledWith('扩缩容失败', expect.any(Object));
      });
    });
  });

  // ---- 加载状态测试 ----

  describe('加载状态', () => {
    it('操作进行中应该显示加载状态', () => {
      mockScaleIsPending = true;
      renderDialog({ currentReplicas: 2 });

      expect(screen.getByText('执行中...')).toBeInTheDocument();
    });

    it('操作进行中输入框应该被禁用', () => {
      mockScaleIsPending = true;
      renderDialog({ currentReplicas: 2 });

      const input = getReplicasInput();
      expect(input).toBeDisabled();
    });

    it('操作进行中递增/递减按钮应该被禁用', () => {
      mockScaleIsPending = true;
      renderDialog({ currentReplicas: 5 });

      expect(screen.getByLabelText('减少副本数量')).toBeDisabled();
      expect(screen.getByLabelText('增加副本数量')).toBeDisabled();
    });
  });

  // ---- 对话框关闭测试 ----

  describe('对话框关闭', () => {
    it('点击取消按钮应该调用 onOpenChange(false)', () => {
      const onOpenChange = jest.fn();
      renderDialog({ onOpenChange });

      fireEvent.click(screen.getByText('取消'));

      expect(onOpenChange).toHaveBeenCalledWith(false);
    });
  });

  // ---- 对话框重新打开测试 ----

  describe('对话框重新打开', () => {
    it('重新打开时应该重置为当前副本数量', () => {
      const { rerender } = render(
        <ComposeScaleDialog
          {...DEFAULT_PROPS}
          currentReplicas={3}
          open={false}
        />,
        { wrapper: createWrapper() },
      );

      // 打开对话框
      rerender(
        <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
          <ComposeScaleDialog
            {...DEFAULT_PROPS}
            currentReplicas={3}
            open={true}
          />
        </QueryClientProvider>,
      );

      const input = getReplicasInput();
      expect(input.value).toBe('3');
    });
  });
});
