using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Fjaeremtools.Protocol;

/// <summary>Én forespørsel fra broen til Revit. Sendes som én linje JSON over pipen.</summary>
public sealed class PipeRequest
{
    [JsonPropertyName("id")] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [JsonPropertyName("tool")] public string Tool { get; set; } = "";
    [JsonPropertyName("args")] public JsonObject? Args { get; set; }
}

/// <summary>Svaret fra Revit. Enten Result eller Error er satt.</summary>
public sealed class PipeResponse
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("result")] public JsonNode? Result { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("timings")] public Timings? Timings { get; set; }

    public static PipeResponse Success(string id, JsonNode? result, Timings? timings = null) =>
        new() { Id = id, Ok = true, Result = result, Timings = timings };

    public static PipeResponse Failure(string id, string error, Timings? timings = null) =>
        new() { Id = id, Ok = false, Error = error, Timings = timings };
}

/// <summary>
/// Tidsbruk målt i Revit. Sendes med i svaret, slik at Claude ser at en lang jobb faktisk ble ferdig,
/// og ikke kjører den på nytt.
/// </summary>
public sealed class Timings
{
    /// <summary>Tid fra forespørselen kom til Revit-tråden var ledig.</summary>
    [JsonPropertyName("queueMs")] public long QueueMs { get; set; }
    /// <summary>Tid brukt på Revit-tråden.</summary>
    [JsonPropertyName("executeMs")] public long ExecuteMs { get; set; }
}

public static class PipeJson
{
    /// <summary>Internt verktøy som besvares på pipe-tråden uten å vente på Revit.</summary>
    public const string HelloTool = "__hello";

    public static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Behold æøå og anførselstegn som de er: færre tegn, og Claude ser navn slik de står i Revit.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("Tom melding.");
}
