using System.Text.Json.Nodes;

namespace Fjaeremtools.Revit;

/// <summary>
/// Det pipe-tråden kan svare på uten å spørre Revit: versjon og hvilket dokument som sist var aktivt.
/// Oppdateres fra Revit-hendelser på Revit sin tråd, leses fra pipe-tråden.
/// </summary>
internal sealed class SessionState(string revitVersion, string addinVersion)
{
    private volatile string? _activeDocument;

    public string RevitVersion { get; } = revitVersion;

    public string AddinVersion { get; } = addinVersion;

    public void SetActiveDocument(string? title) => _activeDocument = title;

    public void DocumentClosing(string title)
    {
        if (string.Equals(_activeDocument, title, StringComparison.Ordinal)) _activeDocument = null;
    }

    public JsonObject ToHello() => new()
    {
        ["revitVersion"] = RevitVersion,
        ["addinVersion"] = AddinVersion,
        ["processId"] = Environment.ProcessId,
        ["activeDocument"] = _activeDocument,
    };
}
