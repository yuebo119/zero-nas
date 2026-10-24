using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Media;
using NSubstitute;

namespace Nexus.Tests.Unit.Media;

/// <summary>
/// TMDB 刮削服务测试（P1-7 锁定测试）
/// 覆盖：文件名解析、搜索 JSON 映射、应用刮削结果、未配置拒绝
/// </summary>
public class TmdbServiceTests
{
    private readonly ISettingsService _settingsService;
    private readonly IMediaRepository _mediaRepository;

    public TmdbServiceTests()
    {
        _settingsService = Substitute.For<ISettingsService>();
        _mediaRepository = Substitute.For<IMediaRepository>();

        // 默认返回空设置（走环境变量）
        _settingsService.GetSettingAsync("tmdb.apiKey", Arg.Any<string>())
            .Returns(Task.FromResult(string.Empty));
    }

    private TmdbService CreateService(HttpClient? httpClient = null) =>
        new(_settingsService, _mediaRepository, Substitute.For<ILogger<TmdbService>>(), httpClient);

    [Theory]
    [InlineData("My.Movie.2020.1080p.BluRay.x264-GROUP.mkv", "My Movie", 2020)]
    [InlineData("流浪地球 (2019) 1080p.mp4", "流浪地球", 2019)]
    [InlineData("The.Show.S01E01.720p.WEB-DL.mkv", "The Show", null)]
    [InlineData("简单文件名.avi", "简单文件名", null)]
    public void ParseFileName_ShouldExtractTitleAndYear(string fileName, string expectedTitle, int? expectedYear)
    {
        var service = CreateService();

        var (title, year) = service.ParseFileName(fileName);

        title.Should().Be(expectedTitle);
        year.Should().Be(expectedYear);
    }

    [Fact]
    public async Task SearchAsync_ShouldMapResponseAndMergeMovieAndTv()
    {
        Environment.SetEnvironmentVariable("TMDB_API_KEY", "test-key");
        try
        {
            var handler = new StubHttpMessageHandler(request =>
            {
                var url = request.RequestUri!.ToString();
                if (url.Contains("search/movie"))
                {
                    return """
                    {"results":[{"id":101,"title":"测试电影","release_date":"2020-05-01","poster_path":"/movie.jpg","vote_average":7.5}]}
                    """;
                }
                return """
                {"results":[{"id":202,"name":"测试剧集","first_air_date":"2021-09-10","poster_path":"/tv.jpg","vote_average":8.2}]}
                """;
            });

            var service = CreateService(new HttpClient(handler));

            var results = await service.SearchAsync("测试");

            results.Should().HaveCount(2);
            var movie = results.Single(r => r.TmdbId == 101);
            movie.Title.Should().Be("测试电影");
            movie.ReleaseDate.Should().Be("2020-05-01");
            movie.PosterPath.Should().Be("/movie.jpg");
            movie.MediaKind.Should().Be("movie");

            var tv = results.Single(r => r.TmdbId == 202);
            tv.Title.Should().Be("测试剧集");
            tv.MediaKind.Should().Be("tv");
        }
        finally
        {
            Environment.SetEnvironmentVariable("TMDB_API_KEY", null);
        }
    }

    [Fact]
    public async Task SearchAsync_WithoutApiKey_ShouldThrow()
    {
        Environment.SetEnvironmentVariable("TMDB_API_KEY", null);
        var service = CreateService();

        var act = async () => await service.SearchAsync("测试");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ApplyToFileAsync_ShouldUpdateMetadata()
    {
        Environment.SetEnvironmentVariable("TMDB_API_KEY", "test-key");
        try
        {
            var metadata = new MediaMetadata { Id = "m1", FileId = "f1", Type = MediaType.Video };
            _mediaRepository.GetByFileIdAsync("f1", Arg.Any<CancellationToken>())
                .Returns(metadata);

            var handler = new StubHttpMessageHandler(_ =>
                """
                {"id":101,"title":"测试电影","overview":"一部测试电影","poster_path":"/movie.jpg","backdrop_path":"/back.jpg","release_date":"2020-05-01","vote_average":7.5}
                """);

            var service = CreateService(new HttpClient(handler));

            var applied = await service.ApplyToFileAsync("f1", 101, "movie");

            applied.Should().BeTrue();
            metadata.TmdbId.Should().Be(101);
            metadata.TmdbTitle.Should().Be("测试电影");
            metadata.TmdbOverview.Should().Be("一部测试电影");
            metadata.TmdbPosterPath.Should().Be("/movie.jpg");
            metadata.TmdbReleaseDate.Should().Be("2020-05-01");
            metadata.TmdbVoteAverage.Should().Be(7.5);

            await _mediaRepository.Received(1).UpdateAsync(metadata, Arg.Any<CancellationToken>());
        }
        finally
        {
            Environment.SetEnvironmentVariable("TMDB_API_KEY", null);
        }
    }

    [Fact]
    public async Task ApplyToFileAsync_WithOwnerScope_ShouldRejectOtherOwnersFile()
    {
        // 跨用户写：他人 fileId + 自己的身份必须失败，且绝不落库
        Environment.SetEnvironmentVariable("TMDB_API_KEY", "test-key");
        try
        {
            // 无归属过滤的查询会命中：用它反证归属校验真的在生效
            _mediaRepository.GetByFileIdAsync("other-file", Arg.Any<CancellationToken>())
                .Returns(new MediaMetadata { Id = "m-other", FileId = "other-file", Type = MediaType.Video });
            _mediaRepository.GetByFileIdAndOwnerAsync("other-file", "user-1", Arg.Any<CancellationToken>())
                .Returns((MediaMetadata?)null);

            var handler = new StubHttpMessageHandler(_ =>
                """
                {"id":101,"title":"测试电影"}
                """);

            var service = CreateService(new HttpClient(handler));

            var applied = await service.ApplyToFileAsync("other-file", 101, "movie", ownerId: "user-1");

            applied.Should().BeFalse();
            await _mediaRepository.DidNotReceive().UpdateAsync(
                Arg.Any<MediaMetadata>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            Environment.SetEnvironmentVariable("TMDB_API_KEY", null);
        }
    }

    [Fact]
    public async Task ScrapeMissingVideosAsync_ShouldPassOwnerScopeToRepository()
    {
        // 回归：旧实现传 string.Empty，生成 OwnerId = '' 的条件，批量刮削恒 0 命中
        Environment.SetEnvironmentVariable("TMDB_API_KEY", "test-key");
        try
        {
            _mediaRepository.GetVideosAsync("user-1", 1, 100)
                .Returns(Task.FromResult<(IEnumerable<MediaMetadata>, int)>(([], 0)));

            var service = CreateService(new HttpClient(new StubHttpMessageHandler(_ => "{}")));

            var count = await service.ScrapeMissingVideosAsync(10, ownerId: "user-1");

            count.Should().Be(0);
            await _mediaRepository.Received(1).GetVideosAsync("user-1", 1, 100);
        }
        finally
        {
            Environment.SetEnvironmentVariable("TMDB_API_KEY", null);
        }
    }

    [Fact]
    public async Task ApplyToFileAsync_WhenMetadataMissing_ShouldReturnFalse()
    {
        Environment.SetEnvironmentVariable("TMDB_API_KEY", "test-key");
        try
        {
            _mediaRepository.GetByFileIdAsync("missing", Arg.Any<CancellationToken>())
                .Returns((MediaMetadata?)null);

            var handler = new StubHttpMessageHandler(_ => """{"id":101,"title":"x"}""");
            var service = CreateService(new HttpClient(handler));

            var applied = await service.ApplyToFileAsync("missing", 101, "movie");

            applied.Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("TMDB_API_KEY", null);
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, string> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = _responder(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            });
        }
    }
}
