using GpbStats.Core.Sessions;
using GpbStats.Core.Tests.Reference;

namespace GpbStats.Core.Tests;

public sealed class RunConditionsTests
{
    [Theory]
    [InlineData(1, 1, SessionKind.Testing)]
    [InlineData(1, 0, SessionKind.Waiting)]
    [InlineData(2, 1, SessionKind.Practice)]
    [InlineData(2, 2, SessionKind.Qualifying)]
    [InlineData(2, 3, SessionKind.Warmup)]
    [InlineData(2, 4, SessionKind.Race)]
    [InlineData(1, 4, SessionKind.Unknown)]
    [InlineData(null, 1, SessionKind.Unknown)]
    public void The_session_code_is_read_with_the_event_type(int? eventType, int session, SessionKind expected) =>
        Assert.Equal(expected, RunConditions.FromCodes(eventType, session, 0, 20, 30, null).Session);

    [Theory]
    [InlineData(0, Weather.Sunny)]
    [InlineData(1, Weather.Cloudy)]
    [InlineData(2, Weather.Rainy)]
    [InlineData(7, Weather.Unknown)]
    public void Weather_codes(int code, Weather expected) =>
        Assert.Equal(expected, RunConditions.FromCodes(1, 1, code, 20, 30, null).Weather);

    [Theory]
    [InlineData(":R1M estable paso 1", "R1M estable paso 1", false)]
    [InlineData(":*Yamaha YZF-R1M 2021", "Yamaha YZF-R1M 2021", true)]
    public void Setup_names_and_unsaved_changes(string raw, string name, bool modified) =>
        Assert.Equal(new Setup(name, modified), RunConditions.FromCodes(1, 1, 0, 20, 30, raw).Setup);

    [Theory]
    [InlineData(":")]
    [InlineData("")]
    [InlineData(null)]
    public void No_setup_name_is_the_default_setup(string? raw) =>
        Assert.Null(RunConditions.FromCodes(1, 1, 0, 20, 30, raw).Setup);
}

[Collection(ReferenceGroup.Name)]
public sealed class RunConditionsReferenceTests(ReferenceData data)
{
    [Fact]
    public void Runs_carry_the_conditions_recorded_at_their_start()
    {
        var misano = data.Runs.Single(r => r.Name == "2026-12-03_12-11-17.jsonl#r1");
        var monza = data.Runs.Single(r => r.Name == "2026-12-02_18-07-42.jsonl#r1");

        Assert.Equal(new RunConditions(SessionKind.Testing, Weather.Sunny, 20.0, 34.1, new Setup("Yamaha YZF-R1M 2021", false)), misano.Conditions);
        Assert.Equal(new Setup("Yamaha YZF-R1M 2021", true), monza.Conditions.Setup);
    }
}
