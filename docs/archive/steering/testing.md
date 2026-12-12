---
inclusion: fileMatch
fileMatchPattern: "**/*.test.*,**/*.spec.*,**/tests/**,**/__tests__/**"
---

# 测试规范

## 测试分层

```
┌─────────────────────────────────────┐
│           E2E Tests                 │  ← 核心流程 100% 覆盖
│         (Playwright)                │
├─────────────────────────────────────┤
│       Integration Tests             │  ← 覆盖率 70%+
│   (WebApplicationFactory + MSW)     │
├─────────────────────────────────────┤
│         Unit Tests                  │  ← 覆盖率 85%+
│    (xUnit + Vitest)                 │
└─────────────────────────────────────┘
```

## 后端测试 (.NET)

### 测试框架

```xml
<PackageReference Include="xunit" Version="2.9.0" />
<PackageReference Include="NSubstitute" Version="5.3.0" />
<PackageReference Include="FluentAssertions" Version="7.0.0" />
<PackageReference Include="Bogus" Version="35.6.0" />
```

### 单元测试示例

```csharp
public class FileServiceTests
{
    private readonly IFileService _sut;
    private readonly IFileRepository _fileRepo = Substitute.For<IFileRepository>();
    
    public FileServiceTests()
    {
        _sut = new FileService(_fileRepo, ...);
    }
    
    [Fact]
    public async Task UploadAsync_ValidFile_CreatesFileAndReturnsDto()
    {
        // Arrange
        var stream = new MemoryStream(Encoding.UTF8.GetBytes("content"));
        _fileRepo.AddAsync(Arg.Any<FileItem>()).Returns(Task.CompletedTask);
        
        // Act
        var result = await _sut.UploadAsync(stream, "test.txt", "user123");
        
        // Assert
        result.Should().NotBeNull();
        result.Name.Should().Be("test.txt");
        await _fileRepo.Received(1).AddAsync(Arg.Any<FileItem>());
    }
    
    [Theory]
    [InlineData("../../../etc/passwd")]
    [InlineData("..\\..\\windows\\system32")]
    public void ToPhysicalPath_PathTraversal_ThrowsSecurityException(string path)
    {
        Assert.Throws<SecurityException>(() => PathHelper.ToPhysicalPath(path, "user"));
    }
}
```

### 集成测试示例

```csharp
public class FileApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    
    [Fact]
    public async Task UploadFile_ValidFile_ReturnsCreated()
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("test"), "file", "test.txt");
        
        var response = await _client.PostAsync("/api/v1/files/upload", content);
        
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
```

## 前端测试 (React)

### 测试框架

```json
{
  "vitest": "^2.1.0",
  "@testing-library/react": "^16.0.0",
  "@testing-library/jest-dom": "^6.5.0",
  "msw": "^2.4.0"
}
```

### 组件测试示例

```typescript
describe('FileExplorer', () => {
  beforeEach(() => {
    vi.mocked(useFiles).mockReturnValue({
      files: mockFiles,
      isLoading: false,
      error: null,
    });
  });
  
  it('renders file list correctly', () => {
    render(<FileExplorer path="/" />);
    expect(screen.getByText('document.pdf')).toBeInTheDocument();
  });
  
  it('switches between grid and list view', async () => {
    render(<FileExplorer path="/" />);
    await userEvent.click(screen.getByRole('button', { name: /list view/i }));
    expect(screen.getByTestId('file-list')).toBeInTheDocument();
  });
});
```

### Hook 测试示例

```typescript
describe('useFiles', () => {
  it('fetches files successfully', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: mockFiles });
    
    const { result } = renderHook(() => useFiles('/'), { wrapper });
    
    await waitFor(() => expect(result.current.isSuccess).toBe(true));
    expect(result.current.data).toEqual(mockFiles);
  });
});
```

## E2E 测试 (Playwright)

```typescript
test('user can upload a file', async ({ page }) => {
  await page.goto('/files');
  
  const fileInput = page.locator('[data-testid="file-upload"] input');
  await fileInput.setInputFiles({
    name: 'test.pdf',
    mimeType: 'application/pdf',
    buffer: Buffer.from('PDF content')
  });
  
  await page.waitForSelector('[data-testid="upload-success"]');
  await expect(page.locator('[data-testid="file-list"]')).toContainText('test.pdf');
});
```

## 运行测试

```bash
# 后端
cd backend && dotnet test

# 前端单元测试
cd frontend && npm test

# E2E 测试
cd frontend && npm run test:e2e
```

详细测试策略参考：`docs/04-测试策略文档.md`
