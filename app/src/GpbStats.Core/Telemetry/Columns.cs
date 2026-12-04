namespace GpbStats.Core.Telemetry;

/// <summary>CSV column names written by the gpbstats plugin that the core reads directly.</summary>
public static class Columns
{
    public const string Run = "Run";
    public const string Time = "Time";
    public const string Distance = "Distance";
    public const string Speed = "Speed";

    /// <summary>Added by the reader: the on-track time as recorded, before it is pinned to official timing.</summary>
    public const string RawTime = "RawTime";
}
