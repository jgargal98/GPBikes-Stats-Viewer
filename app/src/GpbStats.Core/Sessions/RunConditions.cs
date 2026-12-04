namespace GpbStats.Core.Sessions;

/// <summary>What kind of session a run was ridden in.</summary>
public enum SessionKind
{
    Unknown,

    /// <summary>A testing event: free riding, the game has no session types there.</summary>
    Testing,

    /// <summary>A race event before its first session started.</summary>
    Waiting,
    Practice,
    Qualifying,
    Warmup,
    Race,
}

public enum Weather
{
    Unknown,
    Sunny,
    Cloudy,
    Rainy,
}

/// <summary>The setup a run was ridden with, as the game names its file.</summary>
/// <param name="Name">File name; only the name is recorded, not its contents.</param>
/// <param name="Modified">The setup was changed after it was loaded and not saved.</param>
public sealed record Setup(string Name, bool Modified);

/// <summary>Conditions of a run, from its start record.</summary>
/// <param name="Setup">The setup file, or null for the bike's default setup.</param>
public sealed record RunConditions(SessionKind Session, Weather Weather, double AirTemperature, double TrackTemperature, Setup? Setup)
{
    private const int TestingEvent = 1;
    private const int RaceEvent = 2;

    /// <summary>
    /// Reads the plugin's codes. The session code depends on the event type: in testing the
    /// game only reports waiting (0) or in progress (1); in a race event it numbers the sessions.
    /// </summary>
    public static RunConditions FromCodes(int? eventType, int session, int conditions, double airTemperature,
        double trackTemperature, string? setup) =>
        new(SessionFrom(eventType, session), WeatherFrom(conditions), airTemperature, trackTemperature, SetupFrom(setup));

    private static SessionKind SessionFrom(int? eventType, int session) => (eventType, session) switch
    {
        (TestingEvent, 1) => SessionKind.Testing,
        (TestingEvent or RaceEvent, 0) => SessionKind.Waiting,
        (RaceEvent, 1) => SessionKind.Practice,
        (RaceEvent, 2) => SessionKind.Qualifying,
        (RaceEvent, 3) => SessionKind.Warmup,
        (RaceEvent, 4) => SessionKind.Race,
        _ => SessionKind.Unknown,
    };

    private static Weather WeatherFrom(int conditions) => conditions switch
    {
        0 => Weather.Sunny,
        1 => Weather.Cloudy,
        2 => Weather.Rainy,
        _ => Weather.Unknown,
    };

    /// <summary>
    /// The game writes the setup as ":name", with "*" before the name when it was changed and
    /// not saved, and ":" or nothing for the default setup (format seen in the recorded files).
    /// </summary>
    private static Setup? SetupFrom(string? raw)
    {
        var name = (raw ?? "").TrimStart(':');
        var modified = name.StartsWith('*');
        name = name.TrimStart('*');
        return name.Length == 0 ? null : new Setup(name, modified);
    }
}
