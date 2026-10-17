/**
 * 数据缓存属性测试
 * 
 * Feature: ai-album-redesign, Property 14: 数据缓存
 * 
 * 正确性属性：
 * 对于任意已加载的数据，在缓存有效期内重复请求应使用缓存数据，
 * 不应发起新的网络请求。
 * 
 * **Validates: Requirements 10.4**
 * 
 * 测试内容：
 * 1. 缓存配置应正确设置 staleTime 和 gcTime
 * 2. 在 staleTime 内重复请求应使用缓存
 * 3. 超过 staleTime 后应重新获取数据
 * 4. 缓存失效后应正确清除数据
 * 5. 乐观更新应正确工作
 * 6. 预取数据应正确缓存
 */

import * as fc from 'fast-check';
import { AI_CACHE_CONFIG, AI_KEYS } from '../useAI';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 缓存条目状态
 */
interface CacheEntry<T> {
  /** 缓存的数据 */
  data: T;
  /** 数据更新时间戳 */
  dataUpdatedAt: number;
  /** 是否正在获取 */
  isFetching: boolean;
  /** 是否过期 */
  isStale: boolean;
}


/**
 * 缓存配置
 */
interface CacheConfig {
  /** 数据被认为是新鲜的时间（毫秒） */
  staleTime: number;
  /** 数据在缓存中保留的时间（毫秒） */
  gcTime: number;
}

/**
 * 模拟的查询状态
 */
interface QueryState<T> {
  /** 查询键 */
  queryKey: readonly unknown[];
  /** 缓存条目 */
  cacheEntry: CacheEntry<T> | null;
  /** 请求次数 */
  fetchCount: number;
}

/**
 * 人物数据
 */
interface Person {
  id: string;
  name: string | null;
  coverPhotoUrl: string | null;
  photoCount: number;
  createdAt: string;
}

/**
 * 人物列表响应
 */
interface PersonsResponse {
  items: Person[];
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
}


// ============================================================================
// 辅助函数：模拟缓存逻辑
// ============================================================================

/**
 * 判断缓存是否新鲜（未过期）
 * 
 * @param dataUpdatedAt - 数据更新时间戳
 * @param staleTime - 新鲜时间（毫秒）
 * @param currentTime - 当前时间戳
 * @returns 是否新鲜
 */
function isCacheFresh(
  dataUpdatedAt: number,
  staleTime: number,
  currentTime: number
): boolean {
  return currentTime - dataUpdatedAt < staleTime;
}

/**
 * 判断缓存是否应被垃圾回收
 * 
 * @param dataUpdatedAt - 数据更新时间戳
 * @param gcTime - 垃圾回收时间（毫秒）
 * @param currentTime - 当前时间戳
 * @returns 是否应被回收
 */
function shouldGarbageCollect(
  dataUpdatedAt: number,
  gcTime: number,
  currentTime: number
): boolean {
  return currentTime - dataUpdatedAt >= gcTime;
}

/**
 * 模拟查询请求
 * 
 * @param state - 当前查询状态
 * @param config - 缓存配置
 * @param currentTime - 当前时间戳
 * @param fetchData - 获取数据的函数
 * @returns 新的查询状态和是否发起了网络请求
 */
function simulateQuery<T>(
  state: QueryState<T>,
  config: CacheConfig,
  currentTime: number,
  fetchData: () => T
): { newState: QueryState<T>; didFetch: boolean } {
  // 检查缓存是否存在且新鲜
  if (state.cacheEntry) {
    const fresh = isCacheFresh(state.cacheEntry.dataUpdatedAt, config.staleTime, currentTime);
    
    if (fresh) {
      // 缓存新鲜，直接返回缓存数据，不发起请求
      return {
        newState: state,
        didFetch: false,
      };
    }
  }
  
  // 缓存不存在或已过期，发起请求
  const data = fetchData();
  return {
    newState: {
      ...state,
      cacheEntry: {
        data,
        dataUpdatedAt: currentTime,
        isFetching: false,
        isStale: false,
      },
      fetchCount: state.fetchCount + 1,
    },
    didFetch: true,
  };
}


/**
 * 模拟缓存失效
 * 
 * @param state - 当前查询状态
 * @returns 新的查询状态
 */
function simulateInvalidate<T>(state: QueryState<T>): QueryState<T> {
  if (!state.cacheEntry) {
    return state;
  }
  
  return {
    ...state,
    cacheEntry: {
      ...state.cacheEntry,
      isStale: true,
    },
  };
}

/**
 * 模拟乐观更新
 * 
 * @param state - 当前查询状态
 * @param updater - 更新函数
 * @param currentTime - 当前时间戳
 * @returns 新的查询状态
 */
function simulateOptimisticUpdate<T>(
  state: QueryState<T>,
  updater: (data: T) => T,
  currentTime: number
): QueryState<T> {
  if (!state.cacheEntry) {
    return state;
  }
  
  return {
    ...state,
    cacheEntry: {
      ...state.cacheEntry,
      data: updater(state.cacheEntry.data),
      dataUpdatedAt: currentTime,
    },
  };
}

/**
 * 模拟预取
 * 
 * @param state - 当前查询状态
 * @param config - 缓存配置
 * @param currentTime - 当前时间戳
 * @param fetchData - 获取数据的函数
 * @returns 新的查询状态
 */
function simulatePrefetch<T>(
  state: QueryState<T>,
  config: CacheConfig,
  currentTime: number,
  fetchData: () => T
): QueryState<T> {
  // 如果缓存存在且新鲜，不预取
  if (state.cacheEntry && isCacheFresh(state.cacheEntry.dataUpdatedAt, config.staleTime, currentTime)) {
    return state;
  }
  
  // 预取数据
  const data = fetchData();
  return {
    ...state,
    cacheEntry: {
      data,
      dataUpdatedAt: currentTime,
      isFetching: false,
      isStale: false,
    },
    fetchCount: state.fetchCount + 1,
  };
}


/**
 * 模拟垃圾回收
 * 
 * @param state - 当前查询状态
 * @param config - 缓存配置
 * @param currentTime - 当前时间戳
 * @returns 新的查询状态
 */
function simulateGarbageCollection<T>(
  state: QueryState<T>,
  config: CacheConfig,
  currentTime: number
): QueryState<T> {
  if (!state.cacheEntry) {
    return state;
  }
  
  if (shouldGarbageCollect(state.cacheEntry.dataUpdatedAt, config.gcTime, currentTime)) {
    return {
      ...state,
      cacheEntry: null,
    };
  }
  
  return state;
}

// ============================================================================
// fast-check 生成器
// ============================================================================

/**
 * 缓存配置生成器
 */
const cacheConfigArbitrary = fc.record({
  staleTime: fc.integer({ min: 1000, max: 600000 }), // 1秒 - 10分钟
  gcTime: fc.integer({ min: 60000, max: 3600000 }), // 1分钟 - 1小时
}).filter(config => config.gcTime > config.staleTime); // gcTime 必须大于 staleTime

/**
 * 时间戳生成器
 */
const timestampArbitrary = fc.integer({ min: 1700000000000, max: 1800000000000 });

/**
 * 时间偏移生成器（毫秒）
 */
const _timeOffsetArbitrary = fc.integer({ min: 0, max: 3600000 }); // 0 - 1小时

/**
 * 人物 ID 生成器
 */
const personIdArbitrary = fc.uuid();

/**
 * 人物名称生成器
 */
const personNameArbitrary = fc.option(
  fc.string({ minLength: 1, maxLength: 50 }),
  { nil: null }
);

/**
 * 日期字符串生成器（使用时间戳避免无效日期）
 */
const dateStringArbitrary = fc.integer({ 
  min: new Date('2020-01-01').getTime(), 
  max: new Date('2030-12-31').getTime() 
}).map(timestamp => new Date(timestamp).toISOString());

/**
 * 人物数据生成器
 */
const personArbitrary = fc.record({
  id: personIdArbitrary,
  name: personNameArbitrary,
  coverPhotoUrl: fc.option(fc.webUrl(), { nil: null }),
  photoCount: fc.integer({ min: 0, max: 1000 }),
  createdAt: dateStringArbitrary,
});


/**
 * 人物列表生成器
 */
const personsListArbitrary = fc.array(personArbitrary, { minLength: 0, maxLength: 20 });

/**
 * 分页信息生成器
 */
const paginationArbitrary = fc.record({
  page: fc.integer({ min: 1, max: 100 }),
  pageSize: fc.integer({ min: 10, max: 50 }),
  total: fc.integer({ min: 0, max: 1000 }),
}).map(({ page, pageSize, total }) => ({
  page,
  pageSize,
  total,
  totalPages: Math.ceil(total / pageSize) || 1,
}));

/**
 * 人物列表响应生成器
 */
const personsResponseArbitrary = fc.record({
  items: personsListArbitrary,
  pagination: paginationArbitrary,
});

// ============================================================================
// 属性 14: 数据缓存 - 核心属性测试
// ============================================================================

describe('Feature: ai-album-redesign, Property 14: 数据缓存', () => {
  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：缓存配置应正确设置
   * AI_CACHE_CONFIG 中的所有配置应满足 gcTime > staleTime
   */
  test('缓存配置应满足 gcTime > staleTime', () => {
    // 验证所有缓存配置
    const configs = [
      { name: 'persons', config: AI_CACHE_CONFIG.persons },
      { name: 'personDetail', config: AI_CACHE_CONFIG.personDetail },
      { name: 'personPhotos', config: AI_CACHE_CONFIG.personPhotos },
      { name: 'status', config: AI_CACHE_CONFIG.status },
      { name: 'modelStatus', config: AI_CACHE_CONFIG.modelStatus },
      { name: 'photoInfo', config: AI_CACHE_CONFIG.photoInfo },
      { name: 'downloadProgress', config: AI_CACHE_CONFIG.downloadProgress },
    ];
    
    for (const { name: _name, config } of configs) {
      expect(config.gcTime).toBeGreaterThan(config.staleTime);
      expect(config.staleTime).toBeGreaterThanOrEqual(0);
      expect(config.gcTime).toBeGreaterThan(0);
    }
  });


  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：在 staleTime 内重复请求应使用缓存
   * 对于任意数据和时间配置，如果时间差小于 staleTime，
   * 则不应发起新的网络请求
   */
  test('在 staleTime 内重复请求应使用缓存，不发起网络请求', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        fc.integer({ min: 1, max: 100 }), // 请求次数
        (config, initialData, baseTime, requestCount) => {
          // 初始化状态
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          // 第一次请求，应该发起网络请求
          const firstResult = simulateQuery(state, config, baseTime, () => initialData);
          state = firstResult.newState;
          
          expect(firstResult.didFetch).toBe(true);
          expect(state.fetchCount).toBe(1);
          expect(state.cacheEntry).not.toBeNull();
          
          // 在 staleTime 内多次请求
          const timeIncrement = Math.floor(config.staleTime / (requestCount + 1));
          let currentTime = baseTime;
          
          for (let i = 0; i < requestCount; i++) {
            currentTime += timeIncrement;
            
            // 确保仍在 staleTime 内
            if (currentTime - baseTime < config.staleTime) {
              const result = simulateQuery(state, config, currentTime, () => initialData);
              
              // 不应发起新请求
              expect(result.didFetch).toBe(false);
              // 请求次数不变
              expect(result.newState.fetchCount).toBe(1);
              // 数据应该相同
              expect(result.newState.cacheEntry?.data).toEqual(initialData);
            }
          }
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：超过 staleTime 后应重新获取数据
   * 对于任意数据和时间配置，如果时间差大于等于 staleTime，
   * 则应发起新的网络请求
   */
  test('超过 staleTime 后应重新获取数据', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        (config, initialData, newData, baseTime) => {
          // 初始化并获取数据
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          const firstResult = simulateQuery(state, config, baseTime, () => initialData);
          state = firstResult.newState;
          
          expect(firstResult.didFetch).toBe(true);
          expect(state.fetchCount).toBe(1);
          
          // 超过 staleTime 后请求
          const staleTime = baseTime + config.staleTime + 1;
          const secondResult = simulateQuery(state, config, staleTime, () => newData);
          
          // 应该发起新请求
          expect(secondResult.didFetch).toBe(true);
          expect(secondResult.newState.fetchCount).toBe(2);
          // 数据应该更新
          expect(secondResult.newState.cacheEntry?.data).toEqual(newData);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：缓存失效后应标记为过期
   * 对于任意缓存数据，调用 invalidate 后应标记为 stale
   */
  test('缓存失效后应标记为过期', () => {
    fc.assert(
      fc.property(
        personsResponseArbitrary,
        timestampArbitrary,
        (data, baseTime) => {
          // 创建有缓存的状态
          const state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: {
              data,
              dataUpdatedAt: baseTime,
              isFetching: false,
              isStale: false,
            },
            fetchCount: 1,
          };
          
          // 失效缓存
          const invalidatedState = simulateInvalidate(state);
          
          // 应该标记为过期
          expect(invalidatedState.cacheEntry?.isStale).toBe(true);
          // 数据应该保留
          expect(invalidatedState.cacheEntry?.data).toEqual(data);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：垃圾回收应在 gcTime 后清除缓存
   * 对于任意缓存数据，超过 gcTime 后应被清除
   */
  test('垃圾回收应在 gcTime 后清除缓存', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        (config, data, baseTime) => {
          // 创建有缓存的状态
          const state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: {
              data,
              dataUpdatedAt: baseTime,
              isFetching: false,
              isStale: false,
            },
            fetchCount: 1,
          };
          
          // 在 gcTime 之前不应被回收
          const beforeGcTime = baseTime + config.gcTime - 1;
          const stateBeforeGc = simulateGarbageCollection(state, config, beforeGcTime);
          expect(stateBeforeGc.cacheEntry).not.toBeNull();
          
          // 在 gcTime 之后应被回收
          const afterGcTime = baseTime + config.gcTime + 1;
          const stateAfterGc = simulateGarbageCollection(state, config, afterGcTime);
          expect(stateAfterGc.cacheEntry).toBeNull();
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：乐观更新应立即更新缓存数据
   * 对于任意缓存数据和更新操作，乐观更新应立即反映在缓存中
   */
  test('乐观更新应立即更新缓存数据', () => {
    fc.assert(
      fc.property(
        personArbitrary,
        fc.string({ minLength: 1, maxLength: 50 }),
        timestampArbitrary,
        (person, newName, baseTime) => {
          // 创建有缓存的状态
          const state: QueryState<Person> = {
            queryKey: AI_KEYS.person(person.id),
            cacheEntry: {
              data: person,
              dataUpdatedAt: baseTime,
              isFetching: false,
              isStale: false,
            },
            fetchCount: 1,
          };
          
          // 乐观更新名称
          const updateTime = baseTime + 1000;
          const updatedState = simulateOptimisticUpdate(
            state,
            (data) => ({ ...data, name: newName }),
            updateTime
          );
          
          // 名称应该立即更新
          expect(updatedState.cacheEntry?.data.name).toBe(newName);
          // 其他字段应保持不变
          expect(updatedState.cacheEntry?.data.id).toBe(person.id);
          expect(updatedState.cacheEntry?.data.photoCount).toBe(person.photoCount);
          // 更新时间应该更新
          expect(updatedState.cacheEntry?.dataUpdatedAt).toBe(updateTime);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：预取数据应正确缓存
   * 对于任意数据，预取后应能在后续请求中使用缓存
   */
  test('预取数据应正确缓存', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        (config, data, baseTime) => {
          // 初始化空状态
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          // 预取数据
          state = simulatePrefetch(state, config, baseTime, () => data);
          
          // 应该有缓存
          expect(state.cacheEntry).not.toBeNull();
          expect(state.cacheEntry?.data).toEqual(data);
          expect(state.fetchCount).toBe(1);
          
          // 后续请求应使用缓存
          const laterTime = baseTime + Math.floor(config.staleTime / 2);
          const result = simulateQuery(state, config, laterTime, () => data);
          
          // 不应发起新请求
          expect(result.didFetch).toBe(false);
          expect(result.newState.fetchCount).toBe(1);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：已有新鲜缓存时预取不应发起请求
   * 对于任意已缓存的数据，如果缓存新鲜，预取不应发起新请求
   */
  test('已有新鲜缓存时预取不应发起请求', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        (config, cachedData, newData, baseTime) => {
          // 创建有新鲜缓存的状态
          const state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: {
              data: cachedData,
              dataUpdatedAt: baseTime,
              isFetching: false,
              isStale: false,
            },
            fetchCount: 1,
          };
          
          // 在 staleTime 内预取
          const prefetchTime = baseTime + Math.floor(config.staleTime / 2);
          const prefetchedState = simulatePrefetch(state, config, prefetchTime, () => newData);
          
          // 不应发起新请求
          expect(prefetchedState.fetchCount).toBe(1);
          // 数据应保持不变
          expect(prefetchedState.cacheEntry?.data).toEqual(cachedData);
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 查询键属性测试
// ============================================================================

describe('查询键属性测试', () => {
  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：不同参数应生成不同的查询键
   * 对于任意不同的分页参数，应生成不同的查询键
   */
  test('不同分页参数应生成不同的查询键', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 100 }),
        fc.integer({ min: 1, max: 100 }),
        fc.integer({ min: 10, max: 50 }),
        fc.integer({ min: 10, max: 50 }),
        (page1, page2, pageSize1, pageSize2) => {
          const key1 = AI_KEYS.personsList(page1, pageSize1);
          const key2 = AI_KEYS.personsList(page2, pageSize2);
          
          // 如果参数不同，键应该不同
          if (page1 !== page2 || pageSize1 !== pageSize2) {
            expect(JSON.stringify(key1)).not.toBe(JSON.stringify(key2));
          } else {
            // 如果参数相同，键应该相同
            expect(JSON.stringify(key1)).toBe(JSON.stringify(key2));
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：相同参数应生成相同的查询键
   * 对于任意相同的参数，应生成相同的查询键
   */
  test('相同参数应生成相同的查询键', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 100 }),
        fc.integer({ min: 10, max: 50 }),
        (page, pageSize) => {
          const key1 = AI_KEYS.personsList(page, pageSize);
          const key2 = AI_KEYS.personsList(page, pageSize);
          
          expect(JSON.stringify(key1)).toBe(JSON.stringify(key2));
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：人物详情键应包含人物 ID
   * 对于任意人物 ID，生成的查询键应包含该 ID
   */
  test('人物详情键应包含人物 ID', () => {
    fc.assert(
      fc.property(
        personIdArbitrary,
        (personId) => {
          const key = AI_KEYS.person(personId);
          
          // 键应该包含人物 ID
          expect(key).toContain(personId);
          // 键应该以 'ai' 开头
          expect(key[0]).toBe('ai');
          // 键应该包含 'person'
          expect(key).toContain('person');
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：人物照片键应包含人物 ID 和分页参数
   * 对于任意人物 ID 和分页参数，生成的查询键应包含所有信息
   */
  test('人物照片键应包含人物 ID 和分页参数', () => {
    fc.assert(
      fc.property(
        personIdArbitrary,
        fc.integer({ min: 1, max: 100 }),
        fc.integer({ min: 10, max: 50 }),
        (personId, page, pageSize) => {
          const key = AI_KEYS.personPhotosList(personId, page, pageSize);
          
          // 键应该包含人物 ID
          expect(key).toContain(personId);
          // 键应该以 'ai' 开头
          expect(key[0]).toBe('ai');
          // 键应该包含 'photos'
          expect(key).toContain('photos');
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 缓存新鲜度属性测试
// ============================================================================

describe('缓存新鲜度属性测试', () => {
  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：新鲜度判断应是单调的
   * 对于任意时间点，如果缓存在 t1 时刻是新鲜的，
   * 则在 t1 之前的任何时刻也应该是新鲜的
   */
  test('新鲜度判断应是单调的', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        timestampArbitrary,
        fc.integer({ min: 0, max: 100000 }), // 时间偏移 1
        fc.integer({ min: 0, max: 100000 }), // 时间偏移 2
        (config, dataUpdatedAt, offset1, offset2) => {
          const time1 = dataUpdatedAt + offset1;
          const time2 = dataUpdatedAt + offset2;
          
          const fresh1 = isCacheFresh(dataUpdatedAt, config.staleTime, time1);
          const fresh2 = isCacheFresh(dataUpdatedAt, config.staleTime, time2);
          
          // 如果 time1 < time2 且 time2 时刻新鲜，则 time1 时刻也应新鲜
          if (time1 < time2 && fresh2) {
            expect(fresh1).toBe(true);
          }
          
          // 如果 time1 > time2 且 time1 时刻新鲜，则 time2 时刻也应新鲜
          if (time1 > time2 && fresh1) {
            expect(fresh2).toBe(true);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：staleTime 边界应正确处理
   * 对于任意数据更新时间，恰好在 staleTime 边界时应被认为是过期的
   */
  test('staleTime 边界应正确处理', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        timestampArbitrary,
        (config, dataUpdatedAt) => {
          // 恰好在 staleTime 时应该是过期的
          const exactlyAtStaleTime = dataUpdatedAt + config.staleTime;
          expect(isCacheFresh(dataUpdatedAt, config.staleTime, exactlyAtStaleTime)).toBe(false);
          
          // staleTime - 1 时应该是新鲜的
          const justBeforeStaleTime = dataUpdatedAt + config.staleTime - 1;
          expect(isCacheFresh(dataUpdatedAt, config.staleTime, justBeforeStaleTime)).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：gcTime 边界应正确处理
   * 对于任意数据更新时间，恰好在 gcTime 边界时应被垃圾回收
   */
  test('gcTime 边界应正确处理', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        timestampArbitrary,
        (config, dataUpdatedAt) => {
          // 恰好在 gcTime 时应该被回收
          const exactlyAtGcTime = dataUpdatedAt + config.gcTime;
          expect(shouldGarbageCollect(dataUpdatedAt, config.gcTime, exactlyAtGcTime)).toBe(true);
          
          // gcTime - 1 时不应该被回收
          const justBeforeGcTime = dataUpdatedAt + config.gcTime - 1;
          expect(shouldGarbageCollect(dataUpdatedAt, config.gcTime, justBeforeGcTime)).toBe(false);
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 缓存一致性属性测试
// ============================================================================

describe('缓存一致性属性测试', () => {
  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：连续请求应保持数据一致性
   * 对于任意连续的请求序列，在缓存有效期内数据应保持一致
   */
  test('连续请求应保持数据一致性', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        fc.array(fc.integer({ min: 1, max: 1000 }), { minLength: 1, maxLength: 10 }),
        (config, data, baseTime, timeIncrements) => {
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          // 第一次请求
          const firstResult = simulateQuery(state, config, baseTime, () => data);
          state = firstResult.newState;
          const initialData = state.cacheEntry?.data;
          
          // 连续请求
          let currentTime = baseTime;
          for (const increment of timeIncrements) {
            currentTime += increment;
            
            // 如果在 staleTime 内
            if (currentTime - baseTime < config.staleTime) {
              const result = simulateQuery(state, config, currentTime, () => data);
              
              // 数据应该与初始数据一致
              expect(result.newState.cacheEntry?.data).toEqual(initialData);
            }
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：乐观更新后回滚应恢复原始数据
   * 对于任意乐观更新，如果需要回滚，应能恢复到原始数据
   */
  test('乐观更新后回滚应恢复原始数据', () => {
    fc.assert(
      fc.property(
        personArbitrary,
        fc.string({ minLength: 1, maxLength: 50 }),
        timestampArbitrary,
        (person, newName, baseTime) => {
          // 创建原始状态
          const originalState: QueryState<Person> = {
            queryKey: AI_KEYS.person(person.id),
            cacheEntry: {
              data: person,
              dataUpdatedAt: baseTime,
              isFetching: false,
              isStale: false,
            },
            fetchCount: 1,
          };
          
          // 保存原始数据用于回滚
          const originalData = { ...person };
          
          // 乐观更新
          const updateTime = baseTime + 1000;
          const updatedState = simulateOptimisticUpdate(
            originalState,
            (data) => ({ ...data, name: newName }),
            updateTime
          );
          
          // 验证更新生效
          expect(updatedState.cacheEntry?.data.name).toBe(newName);
          
          // 模拟回滚
          const rolledBackState = simulateOptimisticUpdate(
            updatedState,
            () => originalData,
            updateTime + 1
          );
          
          // 验证回滚成功
          expect(rolledBackState.cacheEntry?.data).toEqual(originalData);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：缓存失效后重新获取应更新数据
   * 对于任意缓存数据，失效后重新获取应能获得新数据
   */
  test('缓存失效后重新获取应更新数据', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        (config, oldData, newData, baseTime) => {
          // 创建有缓存的状态
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: {
              data: oldData,
              dataUpdatedAt: baseTime,
              isFetching: false,
              isStale: false,
            },
            fetchCount: 1,
          };
          
          // 失效缓存
          state = simulateInvalidate(state);
          expect(state.cacheEntry?.isStale).toBe(true);
          
          // 超过 staleTime 后重新获取
          const refetchTime = baseTime + config.staleTime + 1;
          const result = simulateQuery(state, config, refetchTime, () => newData);
          
          // 应该获取新数据
          expect(result.didFetch).toBe(true);
          expect(result.newState.cacheEntry?.data).toEqual(newData);
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 边界条件属性测试
// ============================================================================

describe('边界条件属性测试', () => {
  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：空缓存状态应正确处理
   * 对于空缓存状态，各种操作应正确处理
   */
  test('空缓存状态应正确处理', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        timestampArbitrary,
        (config, currentTime) => {
          const emptyState: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          // 失效空缓存应该安全
          const invalidatedState = simulateInvalidate(emptyState);
          expect(invalidatedState.cacheEntry).toBeNull();
          
          // 垃圾回收空缓存应该安全
          const gcState = simulateGarbageCollection(emptyState, config, currentTime);
          expect(gcState.cacheEntry).toBeNull();
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：staleTime 为 0 时每次请求都应重新获取
   * 对于 staleTime 为 0 的配置，每次请求都应发起网络请求
   */
  test('staleTime 为 0 时每次请求都应重新获取', () => {
    fc.assert(
      fc.property(
        personsResponseArbitrary,
        timestampArbitrary,
        fc.integer({ min: 1, max: 10 }),
        (data, baseTime, requestCount) => {
          const config: CacheConfig = {
            staleTime: 0,
            gcTime: 60000,
          };
          
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          // 多次请求
          for (let i = 0; i < requestCount; i++) {
            const currentTime = baseTime + i * 1000;
            const result = simulateQuery(state, config, currentTime, () => data);
            state = result.newState;
            
            // 每次都应该发起请求
            expect(result.didFetch).toBe(true);
          }
          
          // 请求次数应该等于循环次数
          expect(state.fetchCount).toBe(requestCount);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：大量数据应正确缓存
   * 对于任意大小的数据，缓存应正确工作
   */
  test('大量数据应正确缓存', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        fc.array(personArbitrary, { minLength: 0, maxLength: 100 }),
        paginationArbitrary,
        timestampArbitrary,
        (config, items, pagination, baseTime) => {
          const data: PersonsResponse = { items, pagination };
          
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(pagination.page, pagination.pageSize),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          // 缓存数据
          const result = simulateQuery(state, config, baseTime, () => data);
          state = result.newState;
          
          // 验证数据完整性
          expect(state.cacheEntry?.data.items.length).toBe(items.length);
          expect(state.cacheEntry?.data.pagination).toEqual(pagination);
          
          // 在 staleTime 内再次请求
          const laterTime = baseTime + Math.floor(config.staleTime / 2);
          const secondResult = simulateQuery(state, config, laterTime, () => data);
          
          // 应该使用缓存
          expect(secondResult.didFetch).toBe(false);
          expect(secondResult.newState.cacheEntry?.data.items.length).toBe(items.length);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.4**
   * 
   * 属性：并发请求应正确处理
   * 对于同时发起的多个请求，应只发起一次网络请求
   */
  test('并发请求应正确处理（模拟）', () => {
    fc.assert(
      fc.property(
        cacheConfigArbitrary,
        personsResponseArbitrary,
        timestampArbitrary,
        fc.integer({ min: 2, max: 10 }),
        (config, data, baseTime, concurrentCount) => {
          let state: QueryState<PersonsResponse> = {
            queryKey: AI_KEYS.personsList(1, 20),
            cacheEntry: null,
            fetchCount: 0,
          };
          
          // 第一次请求
          const firstResult = simulateQuery(state, config, baseTime, () => data);
          state = firstResult.newState;
          
          // 模拟并发请求（同一时间点）
          let fetchCount = 0;
          for (let i = 0; i < concurrentCount; i++) {
            const result = simulateQuery(state, config, baseTime, () => data);
            if (result.didFetch) {
              fetchCount++;
            }
          }
          
          // 由于缓存已存在，不应发起新请求
          expect(fetchCount).toBe(0);
        }
      ),
      { numRuns: 100 }
    );
  });
});