using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Fjaeremtools.Protocol;

namespace Fjaeremtools.Revit.Tools;

internal sealed class GetRevitStatusTool(SessionState state) : IRevitTool
{
    public string Name => ToolCatalog.GetRevitStatus.Name;

    public JsonNode? Execute(UIApplication app, JsonObject args)
    {
        var uiDoc = app.ActiveUIDocument;
        var doc = uiDoc?.Document;

        var open = new JsonArray();
        foreach (Document d in app.Application.Documents)
        {
            if (d.IsLinked) continue;
            open.Add(d.Title);
        }

        JsonObject? active = null;
        if (doc is not null)
        {
            var view = uiDoc!.ActiveView;
            active = new JsonObject
            {
                ["title"] = doc.Title,
                ["path"] = string.IsNullOrEmpty(doc.PathName) ? null : doc.PathName,
                ["is_family"] = doc.IsFamilyDocument,
                ["is_workshared"] = doc.IsWorkshared,
                ["is_modified"] = doc.IsModified,
                ["active_view"] = view is null ? null : new JsonObject
                {
                    ["id"] = RevitCompat.IdValue(view.Id),
                    ["name"] = view.Name,
                    ["type"] = view.ViewType.ToString(),
                },
            };
        }

        return new JsonObject
        {
            ["revit_version"] = app.Application.VersionNumber,
            ["revit_build"] = app.Application.VersionBuild,
            ["process_id"] = Environment.ProcessId,
            ["addin_version"] = state.AddinVersion,
            ["dotnet"] = RuntimeInformation.FrameworkDescription,
            ["open_documents"] = open,
            ["active_document"] = active,
        };
    }
}
