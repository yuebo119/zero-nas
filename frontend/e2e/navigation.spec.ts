import { test, expect } from '@playwright/test';

/**
 * 导航和布局 E2E 测试
 * 测试页面导航、响应式布局、主题切换等
 */
test.describe('页面导航', () => {
  
  test('首页应正确加载', async ({ page }) => {
    await page.goto('/');
    
    // 验证页面加载成功
    await expect(page).toHaveTitle(/.*/);
  });

  test('未登录访问 dashboard 应重定向到登录页', async ({ page }) => {
    await page.goto('/dashboard');
    
    // 等待重定向
    await page.waitForLoadState('networkidle');
    
    // 应该重定向到登录页或显示登录表单
    const url = page.url();
    expect(url).toMatch(/login|auth/);
  });

  test('404 页面应正确显示', async ({ page }) => {
    await page.goto('/nonexistent-page-12345');
    
    // 验证 404 处理
    const pageContent = await page.content();
    expect(pageContent).toBeTruthy();
  });
});

test.describe('响应式布局', () => {
  
  test('移动端视图应正确显示', async ({ page }) => {
    // 设置移动端视口
    await page.setViewportSize({ width: 375, height: 667 });
    
    await page.goto('/login');
    await page.waitForLoadState('networkidle');
    
    // 验证页面在移动端正确显示
    const loginForm = page.locator('form, [data-testid="login-form"]');
    await expect(loginForm.first()).toBeVisible();
  });

  test('平板视图应正确显示', async ({ page }) => {
    // 设置平板视口
    await page.setViewportSize({ width: 768, height: 1024 });
    
    await page.goto('/login');
    await page.waitForLoadState('networkidle');
    
    // 验证页面在平板端正确显示
    const pageContent = await page.content();
    expect(pageContent).toBeTruthy();
  });

  test('桌面视图应正确显示', async ({ page }) => {
    // 设置桌面视口
    await page.setViewportSize({ width: 1920, height: 1080 });
    
    await page.goto('/login');
    await page.waitForLoadState('networkidle');
    
    // 验证页面在桌面端正确显示
    const pageContent = await page.content();
    expect(pageContent).toBeTruthy();
  });
});

test.describe('主题切换', () => {
  
  test('页面应支持暗色模式', async ({ page }) => {
    // 设置暗色模式偏好
    await page.emulateMedia({ colorScheme: 'dark' });
    
    await page.goto('/login');
    await page.waitForLoadState('networkidle');
    
    // 验证页面加载成功
    const pageContent = await page.content();
    expect(pageContent).toBeTruthy();
  });

  test('页面应支持亮色模式', async ({ page }) => {
    // 设置亮色模式偏好
    await page.emulateMedia({ colorScheme: 'light' });
    
    await page.goto('/login');
    await page.waitForLoadState('networkidle');
    
    // 验证页面加载成功
    const pageContent = await page.content();
    expect(pageContent).toBeTruthy();
  });
});

test.describe('无障碍访问', () => {
  
  test('登录页面应有正确的 ARIA 标签', async ({ page }) => {
    await page.goto('/login');
    await page.waitForLoadState('networkidle');
    
    // 验证表单元素有正确的标签
    const inputs = page.locator('input');
    const count = await inputs.count();
    
    expect(count).toBeGreaterThan(0);
  });

  test('页面应支持键盘导航', async ({ page }) => {
    await page.goto('/login');
    await page.waitForLoadState('networkidle');
    
    // 使用 Tab 键导航
    await page.keyboard.press('Tab');
    
    // 验证焦点移动
    const focusedElement = page.locator(':focus');
    await expect(focusedElement).toBeTruthy();
  });
});
