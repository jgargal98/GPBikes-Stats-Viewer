namespace GpbStats.Core.Telemetry;

/// <summary>A telemetry channel that resampled laps carry, and the CSV column it comes from.</summary>
/// <param name="Key">Short name used by the interface.</param>
/// <param name="Column">CSV column.</param>
/// <param name="Stepped">Holds states, not measurements: the nearest sample is taken instead of interpolating.</param>
public sealed record Channel(string Key, string Column, bool Stepped = false);

/// <summary>Every channel the viewer shows, in one place.</summary>
public static class Channels
{
    public static readonly IReadOnlyList<Channel> All =
    [
        new("speed", "Speed"), new("rpm", "Engine"), new("gear", "Gear", Stepped: true), new("thr", "Throttle"),
        new("fb", "FrontBrake"), new("rb", "RearBrake"), new("lat", "LatAcc"), new("lon", "LonAcc"),
        new("steer", "Steer"), new("x", "PosX"), new("y", "PosY"), new("inthr", "InputThrottle"),
        new("clutch", "Clutch"), new("lean", "Lean"), new("pitch", "Pitch"), new("fsusp", "FrontSusp"),
        new("rsusp", "RearSusp"), new("fw", "FrontWheel"), new("rw", "RearWheel"), new("eng", "CylHeadTemp"),
        new("wat", "WaterTemp"), new("fuel", "Fuel"), new("tfl", "TyreFL"), new("tfm", "TyreFM"),
        new("tfr", "TyreFR"), new("trl", "TyreRL"), new("trm", "TyreRM"), new("trr", "TyreRR"),
        new("ecu", "ECU", Stepped: true), new("matf", "MatF", Stepped: true), new("matr", "MatR", Stepped: true),
    ];
}
