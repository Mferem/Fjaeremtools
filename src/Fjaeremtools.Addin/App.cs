using System.Reflection;
using Autodesk.Revit.UI;
using Fjaeremtools.Protocol;
using Fjaeremtools.Revit.Tools;

namespace Fjaeremtools.Revit;

/// <summary>Startes av Fjaeremtools.Loader. Setter opp ExternalEvent og pipe-lytteren.</summary>
public sealed class App : IExternalApplication
{
    private PipeHost? _host;
    private RevitDispatcher? _dispatcher;
    private SessionState? _state;

    public Result OnStartup(UIControlledApplication application)
    {
        var revitVersion = application.ControlledApplication.VersionNumber;
        AddinLog.Init(revitVersion);
        try
        {
            var addinVersion = typeof(App).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            var location = Path.GetDirectoryName(typeof(App).Assembly.Location);
            AddinLog.Write($"Starter Fjaeremtools {addinVersion} i Revit {revitVersion} fra {location}");

            _state = new SessionState(revitVersion, addinVersion);
            application.ViewActivated += (_, e) => _state.SetActiveDocument(e.Document?.Title);
            application.ControlledApplication.DocumentClosing += (_, e) => _state.DocumentClosing(e.Document.Title);

            _dispatcher = new RevitDispatcher();

            var tools = new IRevitTool[]
            {
                new GetRevitStatusTool(_state),
            }.ToDictionary(t => t.Name, StringComparer.Ordinal);

            var handler = new RequestHandler(tools, _dispatcher, _state);
            var pipeName = PipeNames.For(int.Parse(revitVersion), Environment.ProcessId);
            _host = new PipeHost(pipeName, handler.HandleAsync, AddinLog.Write);
            _host.Start();
            AddinLog.Write($"Lytter på pipen {pipeName}");
            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            AddinLog.Write($"Oppstart feilet: {ex}");
            TaskDialog.Show("Fjæremtools", $"Addinen startet ikke:\n{ex.Message}");
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        _host?.Dispose();
        _dispatcher?.Dispose();
        AddinLog.Write("Avsluttet.");
        return Result.Succeeded;
    }
}
