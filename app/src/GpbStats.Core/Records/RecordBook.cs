namespace GpbStats.Core.Records;

/// <summary>A personal best with the bike's category.</summary>
public sealed record RankedBest(string Bike, string Category, double Time, long SetAt);

/// <summary>Both bikes' bests on a track they share; Difference is A − B (negative: A faster).</summary>
public sealed record DuelTrack(string Track, double TimeA, double TimeB)
{
    public double Difference => TimeA - TimeB;
}

/// <summary>Two bikes over every track where both have a best.</summary>
/// <param name="Tracks">Ordered from where A is fastest relative to B to where it is slowest.</param>
/// <param name="AverageDifference">Mean of A − B, seconds.</param>
/// <param name="RelativeDifference">Mean of (A − B) / B, as a fraction.</param>
public sealed record Duel(IReadOnlyList<DuelTrack> Tracks, int WinsA, int WinsB, double AverageDifference, double RelativeDifference);

/// <summary>The rider's personal bests, by track, bike and category.</summary>
public sealed class RecordBook(IReadOnlyList<PersonalBest> bests, BikeCategories categories)
{
    public IReadOnlyList<PersonalBest> Bests => bests;

    public BikeCategories Categories => categories;

    public IReadOnlyList<string> Tracks => Sorted(bests.Select(b => b.Track));

    public IReadOnlyList<string> Bikes => Sorted(bests.Select(b => b.Bike));

    /// <summary>Track of the most recent best: usually what was just ridden.</summary>
    public string? LatestTrack => bests.MaxBy(b => b.SetAt)?.Track;

    /// <summary>Every best on a track, fastest first.</summary>
    public IReadOnlyList<RankedBest> On(string track) =>
        bests.Where(b => b.Track == track).OrderBy(b => b.Time)
            .Select(b => new RankedBest(b.Bike, categories.Of(b.Bike), b.Time, b.SetAt)).ToList();

    /// <summary>The fastest bike of each category on a track, fastest first.</summary>
    public IReadOnlyList<RankedBest> Ladder(string track) =>
        On(track).GroupBy(b => b.Category).Select(g => g.First()).OrderBy(b => b.Time).ToList();

    /// <summary>
    /// Two bikes to compare on a track: the fastest, and the fastest of another category
    /// (or the second fastest, or any other bike).
    /// </summary>
    public (string? A, string? B) DefaultPair(string track)
    {
        var on = On(track);
        var bikes = Bikes;
        var a = on.Count > 0 ? on[0].Bike : bikes.Count > 0 ? bikes[0] : null;
        if (a is null)
        {
            return (null, null);
        }

        var category = categories.Of(a);
        var b = on.FirstOrDefault(r => r.Category != category)?.Bike
            ?? on.Skip(1).FirstOrDefault()?.Bike
            ?? bikes.FirstOrDefault(x => x != a);
        return (a, b);
    }

    /// <summary>Two bikes over every track where both have a best, or null for the same bike.</summary>
    public Duel? Compare(string bikeA, string bikeB)
    {
        if (bikeA == bikeB)
        {
            return null;
        }

        var timesB = bests.Where(b => b.Bike == bikeB).ToDictionary(b => b.Track, b => b.Time);
        var tracks = bests.Where(b => b.Bike == bikeA && timesB.ContainsKey(b.Track))
            .Select(b => new DuelTrack(b.Track, b.Time, timesB[b.Track]))
            .OrderBy(t => t.Difference)
            .ToList();
        if (tracks.Count == 0)
        {
            return new Duel([], 0, 0, 0, 0);
        }

        var winsA = tracks.Count(t => t.Difference < 0);
        return new Duel(tracks, winsA, tracks.Count - winsA,
            tracks.Average(t => t.Difference), tracks.Average(t => t.Difference / t.TimeB));
    }

    // Case-insensitive order, as the interface lists names
    private static List<string> Sorted(IEnumerable<string> names) =>
        names.Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList();
}
