using System.Text.Json.Nodes;
using Autodesk.Revit.UI;

namespace Fjaeremtools.Revit.Tools;

/// <summary>Et verktøy som kjøres i Revit. Execute kalles alltid på Revit sin tråd.</summary>
internal interface IRevitTool
{
    /// <summary>Samme navn som i ToolCatalog.</summary>
    string Name { get; }

    JsonNode? Execute(UIApplication app, JsonObject args);
}
