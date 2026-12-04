using GpbStats.Core.Records;

namespace GpbStats.Core.Tests;

public sealed class RecordsIniTests
{
    [Fact]
    public void Reads_bests_by_track_and_skips_comments_and_orphans()
    {
        const string Ini = "Orphan=1.0 2\r\n; note\r\n[Monza]\r\nR1M = 107.6095 1760452621\r\nbad line\r\n[Misano]\r\nR6=100.4 1760000000\r\n";

        var bests = RecordsIni.Parse(Ini);

        // 107.6095 is stored as 107.60949999..., so it rounds down, as in the web viewer

        Assert.Equal(
            [new PersonalBest("Monza", "R1M", 107.609, 1760452621), new PersonalBest("Misano", "R6", 100.4, 1760000000)],
            bests);
    }
}
