using GpbStats.Core.Records;
using GpbStats.Core.Tests.Reference;

namespace GpbStats.Core.Tests;

public sealed class BikeCategoriesTests
{
    [Theory]
    [InlineData("MGP_24_Ducati", "MotoGP")]
    [InlineData("MGPH_2007_Honda", "Classic MotoGP")]
    [InlineData("M2_2025_Boscoscuro", "Moto2")]
    [InlineData("SBK24_Yamaha_GYTR_GRT_Team", "WorldSBK")]
    [InlineData("Honda_CBR600RR", "Supersport and middleweight")]
    [InlineData("Ohvale_GP2_190", "Minibikes")]
    [InlineData("Yamaha_YZF-R1M_2021", "Stock superbike")]
    [InlineData("Harley_Roadglide", "Other")]
    public void Categories_come_from_the_bike_id(string bike, string category) =>
        Assert.Equal(category, BikeCategories.ByRules.Of(bike));

    [Fact]
    public void A_category_set_by_the_rider_wins_unless_it_does_not_exist()
    {
        var categories = new BikeCategories(new Dictionary<string, string> { ["Harley_Roadglide"] = "MotoGP", ["Ohvale_GP2_190"] = "Tractors" });

        Assert.Equal("MotoGP", categories.Of("Harley_Roadglide"));
        Assert.Equal("Minibikes", categories.Of("Ohvale_GP2_190"));
    }
}

[Collection(ReferenceGroup.Name)]
public sealed class RecordBookTests(ReferenceData data)
{
    private const string Adr = "ADR Motor Speedway v1.0";

    private RecordBook Book => new(RecordsIni.Parse(data.RecordsIniText), BikeCategories.ByRules);

    [Fact]
    public void Bests_on_a_track_are_fastest_first()
    {
        var on = Book.On(Adr);

        Assert.NotEmpty(on);
        Assert.Equal(on.Select(b => b.Time).Order(), on.Select(b => b.Time));
        Assert.All(on, b => Assert.Equal(BikeCategories.ByRules.Of(b.Bike), b.Category));
    }

    [Fact]
    public void The_ladder_has_the_fastest_bike_of_each_category()
    {
        var on = Book.On(Adr);
        var ladder = Book.Ladder(Adr);

        Assert.Equal(ladder.Select(b => b.Category).Distinct().Count(), ladder.Count);
        Assert.All(ladder, rung => Assert.Equal(on.First(b => b.Category == rung.Category), rung));
        Assert.Equal(on[0], ladder[0]);
    }

    [Fact]
    public void The_latest_track_is_where_the_newest_best_was_set()
    {
        var bests = RecordsIni.Parse(data.RecordsIniText);

        Assert.Equal(bests.MaxBy(b => b.SetAt)!.Track, Book.LatestTrack);
    }

    [Fact]
    public void The_default_pair_is_the_fastest_and_the_fastest_of_another_category()
    {
        var on = Book.On(Adr);

        var (a, b) = Book.DefaultPair(Adr);

        Assert.Equal(on[0].Bike, a);
        Assert.Equal(on.First(x => x.Category != on[0].Category).Bike, b);
    }

    [Fact]
    public void A_duel_covers_the_tracks_both_bikes_have_from_A_strongest()
    {
        var bests = new[]
        {
            new PersonalBest("T1", "A", 100, 1), new PersonalBest("T1", "B", 101, 1),
            new PersonalBest("T2", "A", 90, 1), new PersonalBest("T2", "B", 89, 1),
            new PersonalBest("T3", "A", 80, 1),
        };

        var duel = new RecordBook(bests, BikeCategories.ByRules).Compare("A", "B")!;

        Assert.Equal(["T1", "T2"], duel.Tracks.Select(t => t.Track));
        Assert.Equal((1, 1), (duel.WinsA, duel.WinsB));
        Assert.Equal(0, duel.AverageDifference, 9);
        Assert.Equal(((-1 / 101.0) + (1 / 89.0)) / 2, duel.RelativeDifference, 9);
    }

    [Fact]
    public void A_bike_against_itself_is_no_duel() => Assert.Null(Book.Compare("X", "X"));
}
