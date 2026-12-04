using System.Text.RegularExpressions;

namespace GpbStats.Core.Records;

/// <summary>
/// Bike categories, assigned from each bike's id by name rules, or as the rider set them.
/// </summary>
public sealed partial class BikeCategories(IReadOnlyDictionary<string, string> overrides)
{
    public const string Other = "Other";

    /// <summary>Every category, in the order the interface lists them.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        "MotoGP", "Classic MotoGP", "Moto2", "WorldSBK", "Stock superbike", "Supersport and middleweight", "Minibikes", Other,
    ];

    // Name rules on the bike id; the first match wins
    private static readonly (Regex Pattern, string Category)[] Rules =
    [
        (MotoGp(), "MotoGP"),
        (ClassicMotoGp(), "Classic MotoGP"),
        (Moto2(), "Moto2"),
        (WorldSbk(), "WorldSBK"),
        (Supersport(), "Supersport and middleweight"),
        (Minibikes(), "Minibikes"),
        (StockSuperbike(), "Stock superbike"),
    ];

    public static BikeCategories ByRules { get; } = new(new Dictionary<string, string>());

    public string Of(string bikeId) =>
        overrides.TryGetValue(bikeId, out var chosen) && All.Contains(chosen)
            ? chosen
            : Rules.FirstOrDefault(r => r.Pattern.IsMatch(bikeId)).Category ?? Other;

    [GeneratedRegex(@"^(MGP_\d|MotoGP_20|GP1000_)", RegexOptions.IgnoreCase)]
    private static partial Regex MotoGp();

    [GeneratedRegex("^(MGPH_|MGP09_)", RegexOptions.IgnoreCase)]
    private static partial Regex ClassicMotoGp();

    [GeneratedRegex("^(M2_|m2_|schwaben_m2)", RegexOptions.IgnoreCase)]
    private static partial Regex Moto2();

    [GeneratedRegex(@"^(SBK\d|SBK_)", RegexOptions.IgnoreCase)]
    private static partial Regex WorldSbk();

    [GeneratedRegex("(600|R6Cup|RS660|yzf_r7)", RegexOptions.IgnoreCase)]
    private static partial Regex Supersport();

    [GeneratedRegex("(Ohvale|GP80)", RegexOptions.IgnoreCase)]
    private static partial Regex Minibikes();

    [GeneratedRegex("^(OEMSBK_|Aprilia_RSV4|Ducati_Panigale|Ducati_999|Ducati_Desmosedici|Honda_CBR_1000|Suzuki_GSXR_1000|Yamaha_YZF-R1|R1Cup)", RegexOptions.IgnoreCase)]
    private static partial Regex StockSuperbike();
}
