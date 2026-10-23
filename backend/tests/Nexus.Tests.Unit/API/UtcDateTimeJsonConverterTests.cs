using System.Text.Json;
using FluentAssertions;
using Nexus.API.Json;

namespace Nexus.Tests.Unit.API;

/// <summary>
/// UTC 时间序列化契约：数据库读出的 Unspecified 必须按 UTC 输出带 Z，
/// 否则前端会把 UTC 当本地时间，出现 8 小时偏差。
/// </summary>
public class UtcDateTimeJsonConverterTests
{
    private sealed record Sample(DateTime CreatedAt, DateTime? ExpiresAt);

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new UtcDateTimeJsonConverter());
        options.Converters.Add(new NullableUtcDateTimeJsonConverter());
        return options;
    }

    [Fact]
    public void UnspecifiedDateTime_ShouldSerializeWithZ()
    {
        var unspecified = new DateTime(2026, 10, 22, 16, 57, 5, DateTimeKind.Unspecified);

        var json = JsonSerializer.Serialize(unspecified, CreateOptions());

        json.Should().Be("\"2026-10-22T16:57:05.0000000Z\"");
    }

    [Fact]
    public void LocalDateTime_ShouldSerializeAsUtcWithZ()
    {
        var local = new DateTime(2026, 10, 22, 16, 57, 5, DateTimeKind.Local);
        var expectedUtc = local.ToUniversalTime();

        var json = JsonSerializer.Serialize(local, CreateOptions());
        var parsed = JsonSerializer.Deserialize<DateTime>(json, CreateOptions());

        parsed.Kind.Should().Be(DateTimeKind.Utc);
        parsed.Should().Be(expectedUtc);
    }

    [Fact]
    public void UtcDateTime_ShouldRoundTrip()
    {
        var utc = new DateTime(2026, 10, 22, 16, 57, 5, DateTimeKind.Utc);

        var json = JsonSerializer.Serialize(utc, CreateOptions());
        var parsed = JsonSerializer.Deserialize<DateTime>(json, CreateOptions());

        json.Should().EndWith("Z\"");
        parsed.Kind.Should().Be(DateTimeKind.Utc);
        parsed.Should().Be(utc);
    }

    [Theory]
    [InlineData("\"2026-10-22T16:57:05\"")]
    [InlineData("\"2026-10-22T16:57:05Z\"")]
    [InlineData("\"2026-10-23T00:57:05+08:00\"")]
    public void Deserialize_ShouldNormalizeToUtcKind(string json)
    {
        var parsed = JsonSerializer.Deserialize<DateTime>(json, CreateOptions());

        parsed.Kind.Should().Be(DateTimeKind.Utc);
        parsed.Should().Be(new DateTime(2026, 10, 22, 16, 57, 5, DateTimeKind.Utc));
    }

    [Fact]
    public void NullableDateTime_ShouldHandleNullAndValue()
    {
        var options = CreateOptions();

        JsonSerializer.Serialize<DateTime?>(null, options).Should().Be("null");

        var value = new DateTime(2026, 10, 22, 16, 57, 5, DateTimeKind.Unspecified);
        var json = JsonSerializer.Serialize<DateTime?>(value, options);
        json.Should().Be("\"2026-10-22T16:57:05.0000000Z\"");

        var nullParsed = JsonSerializer.Deserialize<DateTime?>("null", options);
        nullParsed.Should().BeNull();
    }

    [Fact]
    public void RecordWithDateTimes_ShouldSerializeAllTimeFieldsWithZ()
    {
        var sample = new Sample(
            new DateTime(2026, 10, 22, 16, 57, 5, DateTimeKind.Unspecified),
            new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Unspecified));

        var json = JsonSerializer.Serialize(sample, CreateOptions());

        json.Should().Contain("2026-10-22T16:57:05.0000000Z");
        json.Should().Contain("2026-10-23T00:00:00.0000000Z");
        json.Should().NotContain("+08:00");
    }
}