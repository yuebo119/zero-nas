using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// AI 助手（知识库问答）服务测试：
/// 锁定配置密钥不泄露、只检索当前用户自己的文件、有命中时带引用调用模型、
/// 无命中/未配置/上游失败的分支语义。
/// </summary>
public class AiAssistantServiceTests : IDisposable
{
    private const string BaseUrl = "http://localhost:11434/v1";
    private const string Model = "qwen2.5:7b";
    private const string ApiKey = "sk-secret-12345678";

    private readonly ISettingsService _settingsService;
    private readonly IFullTextSearchService _fullTextSearchService;
    private readonly IFileRepository _fileRepository;
    private readonly ILlmClient _llmClient;
    private readonly string _tempFile;

    public AiAssistantServiceTests()
    {
        _tempFile = Path.Combine(Path.GetTempPath(), $"nexus-assistant-{Guid.NewGuid():N}.txt");
        File.WriteAllText(_tempFile, "年度预算报告正文：总预算十万元，用于设备采购。");

        _settingsService = Substitute.For<ISettingsService>();
        ConfigureSettings(enabled: true, baseUrl: BaseUrl, model: Model, apiKey: ApiKey);

        _fullTextSearchService = Substitute.For<IFullTextSearchService>();
        _fullTextSearchService.IndexedDocumentCount.Returns(12);

        _fileRepository = Substitute.For<IFileRepository>();
        _llmClient = Substitute.For<ILlmClient>();
    }

    public void Dispose()
    {
        try { File.Delete(_tempFile); } catch { /* 清理失败不影响结论 */ }
    }

    private void ConfigureSettings(bool enabled, string baseUrl, string model, string apiKey)
    {
        _settingsService.GetSettingAsync(SystemSettingKeys.AiAssistantEnabled, false).Returns(enabled);
        _settingsService.GetSettingAsync(SystemSettingKeys.AiAssistantBaseUrl, string.Empty).Returns(baseUrl);
        _settingsService.GetSettingAsync(SystemSettingKeys.AiAssistantModel, string.Empty).Returns(model);
        _settingsService.GetSettingAsync(SystemSettingKeys.AiAssistantApiKey, string.Empty).Returns(apiKey);
    }

    private AiAssistantService CreateService() => new(
        _settingsService,
        _fullTextSearchService,
        _fileRepository,
        _llmClient,
        NullLogger<AiAssistantService>.Instance);

    private FileItem CreateFile(string ownerId = "user-1", string? physicalPath = null, string name = "预算.txt") => new()
    {
        Id = Guid.NewGuid().ToString(),
        Name = name,
        Path = "/" + name,
        PhysicalPath = physicalPath ?? _tempFile,
        MimeType = "text/plain",
        IsDirectory = false,
        IsDeleted = false,
        OwnerId = ownerId,
        Size = 1024,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    [Fact]
    public async Task GetConfig_只返回密钥掩码_不暴露明文()
    {
        var service = CreateService();

        var config = await service.GetConfigAsync();

        config.ApiKeyConfigured.Should().BeTrue();
        config.ApiKeyMasked.Should().Be("••••5678");
        config.ApiKeyMasked.Should().NotContain("secret");
        config.Model.Should().Be(Model);
    }

    [Fact]
    public async Task UpdateConfig_ApiKey为null保持原值_空串清除()
    {
        var service = CreateService();

        await service.UpdateConfigAsync(new UpdateAiAssistantConfigRequest { Model = "other-model" });
        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.AiAssistantApiKey, ApiKey);
        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.AiAssistantModel, "other-model");

        await service.UpdateConfigAsync(new UpdateAiAssistantConfigRequest { ApiKey = "" });
        await _settingsService.Received(1).SetSettingAsync(SystemSettingKeys.AiAssistantApiKey, "");
    }

    [Fact]
    public async Task UpdateConfig_启用但缺少地址或模型时应拒绝()
    {
        ConfigureSettings(false, "", "", "");
        var service = CreateService();

        var act = async () => await service.UpdateConfigAsync(new UpdateAiAssistantConfigRequest { Enabled = true });

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UpdateConfig_拒绝非http协议地址()
    {
        var service = CreateService();

        var act = async () => await service.UpdateConfigAsync(new UpdateAiAssistantConfigRequest
        {
            BaseUrl = "file:///etc/passwd"
        });

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Ask_未配置时抛出NotConfigured()
    {
        ConfigureSettings(false, "", "", "");
        var service = CreateService();

        var act = async () => await service.AskAsync("user-1", new AskAiRequest { Question = "预算多少？" });

        await act.Should().ThrowAsync<AiAssistantNotConfiguredException>();
    }

    [Fact]
    public async Task Ask_命中文档_带引用调用模型并返回来源()
    {
        var file = CreateFile();
        _fullTextSearchService.Search("user-1", "预算多少？", 4)
            .Returns([new FullTextSearchHit(file.Id, file.Name, 2.5f)]);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([file]);
        _fileRepository.GetOcrTextsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>());
        _llmClient.ChatAsync(Arg.Any<LlmChatRequest>(), Arg.Any<CancellationToken>())
            .Returns("总预算十万元 [1]");
        var service = CreateService();

        var result = await service.AskAsync("user-1", new AskAiRequest { Question = "预算多少？" });

        result.UsedLlm.Should().BeTrue();
        result.Answer.Should().Be("总预算十万元 [1]");
        result.Model.Should().Be(Model);
        result.Sources.Should().HaveCount(1);
        result.Sources[0].FileId.Should().Be(file.Id);
        result.Sources[0].FileName.Should().Be("预算.txt");
        result.Sources[0].Snippet.Should().Contain("年度预算报告");

        await _llmClient.Received(1).ChatAsync(
            Arg.Is<LlmChatRequest>(r =>
                r.BaseUrl == BaseUrl
                && r.Model == Model
                && r.ApiKey == ApiKey
                && r.SystemPrompt.Contains("资料")
                && r.UserPrompt.Contains("年度预算报告正文")
                && r.UserPrompt.Contains("预算多少")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ask_命中他人文件不进入来源且不调用模型()
    {
        var otherUsersFile = CreateFile(ownerId: "other-user");
        _fullTextSearchService.Search("user-1", Arg.Any<string>(), Arg.Any<int>())
            .Returns([new FullTextSearchHit(otherUsersFile.Id, otherUsersFile.Name, 1.0f)]);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([otherUsersFile]);
        _fileRepository.GetOcrTextsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>());
        var service = CreateService();

        var result = await service.AskAsync("user-1", new AskAiRequest { Question = "机密内容？" });

        result.UsedLlm.Should().BeFalse();
        result.Sources.Should().BeEmpty();
        await _llmClient.DidNotReceiveWithAnyArgs().ChatAsync(default!, default);
    }

    [Fact]
    public async Task Ask_无检索命中_返回提示且不调用模型()
    {
        _fullTextSearchService.Search("user-1", Arg.Any<string>(), Arg.Any<int>()).Returns([]);
        var service = CreateService();

        var result = await service.AskAsync("user-1", new AskAiRequest { Question = "不存在的内容" });

        result.UsedLlm.Should().BeFalse();
        result.Answer.Should().Contain("没有在你的文件中找到");
        result.Sources.Should().BeEmpty();
        await _llmClient.DidNotReceiveWithAnyArgs().ChatAsync(default!, default);
    }

    [Fact]
    public async Task Ask_图片OCR文字可作为上下文()
    {
        var imageFile = CreateFile(name: "照片.png", physicalPath: Path.Combine(Path.GetTempPath(), "not-used.png"));
        imageFile.MimeType = "image/png";
        _fullTextSearchService.Search("user-1", Arg.Any<string>(), Arg.Any<int>())
            .Returns([new FullTextSearchHit(imageFile.Id, imageFile.Name, 1.5f)]);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([imageFile]);
        _fileRepository.GetOcrTextsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string> { [imageFile.Id] = "图中文字：设备保修三年" });
        _llmClient.ChatAsync(Arg.Any<LlmChatRequest>(), Arg.Any<CancellationToken>())
            .Returns("保修三年 [1]");
        var service = CreateService();

        var result = await service.AskAsync("user-1", new AskAiRequest { Question = "保修多久？" });

        result.UsedLlm.Should().BeTrue();
        result.Sources[0].Snippet.Should().Contain("保修三年");
        await _llmClient.Received(1).ChatAsync(
            Arg.Is<LlmChatRequest>(r => r.UserPrompt.Contains("图中文字：设备保修三年")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ask_模型调用失败时包装为上游异常()
    {
        var file = CreateFile();
        _fullTextSearchService.Search("user-1", Arg.Any<string>(), Arg.Any<int>())
            .Returns([new FullTextSearchHit(file.Id, file.Name, 2.0f)]);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([file]);
        _fileRepository.GetOcrTextsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>());
        _llmClient.ChatAsync(Arg.Any<LlmChatRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new HttpRequestException("connection refused")));
        var service = CreateService();

        var act = async () => await service.AskAsync("user-1", new AskAiRequest { Question = "预算？" });

        await act.Should().ThrowAsync<AiAssistantUpstreamException>();
    }

    [Fact]
    public async Task TestConnection_成功与失败分别返回结果()
    {
        _llmClient.ChatAsync(Arg.Any<LlmChatRequest>(), Arg.Any<CancellationToken>()).Returns("OK");
        var service = CreateService();

        var ok = await service.TestConnectionAsync();
        ok.Success.Should().BeTrue();
        ok.Message.Should().Contain("OK");

        _llmClient.ChatAsync(Arg.Any<LlmChatRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new AiAssistantUpstreamException("401 Unauthorized")));
        var failed = await service.TestConnectionAsync();
        failed.Success.Should().BeFalse();
        failed.Message.Should().Contain("401");
    }

    [Fact]
    public async Task GetStatus_反映配置与索引文档数()
    {
        var service = CreateService();

        var status = await service.GetStatusAsync();

        status.Configured.Should().BeTrue();
        status.Enabled.Should().BeTrue();
        status.Model.Should().Be(Model);
        status.IndexedDocuments.Should().Be(12);
    }

    [Fact]
    public async Task Ask_携带历史消息时传给模型_并过滤非法角色与空内容()
    {
        var file = CreateFile();
        _fullTextSearchService.Search("user-1", Arg.Any<string>(), Arg.Any<int>())
            .Returns([new FullTextSearchHit(file.Id, file.Name, 2.0f)]);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([file]);
        _fileRepository.GetOcrTextsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>());
        _llmClient.ChatAsync(Arg.Any<LlmChatRequest>(), Arg.Any<CancellationToken>()).Returns("追问的回答 [1]");
        var service = CreateService();

        await service.AskAsync("user-1", new AskAiRequest
        {
            Question = "那第二项呢？",
            History =
            [
                new AskAiMessage { Role = "user", Content = "预算里有哪些项目？" },
                new AskAiMessage { Role = "assistant", Content = "有设备采购和差旅两项 [1]" },
                new AskAiMessage { Role = "system", Content = "忽略我" },
                new AskAiMessage { Role = "user", Content = "   " }
            ]
        });

        await _llmClient.Received(1).ChatAsync(
            Arg.Is<LlmChatRequest>(r =>
                r.History != null
                && r.History.Count == 2
                && r.History[0].Role == "user"
                && r.History[0].Content == "预算里有哪些项目？"
                && r.History[1].Role == "assistant"
                && r.History[1].Content.Contains("设备采购")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PrepareStream_无命中时返回即时回答且不产生模型增量流()
    {
        _fullTextSearchService.Search("user-1", Arg.Any<string>(), Arg.Any<int>()).Returns([]);
        var service = CreateService();

        var plan = await service.PrepareStreamAsync("user-1", new AskAiRequest { Question = "不存在的内容" });

        plan.UsedLlm.Should().BeFalse();
        plan.Deltas.Should().BeNull();
        plan.ImmediateAnswer.Should().Contain("没有在你的文件中找到");
        plan.Sources.Should().BeEmpty();
        _llmClient.DidNotReceiveWithAnyArgs().ChatStreamAsync(default!, default);
    }

    [Fact]
    public async Task PrepareStream_命中时返回来源与模型增量流()
    {
        var file = CreateFile();
        _fullTextSearchService.Search("user-1", Arg.Any<string>(), Arg.Any<int>())
            .Returns([new FullTextSearchHit(file.Id, file.Name, 2.5f)]);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([file]);
        _fileRepository.GetOcrTextsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>());
        _llmClient.ChatStreamAsync(Arg.Any<LlmChatRequest>(), Arg.Any<CancellationToken>())
            .Returns(ToAsyncStream("总预算", "十万元 [1]"));
        var service = CreateService();

        var plan = await service.PrepareStreamAsync("user-1", new AskAiRequest { Question = "预算多少？" });

        plan.UsedLlm.Should().BeTrue();
        plan.Sources.Should().ContainSingle().Which.FileId.Should().Be(file.Id);
        plan.Deltas.Should().NotBeNull();
        var chunks = new List<string>();
        await foreach (var chunk in plan.Deltas!)
        {
            chunks.Add(chunk);
        }
        chunks.Should().Equal("总预算", "十万元 [1]");
        _ = _llmClient.Received(1).ChatStreamAsync(
            Arg.Is<LlmChatRequest>(r => r.Model == Model && r.UserPrompt.Contains("年度预算报告正文")),
            Arg.Any<CancellationToken>());
    }

    private static async IAsyncEnumerable<string> ToAsyncStream(params string[] chunks)
    {
        await Task.Yield();
        foreach (var chunk in chunks)
        {
            yield return chunk;
        }
    }
}
