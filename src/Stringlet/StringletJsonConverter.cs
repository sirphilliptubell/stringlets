#if NET6_0_OR_GREATER
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stringlets;

/// <summary>Serializes a <see cref="Stringlet"/> as a JSON string, and the null state as JSON <c>null</c>.</summary>
/// <example>
/// <code>
/// string json = System.Text.Json.JsonSerializer.Serialize(new { Name = "Ada".AsStringlet() });
/// Console.WriteLine(json); // {"Name":"Ada"}
/// </code>
/// </example>
public sealed class StringletJsonConverter : JsonConverter<Stringlet>
{
    /// <inheritdoc />
    public override bool HandleNull => true;

    /// <inheritdoc />
    public override Stringlet Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.Null => default,
        JsonTokenType.String => new Stringlet(reader.GetString()),
        _ => throw new JsonException($"Cannot convert JSON token {reader.TokenType} to Stringlet."),
    };

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Stringlet value, JsonSerializerOptions options)
    {
        if (value.IsNull) writer.WriteNullValue();
        else writer.WriteStringValue(value.AsSpan());
    }

    /// <inheritdoc />
    public override Stringlet ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(reader.GetString());

    /// <inheritdoc />
    public override void WriteAsPropertyName(Utf8JsonWriter writer, Stringlet value, JsonSerializerOptions options) =>
        writer.WritePropertyName(value.AsSpan());
}
#endif
