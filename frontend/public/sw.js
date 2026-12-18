/**
 * Nexus NAS Service Worker
 *
 * 策略：
 * - 静态资源（/_next/static、/icons、manifest）：cache-first（SWR 更新）
 * - 导航请求（页面）：network-first，离线回退到已缓存的页面或 /offline
 * - API 请求（/api/）：network-only（数据必须实时，失败时由页面处理错误态）
 */
const CACHE_VERSION = 'nexus-v2';
const STATIC_CACHE = `${CACHE_VERSION}-static`;
const PAGE_CACHE = `${CACHE_VERSION}-pages`;
// standalone（as-needed）与单 exe 静态导出（always 前缀）的离线页地址不同，安装时逐个尝试预缓存
const OFFLINE_URLS = ['/offline', '/zh-CN/offline/', '/en/offline/'];

const STATIC_PATTERNS = [/\/_next\/static\//, /\.(?:js|css|woff2?|png|jpg|jpeg|svg|webp|ico)$/];

self.addEventListener('install', (event) => {
  event.waitUntil(
    (async () => {
      const cache = await caches.open(PAGE_CACHE);
      await Promise.all(
        OFFLINE_URLS.map(async (url) => {
          try {
            await cache.add(new Request(url, { cache: 'reload' }));
          } catch {
            // 当前构建模式不存在的离线页地址直接跳过
          }
        })
      );
      await self.skipWaiting();
    })()
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    (async () => {
      const keys = await caches.keys();
      await Promise.all(
        keys.filter((key) => key.startsWith('nexus-') && !key.startsWith(CACHE_VERSION)).map((key) => caches.delete(key))
      );
      await self.clients.claim();
    })()
  );
});

self.addEventListener('fetch', (event) => {
  const { request } = event;

  if (request.method !== 'GET') return;

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  // API 请求走网络，不进缓存
  if (url.pathname.startsWith('/api/')) return;

  if (request.mode === 'navigate') {
    event.respondWith(handleNavigation(request));
    return;
  }

  if (STATIC_PATTERNS.some((pattern) => pattern.test(url.pathname))) {
    event.respondWith(cacheFirst(request, STATIC_CACHE));
  }
});

async function handleNavigation(request) {
  try {
    const response = await fetch(request);
    const cache = await caches.open(PAGE_CACHE);
    cache.put(request, response.clone());
    return response;
  } catch {
    const cache = await caches.open(PAGE_CACHE);
    const pathname = new URL(request.url).pathname;
    const offlineUrl = pathname.startsWith('/en/') ? '/en/offline/' : '/zh-CN/offline/';
    return (
      (await cache.match(request)) ||
      (await cache.match(offlineUrl)) ||
      (await cache.match('/offline')) ||
      new Response('离线且无缓存页面', { status: 503, headers: { 'Content-Type': 'text/plain; charset=utf-8' } })
    );
  }
}

async function cacheFirst(request, cacheName) {
  const cache = await caches.open(cacheName);
  const cached = await cache.match(request);
  if (cached) {
    // 后台刷新（stale-while-revalidate）
    fetch(request)
      .then((response) => {
        if (response && response.status === 200) cache.put(request, response);
      })
      .catch(() => {});
    return cached;
  }

  const response = await fetch(request);
  if (response && response.status === 200) {
    cache.put(request, response.clone());
  }
  return response;
}
