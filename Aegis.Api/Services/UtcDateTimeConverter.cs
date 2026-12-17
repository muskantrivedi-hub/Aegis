using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aegis.Api.Services;

/// <summary>
/// All Aegis timestamps are stored in UTC, but SQL Server returns them with
/// DateTimeKind.Unspecified. Serialise them with a trailing "Z" so browsers
/// convert them to the viewer's local time correctly.
/// </summary>
public class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDateTime().ToUniversalTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();
        writer.WriteStringValue(utc);
    }
}
