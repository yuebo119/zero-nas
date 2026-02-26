---
name: testing-strategy
description: 跨前后端测试策略最佳实践。当用户编写单元测试、集成测试、E2E 测试、设计测试架构、讨论测试覆盖率或调试测试失败时自动调用。覆盖 xUnit（后端）、Vitest（前端单元）、Playwright（E2E）三层测试体系。
---

# 测试策略最佳实践

> 测试金字塔：单元测试 (70%) → 集成测试 (20%) → E2E 测试 (10%)
> 后端：xUnit + Coverlet | 前端：Vitest | E2E：Playwright

## 1. 测试命名约定

```
被测方法_场景_预期结果
```

```csharp
// 后端 (C#)
public class UserServiceTests
{
    [Fact]
    public async Task CreateUser_有效请求_返回用户ID()
    [Fact]
    public async Task CreateUser_重复邮箱_抛出BusinessException()
    [Fact]
    public async Task GetUser_不存在的ID_返回null()
}
```

```typescript
// 前端 (TypeScript)
describe("UserForm", () => {
  it("提交有效表单_调用onSubmit并重置", async () => { });
  it("提交无效邮箱_显示错误提示", async () => { });
  it("加载中_禁用提交按钮", async () => { });
});
```

## 2. 后端测试 — xUnit

### 单元测试

```csharp
/// <summary>服务层单元测试</summary>
public class UserServiceTests
{
    private readonly Mock<IRepository<User>> _mockRepo;
    private readonly UserService _sut; // System Under Test

    public UserServiceTests()
    {
        _mockRepo = new Mock<IRepository<User>>();
        _sut = new UserService(_mockRepo.Object);
    }

    [Fact]
    public async Task CreateUser_有效请求_返回新用户ID()
    {
        // Arrange
        var request = new CreateUserRequest("张三", "zhang@test.com", "Pass1234!");
        _mockRepo.Setup(r => r.InsertAsync(It.IsAny<User>()))
            .ReturnsAsync(1001L);

        // Act
        var result = await _sut.CreateAsync(request);

        // Assert
        Assert.Equal(1001L, result);
        _mockRepo.Verify(r => r.InsertAsync(It.Is<User>(u =>
            u.Username == "张三" && u.Email == "zhang@test.com"
        )), Times.Once);
    }

    [Fact]
    public async Task CreateUser_重复邮箱_抛出BusinessException()
    {
        // Arrange
        var request = new CreateUserRequest("张三", "existing@test.com", "Pass1234!");
        _mockRepo.Setup(r => r.GetListAsync(It.IsAny<Expression<Func<User, bool>>>()))
            .ReturnsAsync([new User { Email = "existing@test.com" }]);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<BusinessException>(
            () => _sut.CreateAsync(request));
        Assert.Contains("邮箱已存在", ex.Message);
    }

    [Theory]
    [InlineData("", "邮箱不能为空")]
    [InlineData("invalid", "邮箱格式无效")]
    [InlineData("a@b", "邮箱格式无效")]
    public async Task CreateUser_无效邮箱_抛出ValidationException(string email, string expectedMsg)
    {
        var request = new CreateUserRequest("张三", email, "Pass1234!");
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _sut.CreateAsync(request));
        Assert.Contains(expectedMsg, ex.Message);
    }
}
```

### 集成测试

```csharp
/// <summary>API 集成测试</summary>
public class UserEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public UserEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.WithWebApplicationBuilder(builder =>
        {
            builder.Services.AddSingleton<ISqlSugarClient>(_ =>
                CreateTestDb());
        }).CreateClient();
    }

    [Fact]
    public async Task POST_创建用户_返回201和Location()
    {
        // Arrange
        var request = new { Username = "test", Email = "test@test.com", Password = "Pass1234!" };

        // Act
        var response = await _client.PostAsJsonAsync("/api/users", request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("id").GetInt64() > 0);
    }

    [Fact]
    public async Task GET_分页查询_返回正确的分页结构()
    {
        // Arrange — 预先创建测试数据
        await SeedTestUsers(5);

        // Act
        var response = await _client.GetFromJsonAsync<JsonElement>("/api/users?page=1&size=2");

        // Assert
        Assert.Equal(2, response.GetProperty("items").GetArrayLength());
        Assert.Equal(5, response.GetProperty("total").GetInt32());
        Assert.True(response.GetProperty("hasNext").GetBoolean());
    }

    [Fact]
    public async Task GET_未认证请求_返回401()
    {
        // 使用不带认证头的请求
        _client.DefaultRequestHeaders.Authorization = null;
        var response = await _client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task SeedTestUsers(int count)
    {
        for (var i = 1; i <= count; i++)
        {
            var req = new { Username = $"user{i}", Email = $"user{i}@test.com", Password = "Pass1234!" };
            await _client.PostAsJsonAsync("/api/users", req);
        }
    }

    private static ISqlSugarClient CreateTestDb()
    {
        var db = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"DataSource=test_{Guid.NewGuid():N}.db",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute
        });

        // 初始化表结构（与 database-design Skill 的 CodeFirst 策略一致）
        db.CodeFirst.SetStringDefaultLength(200)
            .InitTables(typeof(BaseEntity).Assembly
                .GetTypes()
                .Where(t => t.IsSubclassOf(typeof(BaseEntity)) && !t.IsAbstract)
                .ToArray());

        return db;
    }
}
```

## 3. 前端测试 — Vitest

### 组件测试

```typescript
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, it, expect, vi } from "vitest";
import { UserForm } from "./user-form";

describe("UserForm", () => {
  const mockSubmit = vi.fn();

  beforeEach(() => {
    mockSubmit.mockClear();
  });

  it("提交有效表单_调用onSubmit", async () => {
    const user = userEvent.setup();
    render(<UserForm onSubmit={mockSubmit} />);

    await user.type(screen.getByLabelText("名称"), "张三");
    await user.type(screen.getByLabelText("邮箱"), "zhang@test.com");
    await user.click(screen.getByRole("button", { name: "保存" }));

    await waitFor(() => {
      expect(mockSubmit).toHaveBeenCalledWith({
        name: "张三",
        email: "zhang@test.com",
      });
    });
  });

  it("提交无效邮箱_显示错误提示_不调用onSubmit", async () => {
    const user = userEvent.setup();
    render(<UserForm onSubmit={mockSubmit} />);

    await user.type(screen.getByLabelText("名称"), "张三");
    await user.type(screen.getByLabelText("邮箱"), "invalid");
    await user.click(screen.getByRole("button", { name: "保存" }));

    expect(await screen.findByText("邮箱格式无效")).toBeInTheDocument();
    expect(mockSubmit).not.toHaveBeenCalled();
  });

  it("提交中_显示加载状态_禁用按钮", async () => {
    mockSubmit.mockImplementation(() => new Promise(() => {})); // 永不 resolve
    const user = userEvent.setup();
    render(<UserForm onSubmit={mockSubmit} />);

    await user.type(screen.getByLabelText("名称"), "张三");
    await user.type(screen.getByLabelText("邮箱"), "zhang@test.com");
    await user.click(screen.getByRole("button", { name: "保存" }));

    expect(await screen.findByText("保存中...")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /保存/ })).toBeDisabled();
  });
});
```

### Hook 测试

```typescript
import { renderHook, act } from "@testing-library/react";
import { describe, it, expect } from "vitest";
import { useToggle } from "./use-toggle";

describe("useToggle", () => {
  it("默认值为false", () => {
    const { result } = renderHook(() => useToggle());
    expect(result.current[0]).toBe(false);
  });

  it("toggle切换值", () => {
    const { result } = renderHook(() => useToggle());
    act(() => result.current[1]());
    expect(result.current[0]).toBe(true);
    act(() => result.current[1]());
    expect(result.current[0]).toBe(false);
  });
});
```

### API Mock

```typescript
import { http, HttpResponse } from "msw";
import { setupServer } from "msw/node";

// 定义 Mock 处理器
const handlers = [
  http.get("/api/users", () => {
    return HttpResponse.json({
      items: [{ id: 1, name: "张三", email: "zhang@test.com" }],
      total: 1,
      page: 1,
      size: 20,
    });
  }),
  http.post("/api/users", async ({ request }) => {
    const body = await request.json();
    return HttpResponse.json({ id: 1001 }, { status: 201 });
  }),
];

const server = setupServer(...handlers);

beforeAll(() => server.listen());
afterEach(() => server.resetHandlers());
afterAll(() => server.close());
```

## 4. E2E 测试 — Playwright

### 页面对象模式

```typescript
// tests/e2e/pages/login.page.ts
import { type Page, type Locator } from "@playwright/test";

export class LoginPage {
  readonly page: Page;
  readonly emailInput: Locator;
  readonly passwordInput: Locator;
  readonly submitButton: Locator;
  readonly errorMessage: Locator;

  constructor(page: Page) {
    this.page = page;
    this.emailInput = page.getByLabel("邮箱");
    this.passwordInput = page.getByLabel("密码");
    this.submitButton = page.getByRole("button", { name: "登录" });
    this.errorMessage = page.getByRole("alert");
  }

  async goto() {
    await this.page.goto("/login");
  }

  async login(email: string, password: string) {
    await this.emailInput.fill(email);
    await this.passwordInput.fill(password);
    await this.submitButton.click();
  }
}
```

### E2E 测试用例

```typescript
// tests/e2e/auth.spec.ts
import { test, expect } from "@playwright/test";
import { LoginPage } from "./pages/login.page";

test.describe("认证流程", () => {
  test("有效凭据_登录成功_跳转到仪表盘", async ({ page }) => {
    const loginPage = new LoginPage(page);
    await loginPage.goto();
    await loginPage.login("admin@test.com", "Pass1234!");

    await expect(page).toHaveURL(/dashboard/);
    await expect(page.getByText("欢迎")).toBeVisible();
  });

  test("无效密码_显示错误提示", async ({ page }) => {
    const loginPage = new LoginPage(page);
    await loginPage.goto();
    await loginPage.login("admin@test.com", "wrong");

    await expect(loginPage.errorMessage).toContainText("用户名或密码错误");
    await expect(page).toHaveURL(/login/);
  });

  test("未登录_访问受保护页面_重定向到登录", async ({ page }) => {
    await page.goto("/dashboard");
    await expect(page).toHaveURL(/login/);
  });
});
```

### Playwright 配置

```typescript
// playwright.config.ts
import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "./tests/e2e",
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  workers: process.env.CI ? 1 : undefined,
  reporter: [["html"], ["json", { outputFile: "test-results.json" }]],
  use: {
    baseURL: "http://localhost:3000",
    trace: "on-first-retry",
    screenshot: "only-on-failure",
  },
  projects: [
    { name: "chromium", use: { ...devices["Desktop Chrome"] } },
    { name: "mobile", use: { ...devices["iPhone 14"] } },
  ],
  webServer: {
    command: "npm run dev",
    url: "http://localhost:3000",
    reuseExistingServer: !process.env.CI,
  },
});
```

## 5. 覆盖率要求

| 层级 | 工具 | 目标 | 指标 |
|------|------|------|------|
| 后端单元 | xUnit + Coverlet | ≥80% | 行覆盖率 |
| 前端单元 | Vitest + v8 | ≥70% | 分支覆盖率 |
| E2E | Playwright | 关键路径 100% | 场景覆盖 |

### 覆盖率命令

```bash
# 后端覆盖率
dotnet test --collect:"XPlat Code Coverage" -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=cobertura

# 前端覆盖率
npx vitest run --coverage

# E2E 测试
npx playwright test
```

## 6. 测试规则

- **Bug 修复必附回归测试** — 先写失败测试，再修复代码
- **红灯不合并** — CI 测试不通过，禁止合并 PR
- **测试独立性** — 每个测试可以独立运行，不依赖执行顺序
- **测试数据隔离** — 集成测试用独立数据库实例或事务回滚
- **避免过度 Mock** — 优先用真实依赖，仅 Mock 外部服务和不可控因素
- **E2E 测试选择性** — 只覆盖关键用户路径，避免脆弱的 UI 断言
