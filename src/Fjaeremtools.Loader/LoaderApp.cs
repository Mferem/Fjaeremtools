using System.Reflection;
using System.Runtime.Loader;
using Autodesk.Revit.UI;

namespace Fjaeremtools.Loader;

/// <summary>
/// Det Revit laster fra .addin-fila. Finner nyeste versjon av addinen og sender OnStartup/OnShutdown videre.
/// </summary>
public sealed class LoaderApp : IExternalApplication
{
    private const string AppTypeName = "Fjaeremtools.Revit.App";
    private IExternalApplication? _inner;

    public Result OnStartup(UIControlledApplication application)
    {
        var revitVersion = application.ControlledApplication.VersionNumber;
        var root = VersionFolders.Root(revitVersion);
        try
        {
            var dir = VersionFolders.Pick(root);
            if (dir is null)
            {
                TaskDialog.Show("Fjæremtools", $"Fant ingen installert versjon av addinen i\n{root}");
                return Result.Failed;
            }

            // Last inn i samme lastekontekst som lasteren (Revit 2026+ kan isolere addins),
            // og finn avhengigheter (Protocol, senere Roslyn) i versjonsmappen.
            var context = AssemblyLoadContext.GetLoadContext(typeof(LoaderApp).Assembly) ?? AssemblyLoadContext.Default;
            context.Resolving += (ctx, name) =>
            {
                var candidate = Path.Combine(dir, name.Name + ".dll");
                return File.Exists(candidate) ? ctx.LoadFromAssemblyPath(candidate) : null;
            };

            var assembly = context.LoadFromAssemblyPath(Path.Combine(dir, VersionFolders.AddinFileName));
            var type = assembly.GetType(AppTypeName, throwOnError: true)!;
            _inner = (IExternalApplication)Activator.CreateInstance(type)!;

            VersionFolders.CleanUp(root, dir);
            return _inner.OnStartup(application);
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException { InnerException: { } ie } ? ie : ex;
            TaskDialog.Show("Fjæremtools", $"Klarte ikke å starte addinen:\n{inner.GetType().Name}: {inner.Message}");
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application) =>
        _inner?.OnShutdown(application) ?? Result.Succeeded;
}
