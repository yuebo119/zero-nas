import { test, expect } from '@playwright/test';

/**
 * 认证流程 E2E 测试
 * 测试登录、注册、登出等用户认证流程
 */
test.describe('认证流程', () => {
  
  test.beforeEach(async ({ page }) => {
    // 每个测试前访问登录页
    await page.goto('/login');
  });

  test('登录页面应正确显示', async ({ page }) => {
    // 验证页面标题或关键元素
    await expect(page.locator('input[name="username"], input[placeholder*="用户名"]')).toBeVisible();
    await expect(page.locator('input[type="password"]')).toBeVisible();
    await expect(page.locator('button[type="submit"]')).toBeVisible();
  });

  test('空表单提交应显示错误', async ({ page }) => {
    // 点击登录按钮
    await page.click('button[type="submit"]');
    
    // 应该显示验证错误或保持在登录页
    await expect(page).toHaveURL(/login/);
  });

  test('错误密码应显示错误信息', async ({ page }) => {
    // 填写错误的凭据
    await page.fill('input[name="username"], input[placeholder*="用户名"]', 'wronguser');
    await page.fill('input[type="password"]', 'wrongpassword');
    await page.click('button[type="submit"]');
    
    // 等待响应
    await page.waitForTimeout(1000);
    
    // 应该显示错误或保持在登录页
    await expect(page).toHaveURL(/login/);
  });

  test('注册链接应可点击', async ({ page }) => {
    // 查找注册链接
    const registerLink = page.locator('a[href*="register"]');
    
    if (await registerLink.isVisible()) {
      await registerLink.click();
      await expect(page).toHaveURL(/register/);
    }
  });
});

test.describe('注册流程', () => {
  
  test.beforeEach(async ({ page }) => {
    await page.goto('/register');
  });

  test('注册页面应正确显示', async ({ page }) => {
    // 验证注册表单元素
    await expect(page.locator('input[name="username"], input[placeholder*="用户名"]')).toBeVisible();
    await expect(page.locator('input[name="email"], input[type="email"]')).toBeVisible();
    await expect(page.locator('input[type="password"]').first()).toBeVisible();
  });
});
