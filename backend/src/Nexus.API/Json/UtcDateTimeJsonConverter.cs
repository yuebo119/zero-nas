using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nexus.API.Json;

/// <summary>
/// 统一按 UTC 输出 DateTime。
///
/// SQLite/PalORM 读出的 DateTime 丢失 Kind（Unspecified），默认序列化会输出
/// "2026-10-22T16:57:05"（无 Z），浏览器按本地时间解析后出现 8 小时偏差。
/// 本转换器把 Unspecified 视为 UTC，并以带 Z 的 ISO-8601 输出；
/// 反序列化时无时区的输入同样按 UTC 处理，保证 API 契约统一。
/// </summary>
public sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetDateTime();
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        writer.WriteStringValue(utc.ToString("O", CultureInfo.InvariantCulture));
    }
}

/// <summary>可空 DateTime 版本（实体中的 CreatedAt?/ExpiresAt? 等）。</summary>
public sealed class NullableUtcDateTimeJsonConverter : JsonConverter<DateTime?>
{
    private static readonly UtcDateTimeJsonConverter Inner = new();

    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.TokenType == JsonTokenType.Null
            ? null
            : Inner.Read(ref reader, typeof(DateTime), options);

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        Inner.Write(writer, value.Value, options);
    }
}