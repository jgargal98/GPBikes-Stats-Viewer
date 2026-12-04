using System.Globalization;
using System.Text.RegularExpressions;

namespace GpbStats.Core.Records;

/// <summary>A personal best: the fastest lap of one bike on one track.</summary>
/// <param name="Track">Track name, as the game's section header writes it.</param>
/// <param name="Bike">Bike id.</param>
/// <param name="Time">Lap time, seconds, to the millisecond.</param>
/// <param name="SetAt">When it was set, Unix seconds.</param>
public sealed record PersonalBest(string Track, string Bike, double Time, long SetAt);

/// <summary>Reads the game's records.ini (decoded from Windows-1252 by the caller).</summary>
public static partial class RecordsIni
{
    public static IReadOnlyList<PersonalBest> Parse(string text)
    {
        List<PersonalBest> bests = [];
        string? track = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == ';')
            {
                continue;
            }

            var section = SectionLine().Match(line);
            if (section.Success)
            {
                track = section.Groups[1].Value;
                continue;
            }

            // bike=time date, e.g. "Yamaha_YZF-R1M_2021=78.682129 1760452621"
            var entry = EntryLine().Match(line);
            if (track is not null && entry.Success)
            {
                var time = JsMath.RoundToDecimals(JsMath.ParseNumber(entry.Groups[2].Value), 3);
                bests.Add(new PersonalBest(track, entry.Groups[1].Value.Trim(), time,
                    long.Parse(entry.Groups[3].Value, CultureInfo.InvariantCulture)));
            }
        }

        return bests;
    }

    [GeneratedRegex(@"^\[(.+)\]$")]
    private static partial Regex SectionLine();

    [GeneratedRegex(@"^([^=]+)=\s*([0-9.]+)\s+([0-9]+)")]
    private static partial Regex EntryLine();
}
