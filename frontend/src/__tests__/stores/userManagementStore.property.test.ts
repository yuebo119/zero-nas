/**
 * 用户管理状态 Store 属性测试
 * 
 * 使用 fast-check 进行属性测试，验证 userManagementStore 的正确性属性。
 * 
 * Feature: user-management-redesign
 * Property 1: 视图模式切换正确性
 * Validates: Requirements 1.2
 */

import * as fc from 'fast-check';
import { useUserManagementStore } from '@/stores/userManagementStore';
import type { UserViewMode } from '@/types/user';

describe('Property 1: 视图模式切换正确性', () => {
  // ============================================================================
  // 测试前置设置
  // ============================================================================
  
  /**
   * 每个测试前重置 store 状态
   */
  beforeEach(() => {
    useUserManagementStore.getState().reset();
  });

  // ============================================================================
  // 辅助生成器
  // ============================================================================
  
  /**
   * 视图模式生成器
   * 生成有效的视图模式值：'card' 或 'table'
   */
  const viewModeArb: fc.Arbitrary<UserViewMode> = fc.constantFrom('card', 'table');
  
  /**
   * 视图模式切换序列生成器
   * 生成一系列视图模式切换操作
   */
  const viewModeSequenceArb = fc.array(viewModeArb, { minLength: 1, maxLength: 50 });

  // ============================================================================
  // 属性 1.1：设置视图模式后，状态应该与设置的值一致
  // ============================================================================
  
  /**
   * 属性测试：设置视图模式后状态一致性
   * 
   * 对于任意有效的视图模式值，调用 setViewMode 后，
   * store 中的 viewMode 状态应该与设置的值完全一致。
   * 
   * **Validates: Requirements 1.2**
   */
  test('设置视图模式后，状态应该与设置的值一致', () => {
    fc.assert(
      fc.property(viewModeArb, (targetMode) => {
        // 获取 store 实例
        const store = useUserManagementStore.getState();
        
        // 执行视图模式切换
        store.setViewMode(targetMode);
        
        // 获取更新后的状态
        const currentMode = useUserManagementStore.getState().viewMode;
        
        // 验证状态与设置值一致
        return currentMode === targetMode;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 1.2：连续多次切换视图模式，最终状态应该与最后一次设置的值一致
  // ============================================================================
  
  /**
   * 属性测试：连续切换后最终状态正确性
   * 
   * 对于任意视图模式切换序列，执行完所有切换操作后，
   * store 中的 viewMode 状态应该与序列中最后一个值一致。
   * 
   * **Validates: Requirements 1.2**
   */
  test('连续多次切换视图模式，最终状态应该与最后一次设置的值一致', () => {
    fc.assert(
      fc.property(viewModeSequenceArb, (modeSequence) => {
        // 获取 store 实例
        const store = useUserManagementStore.getState();
        
        // 执行所有视图模式切换
        for (const mode of modeSequence) {
          store.setViewMode(mode);
        }
        
        // 获取最终状态
        const finalMode = useUserManagementStore.getState().viewMode;
        
        // 获取序列中最后一个模式
        const expectedMode = modeSequence[modeSequence.length - 1];
        
        // 验证最终状态与最后设置的值一致
        return finalMode === expectedMode;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 1.3：视图模式只能是 'card' 或 'table'
  // ============================================================================
  
  /**
   * 属性测试：视图模式值域约束
   * 
   * 对于任意视图模式切换操作，store 中的 viewMode 状态
   * 应该始终是 'card' 或 'table' 之一。
   * 
   * **Validates: Requirements 1.2**
   */
  test('视图模式只能是 card 或 table', () => {
    const validModes: UserViewMode[] = ['card', 'table'];
    
    fc.assert(
      fc.property(viewModeSequenceArb, (modeSequence) => {
        // 获取 store 实例
        const store = useUserManagementStore.getState();
        
        // 执行所有视图模式切换，并在每次切换后验证状态
        for (const mode of modeSequence) {
          store.setViewMode(mode);
          const currentMode = useUserManagementStore.getState().viewMode;
          
          // 验证当前状态是有效值
          if (!validModes.includes(currentMode)) {
            return false;
          }
        }
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 1.4：初始状态应该是 'card'
  // ============================================================================
  
  /**
   * 属性测试：初始状态正确性
   * 
   * 在重置 store 后，viewMode 的初始状态应该是 'card'。
   * 
   * **Validates: Requirements 1.2**
   */
  test('初始状态应该是 card', () => {
    fc.assert(
      fc.property(viewModeSequenceArb, (modeSequence) => {
        // 获取 store 实例
        const store = useUserManagementStore.getState();
        
        // 执行一些切换操作
        for (const mode of modeSequence) {
          store.setViewMode(mode);
        }
        
        // 重置 store
        store.reset();
        
        // 验证重置后的初始状态
        const initialMode = useUserManagementStore.getState().viewMode;
        return initialMode === 'card';
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 1.5：视图模式切换是幂等的
  // ============================================================================
  
  /**
   * 属性测试：视图模式切换幂等性
   * 
   * 对于任意视图模式，连续多次设置相同的模式，
   * 状态应该保持不变。
   * 
   * **Validates: Requirements 1.2**
   */
  test('视图模式切换是幂等的', () => {
    fc.assert(
      fc.property(
        viewModeArb,
        fc.integer({ min: 1, max: 10 }),
        (targetMode, repeatCount) => {
          // 获取 store 实例
          const store = useUserManagementStore.getState();
          
          // 第一次设置
          store.setViewMode(targetMode);
          const firstState = useUserManagementStore.getState().viewMode;
          
          // 重复设置相同的模式
          for (let i = 0; i < repeatCount; i++) {
            store.setViewMode(targetMode);
          }
          
          // 获取最终状态
          const finalState = useUserManagementStore.getState().viewMode;
          
          // 验证状态保持一致
          return firstState === finalState && finalState === targetMode;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 1.6：视图模式切换不影响其他状态
  // ============================================================================
  
  /**
   * 属性测试：视图模式切换隔离性
   * 
   * 对于任意视图模式切换操作，不应该影响 store 中的其他状态
   * （如选中用户、详情面板、模态框状态等）。
   * 
   * **Validates: Requirements 1.2**
   */
  test('视图模式切换不影响其他状态', () => {
    fc.assert(
      fc.property(
        viewModeArb,
        fc.array(fc.uuid(), { minLength: 0, maxLength: 5 }),
        fc.option(fc.uuid(), { nil: null }),
        fc.boolean(),
        (targetMode, selectedIds, detailPanelUserId, createModalOpen) => {
          // 获取 store 实例
          const store = useUserManagementStore.getState();
          
          // 设置一些初始状态
          if (selectedIds.length > 0) {
            store.selectAll(selectedIds);
          }
          if (detailPanelUserId) {
            store.openDetailPanel(detailPanelUserId);
          }
          if (createModalOpen) {
            store.openCreateModal();
          }
          
          // 记录切换前的其他状态
          const beforeState = useUserManagementStore.getState();
          const beforeSelectedIds = new Set(beforeState.selectedUserIds);
          const beforeDetailPanelUserId = beforeState.detailPanelUserId;
          const beforeCreateModalOpen = beforeState.createModalOpen;
          
          // 执行视图模式切换
          store.setViewMode(targetMode);
          
          // 获取切换后的状态
          const afterState = useUserManagementStore.getState();
          
          // 验证其他状态未被影响
          const selectedIdsUnchanged = 
            afterState.selectedUserIds.size === beforeSelectedIds.size &&
            [...afterState.selectedUserIds].every(id => beforeSelectedIds.has(id));
          const detailPanelUnchanged = afterState.detailPanelUserId === beforeDetailPanelUserId;
          const createModalUnchanged = afterState.createModalOpen === beforeCreateModalOpen;
          
          return selectedIdsUnchanged && detailPanelUnchanged && createModalUnchanged;
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// Property 14: 批量选择计数正确性
// ============================================================================

/**
 * 用户管理状态 Store 属性测试 - 批量选择计数
 * 
 * 使用 fast-check 进行属性测试，验证批量选择计数的正确性。
 * 
 * Feature: user-management-redesign
 * Property 14: 批量选择计数正确性
 * Validates: Requirements 6.1
 */
describe('Property 14: 批量选择计数正确性', () => {
  // ============================================================================
  // 测试前置设置
  // ============================================================================
  
  /**
   * 每个测试前重置 store 状态
   */
  beforeEach(() => {
    useUserManagementStore.getState().reset();
  });

  // ============================================================================
  // 辅助生成器
  // ============================================================================
  
  /**
   * 用户 ID 生成器
   * 生成有效的 UUID 格式用户 ID
   */
  const userIdArb = fc.uuid();
  
  /**
   * 用户 ID 列表生成器
   * 生成不重复的用户 ID 列表
   */
  const uniqueUserIdsArb = fc.uniqueArray(userIdArb, { minLength: 0, maxLength: 50 });
  
  /**
   * 选择操作类型
   */
  type SelectionOperation = 
    | { type: 'select'; userId: string }
    | { type: 'deselect'; userId: string }
    | { type: 'toggle'; userId: string }
    | { type: 'selectAll'; userIds: string[] }
    | { type: 'clear' };
  
  /**
   * 选择操作生成器
   * 生成各种选择操作
   */
  const selectionOperationArb = (availableUserIds: string[]): fc.Arbitrary<SelectionOperation> => {
    if (availableUserIds.length === 0) {
      return fc.oneof(
        fc.constant({ type: 'clear' } as SelectionOperation),
        fc.record({
          type: fc.constant('selectAll' as const),
          userIds: fc.constant([] as string[])
        })
      );
    }
    
    const userIdFromList = fc.constantFrom(...availableUserIds);
    
    return fc.oneof(
      fc.record({
        type: fc.constant('select' as const),
        userId: userIdFromList
      }),
      fc.record({
        type: fc.constant('deselect' as const),
        userId: userIdFromList
      }),
      fc.record({
        type: fc.constant('toggle' as const),
        userId: userIdFromList
      }),
      fc.record({
        type: fc.constant('selectAll' as const),
        userIds: fc.subarray(availableUserIds)
      }),
      fc.constant({ type: 'clear' } as SelectionOperation)
    );
  };
  
  /**
   * 选择操作序列生成器
   * 生成一系列选择操作
   */
  const selectionOperationSequenceArb = (availableUserIds: string[]) =>
    fc.array(selectionOperationArb(availableUserIds), { minLength: 1, maxLength: 30 });

  /**
   * 执行选择操作
   */
  const executeOperation = (operation: SelectionOperation): void => {
    const store = useUserManagementStore.getState();
    switch (operation.type) {
      case 'select':
        store.selectUser(operation.userId);
        break;
      case 'deselect':
        store.deselectUser(operation.userId);
        break;
      case 'toggle':
        store.toggleUserSelection(operation.userId);
        break;
      case 'selectAll':
        store.selectAll(operation.userIds);
        break;
      case 'clear':
        store.clearSelection();
        break;
    }
  };

  /**
   * 计算预期的选中用户集合
   * 模拟选择操作序列的预期结果
   */
  const calculateExpectedSelection = (operations: SelectionOperation[]): Set<string> => {
    const selected = new Set<string>();
    
    for (const operation of operations) {
      switch (operation.type) {
        case 'select':
          selected.add(operation.userId);
          break;
        case 'deselect':
          selected.delete(operation.userId);
          break;
        case 'toggle':
          if (selected.has(operation.userId)) {
            selected.delete(operation.userId);
          } else {
            selected.add(operation.userId);
          }
          break;
        case 'selectAll':
          selected.clear();
          for (const id of operation.userIds) {
            selected.add(id);
          }
          break;
        case 'clear':
          selected.clear();
          break;
      }
    }
    
    return selected;
  };

  // ============================================================================
  // 属性 14.1：选中用户后，selectedUserIds.size 应该正确反映选中数量
  // ============================================================================
  
  /**
   * 属性测试：选中用户后计数正确性
   * 
   * 对于任意用户 ID 列表，依次选中这些用户后，
   * selectedUserIds.size 应该等于不重复的用户 ID 数量。
   * 
   * **Validates: Requirements 6.1**
   */
  test('选中用户后，selectedUserIds.size 应该正确反映选中数量', () => {
    fc.assert(
      fc.property(uniqueUserIdsArb, (userIds) => {
        // 重置 store 状态，确保每次测试从干净状态开始
        useUserManagementStore.getState().reset();
        
        // 获取 store 实例
        const store = useUserManagementStore.getState();
        
        // 依次选中所有用户
        for (const userId of userIds) {
          store.selectUser(userId);
        }
        
        // 获取更新后的状态
        const selectedCount = useUserManagementStore.getState().selectedUserIds.size;
        
        // 验证选中数量等于用户 ID 数量（uniqueArray 保证不重复）
        return selectedCount === userIds.length;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.2：取消选中用户后，selectedUserIds.size 应该正确减少
  // ============================================================================
  
  /**
   * 属性测试：取消选中后计数正确性
   * 
   * 对于任意已选中的用户集合，取消选中部分用户后，
   * selectedUserIds.size 应该正确减少。
   * 
   * **Validates: Requirements 6.1**
   */
  test('取消选中用户后，selectedUserIds.size 应该正确减少', () => {
    fc.assert(
      fc.property(
        uniqueUserIdsArb.filter(arr => arr.length > 0),
        (userIds) => {
          // 重置 store 状态，确保每次测试从干净状态开始
          useUserManagementStore.getState().reset();
          
          // 获取 store 实例
          const store = useUserManagementStore.getState();
          
          // 先全选所有用户
          store.selectAll(userIds);
          
          // 随机选择要取消选中的用户数量
          const deselectCount = Math.floor(userIds.length / 2);
          const usersToDeselect = userIds.slice(0, deselectCount);
          
          // 取消选中部分用户
          for (const userId of usersToDeselect) {
            store.deselectUser(userId);
          }
          
          // 获取更新后的状态
          const selectedCount = useUserManagementStore.getState().selectedUserIds.size;
          const expectedCount = userIds.length - deselectCount;
          
          // 验证选中数量正确减少
          return selectedCount === expectedCount;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.3：全选用户后，selectedUserIds.size 应该等于传入的用户数量
  // ============================================================================
  
  /**
   * 属性测试：全选后计数正确性
   * 
   * 对于任意用户 ID 列表，执行全选操作后，
   * selectedUserIds.size 应该等于传入的用户 ID 数量。
   * 
   * **Validates: Requirements 6.1**
   */
  test('全选用户后，selectedUserIds.size 应该等于传入的用户数量', () => {
    fc.assert(
      fc.property(uniqueUserIdsArb, (userIds) => {
        // 重置 store 状态，确保每次测试从干净状态开始
        useUserManagementStore.getState().reset();
        
        // 获取 store 实例
        const store = useUserManagementStore.getState();
        
        // 执行全选操作
        store.selectAll(userIds);
        
        // 获取更新后的状态
        const selectedCount = useUserManagementStore.getState().selectedUserIds.size;
        
        // 验证选中数量等于传入的用户数量
        return selectedCount === userIds.length;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.4：清除选择后，selectedUserIds.size 应该为 0
  // ============================================================================
  
  /**
   * 属性测试：清除选择后计数为零
   * 
   * 对于任意已选中的用户集合，执行清除选择操作后，
   * selectedUserIds.size 应该为 0。
   * 
   * **Validates: Requirements 6.1**
   */
  test('清除选择后，selectedUserIds.size 应该为 0', () => {
    fc.assert(
      fc.property(uniqueUserIdsArb, (userIds) => {
        // 重置 store 状态，确保每次测试从干净状态开始
        useUserManagementStore.getState().reset();
        
        // 获取 store 实例
        const store = useUserManagementStore.getState();
        
        // 先选中一些用户
        store.selectAll(userIds);
        
        // 执行清除选择操作
        store.clearSelection();
        
        // 获取更新后的状态
        const selectedCount = useUserManagementStore.getState().selectedUserIds.size;
        
        // 验证选中数量为 0
        return selectedCount === 0;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.5：对于任意选择操作序列，最终的选中数量应该正确
  // ============================================================================
  
  /**
   * 属性测试：任意操作序列后计数正确性
   * 
   * 对于任意用户选择操作序列（包括选中、取消选中、切换、全选、清除），
   * 批量操作工具栏显示的选中数量应与实际选中的用户数量一致。
   * 
   * **Validates: Requirements 6.1**
   */
  test('对于任意选择操作序列，最终的选中数量应该正确', () => {
    fc.assert(
      fc.property(
        uniqueUserIdsArb.chain(userIds => 
          selectionOperationSequenceArb(userIds).map(ops => ({ userIds, operations: ops }))
        ),
        ({ operations }) => {
          // 获取 store 实例并重置
          useUserManagementStore.getState().reset();
          
          // 执行所有操作
          for (const operation of operations) {
            executeOperation(operation);
          }
          
          // 获取实际的选中状态
          const actualSelectedIds = useUserManagementStore.getState().selectedUserIds;
          const actualCount = actualSelectedIds.size;
          
          // 计算预期的选中状态
          const expectedSelectedIds = calculateExpectedSelection(operations);
          const expectedCount = expectedSelectedIds.size;
          
          // 验证选中数量一致
          if (actualCount !== expectedCount) {
            return false;
          }
          
          // 验证选中的用户 ID 集合一致
          if (actualSelectedIds.size !== expectedSelectedIds.size) {
            return false;
          }
          
          for (const id of actualSelectedIds) {
            if (!expectedSelectedIds.has(id)) {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.6：重复选中同一用户不会增加计数
  // ============================================================================
  
  /**
   * 属性测试：重复选中幂等性
   * 
   * 对于任意用户 ID，重复选中同一用户多次，
   * selectedUserIds.size 应该始终为 1。
   * 
   * **Validates: Requirements 6.1**
   */
  test('重复选中同一用户不会增加计数', () => {
    fc.assert(
      fc.property(
        userIdArb,
        fc.integer({ min: 1, max: 20 }),
        (userId, repeatCount) => {
          // 重置 store 状态，确保每次测试从干净状态开始
          useUserManagementStore.getState().reset();
          
          // 获取 store 实例
          const store = useUserManagementStore.getState();
          
          // 重复选中同一用户
          for (let i = 0; i < repeatCount; i++) {
            store.selectUser(userId);
          }
          
          // 获取更新后的状态
          const selectedCount = useUserManagementStore.getState().selectedUserIds.size;
          
          // 验证选中数量始终为 1
          return selectedCount === 1;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.7：取消选中未选中的用户不会影响计数
  // ============================================================================
  
  /**
   * 属性测试：取消选中未选中用户的安全性
   * 
   * 对于任意已选中的用户集合和一个未选中的用户，
   * 取消选中该未选中用户不会影响 selectedUserIds.size。
   * 
   * **Validates: Requirements 6.1**
   */
  test('取消选中未选中的用户不会影响计数', () => {
    fc.assert(
      fc.property(
        uniqueUserIdsArb,
        userIdArb,
        (selectedUserIds, unselectedUserId) => {
          // 重置 store 状态，确保每次测试从干净状态开始
          useUserManagementStore.getState().reset();
          
          // 确保 unselectedUserId 不在 selectedUserIds 中
          const filteredSelectedIds = selectedUserIds.filter(id => id !== unselectedUserId);
          
          // 获取 store 实例
          const store = useUserManagementStore.getState();
          
          // 选中用户
          store.selectAll(filteredSelectedIds);
          
          // 记录取消选中前的数量
          const countBefore = useUserManagementStore.getState().selectedUserIds.size;
          
          // 取消选中一个未选中的用户
          store.deselectUser(unselectedUserId);
          
          // 获取取消选中后的数量
          const countAfter = useUserManagementStore.getState().selectedUserIds.size;
          
          // 验证数量不变
          return countBefore === countAfter;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.8：切换选中状态正确更新计数
  // ============================================================================
  
  /**
   * 属性测试：切换选中状态计数正确性
   * 
   * 对于任意用户 ID，切换选中状态应该正确更新计数：
   * - 未选中 -> 选中：计数 +1
   * - 已选中 -> 未选中：计数 -1
   * 
   * **Validates: Requirements 6.1**
   */
  test('切换选中状态正确更新计数', () => {
    fc.assert(
      fc.property(
        uniqueUserIdsArb,
        userIdArb,
        fc.boolean(),
        (initialSelectedIds, targetUserId, shouldBeInitiallySelected) => {
          // 重置 store 状态，确保每次测试从干净状态开始
          useUserManagementStore.getState().reset();
          
          // 获取 store 实例
          const store = useUserManagementStore.getState();
          
          // 设置初始选中状态
          let initialIds = [...initialSelectedIds];
          if (shouldBeInitiallySelected && !initialIds.includes(targetUserId)) {
            initialIds.push(targetUserId);
          } else if (!shouldBeInitiallySelected) {
            initialIds = initialIds.filter(id => id !== targetUserId);
          }
          store.selectAll(initialIds);
          
          // 记录切换前的状态
          const wasSelected = useUserManagementStore.getState().selectedUserIds.has(targetUserId);
          const countBefore = useUserManagementStore.getState().selectedUserIds.size;
          
          // 切换选中状态
          store.toggleUserSelection(targetUserId);
          
          // 获取切换后的状态
          const isNowSelected = useUserManagementStore.getState().selectedUserIds.has(targetUserId);
          const countAfter = useUserManagementStore.getState().selectedUserIds.size;
          
          // 验证状态正确切换
          if (wasSelected === isNowSelected) {
            return false;
          }
          
          // 验证计数正确更新
          const expectedCountChange = wasSelected ? -1 : 1;
          return countAfter === countBefore + expectedCountChange;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 14.9：selectedUserIds 集合与 size 一致
  // ============================================================================
  
  /**
   * 属性测试：集合内容与大小一致性
   * 
   * 对于任意选择操作序列，selectedUserIds 集合的实际元素数量
   * 应该与 selectedUserIds.size 属性值一致。
   * 
   * **Validates: Requirements 6.1**
   */
  test('selectedUserIds 集合与 size 一致', () => {
    fc.assert(
      fc.property(
        uniqueUserIdsArb.chain(userIds => 
          selectionOperationSequenceArb(userIds).map(ops => ({ userIds, operations: ops }))
        ),
        ({ operations }) => {
          // 获取 store 实例并重置
          useUserManagementStore.getState().reset();
          
          // 执行所有操作
          for (const operation of operations) {
            executeOperation(operation);
            
            // 每次操作后验证一致性
            const state = useUserManagementStore.getState();
            const actualElements = [...state.selectedUserIds];
            
            if (actualElements.length !== state.selectedUserIds.size) {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });
});
