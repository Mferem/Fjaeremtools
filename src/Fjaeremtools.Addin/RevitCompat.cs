using Autodesk.Revit.DB;

namespace Fjaeremtools.Revit;

/// <summary>
/// API-kall som endrer seg mellom Revit-versjoner samles her, så en ny versjon bare krever endringer ett sted.
/// </summary>
internal static class RevitCompat
{
    /// <summary>ElementId som tall. Revit 2024 innførte 64-bits Value og gjorde IntegerValue foreldet.</summary>
    public static long IdValue(ElementId id) =>
#if REVIT2024_OR_GREATER
        id.Value;
#else
        id.IntegerValue;
#endif

    public static ElementId ToId(long value) =>
#if REVIT2024_OR_GREATER
        new(value);
#else
        new((int)value);
#endif
}
