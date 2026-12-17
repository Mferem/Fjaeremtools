using System.Text.Json.Nodes;
using Fjaeremtools.Protocol;

namespace Fjaeremtools.Bridge;

/// <summary>En åpen Revit med addinen, med info fra "hello" (besvart uten å vente på Revit-tråden).</summary>
internal sealed record RevitSession(PipeSessionId Id, JsonObject? Hello)
{
    public int ProcessId => Id.ProcessId;

    public JsonObject ToJson(bool selected) => new()
    {
        ["process_id"] = Id.ProcessId,
        ["revit_version"] = Id.RevitVersion,
        ["active_document"] = Hello?["activeDocument"]?.DeepClone(),
        ["responding"] = Hello is not null,
        ["selected"] = selected,
    };
}

/// <summary>Finner Revit-øktene og velger hvilken kallene skal gå til.</summary>
internal sealed class RevitSessions
{
    private readonly Func<IReadOnlyList<PipeSessionId>> _find;
    private readonly Func<IReadOnlyCollection<int>, int?> _topmost;
    private int? _selectedPid;

    public RevitSessions(
        Func<IReadOnlyList<PipeSessionId>>? find = null,
        Func<IReadOnlyCollection<int>, int?>? topmost = null)
    {
        _find = find ?? PipeNames.FindLocal;
        _topmost = topmost ?? DefaultTopmost;
    }

    public static TimeSpan HelloTimeout { get; set; } = TimeSpan.FromSeconds(2);

    public int? SelectedPid => _selectedPid;

    public async Task<IReadOnlyList<RevitSession>> ListAsync(CancellationToken ct)
    {
        var ids = _find();
        var tasks = ids.Select(async id =>
        {
            try
            {
                var response = await PipeClient.CallAsync(
                    id.PipeName,
                    new PipeRequest { Tool = PipeJson.HelloTool },
                    HelloTimeout,
                    HelloTimeout,
                    ct).ConfigureAwait(false);
                return new RevitSession(id, response.Result as JsonObject);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                return new RevitSession(id, null);
            }
        });
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    public void Select(int processId) => _selectedPid = processId;

    /// <summary>
    /// Velger økt: valgt med select_revit_session, ellers den eneste, ellers det sist aktive
    /// Revit-vinduet. Gir en feilmelding Claude kan handle på hvis ingen kan velges.
    /// </summary>
    public (RevitSession? Session, string? Error) Choose(IReadOnlyList<RevitSession> sessions)
    {
        if (sessions.Count == 0)
        {
            return (null, "No Revit with the Fjaeremtools add-in is running. Ask the user to start Revit.");
        }

        if (_selectedPid is int pid)
        {
            var selected = sessions.FirstOrDefault(s => s.ProcessId == pid);
            if (selected is not null) return (selected, null);
            _selectedPid = null; // Revit-vinduet er lukket.
        }

        if (sessions.Count == 1) return (sessions[0], null);

        var top = _topmost(sessions.Select(s => s.ProcessId).ToArray());
        if (top is int topPid) return (sessions.First(s => s.ProcessId == topPid), null);

        return (null, "Several Revit windows are open. Call get_revit_status and then select_revit_session.");
    }

    private static int? DefaultTopmost(IReadOnlyCollection<int> pids) =>
        OperatingSystem.IsWindows() ? WindowOrder.TopmostOf(pids) : null;
}
