using System.Text.Json.Nodes;

namespace Fjaeremtools.Protocol;

/// <summary>Hvor verktøyet kjøres: i broen selv, eller i Revit via pipen.</summary>
public enum ToolHost
{
    Bridge,
    Revit,
}

/// <summary>
/// Ett verktøy slik Claude ser det. Beskrivelsen sendes med hver melding og koster tokens:
/// hold den kort, men behold hver setning som hindrer en kjent feil.
/// </summary>
public sealed record ToolDefinition(
    string Name,
    string Title,
    string Description,
    JsonObject InputSchema,
    bool ReadOnly,
    ToolHost Host,
    bool Destructive = false)
{
    /// <summary>Verktøyet i MCP-format for tools/list.</summary>
    public JsonObject ToMcp()
    {
        var annotations = new JsonObject
        {
            ["title"] = Title,
            // readOnlyHint: Claude lar brukeren tillate lesende verktøy én gang for alle.
            ["readOnlyHint"] = ReadOnly,
            ["openWorldHint"] = false,
        };
        if (!ReadOnly) annotations["destructiveHint"] = Destructive;

        return new JsonObject
        {
            ["name"] = Name,
            ["title"] = Title,
            ["description"] = Description,
            ["inputSchema"] = InputSchema.DeepClone(),
            ["annotations"] = annotations,
        };
    }
}

public static class ToolCatalog
{
    public const string ServerName = "fjaeremtools-revit";

    /// <summary>Sendes til Claude ved oppstart (MCP "instructions").</summary>
    public const string Instructions =
        "Tools read and change the Revit model that is open on this computer. " +
        "Lengths and coordinates are in millimetres. " +
        "If a call fails or several Revit windows are open, call get_revit_status first. " +
        "If a call times out, it may still be running in Revit: check with get_revit_status before repeating it.";

    public static readonly ToolDefinition GetRevitStatus = new(
        Name: "get_revit_status",
        Title: "Revit status",
        Description:
            "Reads bridge health, the open Revit windows and the active document. " +
            "Call this first when another tool fails.",
        InputSchema: Schema.Object(),
        ReadOnly: true,
        Host: ToolHost.Revit);

    public static readonly ToolDefinition SelectRevitSession = new(
        Name: "select_revit_session",
        Title: "Choose Revit window",
        Description:
            "Chooses which open Revit window later calls go to, by process_id from get_revit_status. " +
            "Only needed when several Revit windows are open.",
        InputSchema: Schema.Object(
            ("process_id", Schema.Integer("Revit process id from get_revit_status."), true)),
        ReadOnly: true,
        Host: ToolHost.Bridge);

    public static IReadOnlyList<ToolDefinition> All { get; } =
    [
        GetRevitStatus,
        SelectRevitSession,
    ];

    public static ToolDefinition? Find(string name) =>
        All.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.Ordinal));
}

/// <summary>Små hjelpere for JSON-skjema, så verktøydefinisjonene blir korte og lesbare.</summary>
public static class Schema
{
    public static JsonObject Object(params (string Name, JsonObject Schema, bool Required)[] properties)
    {
        var props = new JsonObject();
        var required = new JsonArray();
        foreach (var (name, schema, isRequired) in properties)
        {
            props[name] = schema;
            if (isRequired) required.Add(name);
        }

        var obj = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = props,
            ["additionalProperties"] = false,
        };
        if (required.Count > 0) obj["required"] = required;
        return obj;
    }

    public static JsonObject Integer(string description) =>
        new() { ["type"] = "integer", ["description"] = description };

    public static JsonObject Number(string description) =>
        new() { ["type"] = "number", ["description"] = description };

    public static JsonObject String(string description) =>
        new() { ["type"] = "string", ["description"] = description };

    public static JsonObject Boolean(string description) =>
        new() { ["type"] = "boolean", ["description"] = description };
}
