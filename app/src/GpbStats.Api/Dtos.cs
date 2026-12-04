using System.Text.Json;
using System.Text.Json.Serialization;

namespace GpbStats.Api;

// The API's contract with the interface. web/src/app/api/types.ts is generated from these
// records (ApiTypesTests), so a change here must be made there too or the tests fail.

/// <summary>One session in the list.</summary>
/// <param name="EventName">Identifies the session; also the key to delete it.</param>
/// <param name="Start">Local time, ISO 8601.</param>
/// <param name="Supported">False for plugin versions the app does not read.</param>
/// <param name="BestLap">Seconds, or null with no valid timed lap.</param>
public sealed record SessionDto(
    string EventName,
    string Track,
    string Bike,
    string? Start,
    string? Plugin,
    bool Supported,
    int Runs,
    int TimedLaps,
    double? BestLap,
    int Crashes);

/// <summary>JSON for the API: camelCase, generated at build time.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(List<SessionDto>))]
public sealed partial class ApiJson : JsonSerializerContext;
