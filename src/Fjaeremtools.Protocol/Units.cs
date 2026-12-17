namespace Fjaeremtools.Protocol;

/// <summary>Revit regner i fot internt. Alle svar til Claude er i millimeter.</summary>
public static class Units
{
    public const double MmPerFoot = 304.8;

    public static double FeetToMm(double feet) => Math.Round(feet * MmPerFoot, 2);

    public static double MmToFeet(double mm) => mm / MmPerFoot;
}
