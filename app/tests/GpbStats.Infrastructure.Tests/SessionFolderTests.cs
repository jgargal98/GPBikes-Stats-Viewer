using GpbStats.Infrastructure.Sessions;
using GpbStats.Tests.Support;
using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Tests;

public sealed class SessionFolderTests : IDisposable
{
    private readonly SessionFolderFixture _folder = new();
    private readonly FakeRecycleBin _recycleBin = new();
    private readonly SessionFolder _sessions;

    public SessionFolderTests()
    {
        _sessions = new SessionFolder(Options.Create(new SessionFolderOptions { Path = _folder.Path }), _recycleBin);
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Lists_every_event_with_both_files_newest_first()
    {
        var list = _sessions.List();

        Assert.Equal(7, list.Count);
        Assert.Equal(list.Select(s => s.EventName).OrderDescending(StringComparer.Ordinal), list.Select(s => s.EventName));
        Assert.All(list, s => Assert.True(s.Supported));
    }

    [Fact]
    public void Summarises_a_session_from_its_log()
    {
        var misano = _sessions.List().Single(s => s.EventName == "2026-12-03_12-11-17.jsonl");

        Assert.Equal("Misano World Circuit Marco Simoncelli v1.0", misano.Track);
        Assert.Equal("Yamaha YZF-R1M 2021", misano.Bike);
        Assert.Equal("2026-12-03T12:11:17", misano.Start);
        Assert.Equal(2, misano.Runs);
        Assert.Equal(3, misano.TimedLaps);
        Assert.Equal(100.417, misano.BestLap);
        Assert.Equal(1, misano.Crashes);
    }

    [Fact]
    public void An_event_with_only_its_log_is_not_listed()
    {
        File.Delete(Path.Combine(_folder.Path, "2026-12-03_12-43-07.csv"));

        Assert.DoesNotContain(_sessions.List(), s => s.EventName == "2026-12-03_12-43-07.jsonl");
    }

    [Fact]
    public void A_log_changed_on_disk_is_read_again()
    {
        var log = Path.Combine(_folder.Path, "2026-12-03_13-01-38.jsonl");
        Assert.Equal(0, _sessions.List().Single(s => s.EventName == "2026-12-03_13-01-38.jsonl").Runs);

        File.AppendAllText(log, """{"type":"run","at":"2026-12-03T13:02:00","run":1}""" + "\n");

        Assert.Equal(1, _sessions.List().Single(s => s.EventName == "2026-12-03_13-01-38.jsonl").Runs);
    }

    [Fact]
    public void Deleting_sends_both_files_to_the_recycle_bin()
    {
        Assert.True(_sessions.Delete("2026-12-03_12-43-07.jsonl"));

        Assert.Equal(["2026-12-03_12-43-07.jsonl", "2026-12-03_12-43-07.csv"], _recycleBin.Sent);
        Assert.DoesNotContain(_sessions.List(), s => s.EventName == "2026-12-03_12-43-07.jsonl");
    }

    [Fact]
    public void Deleting_a_session_that_is_not_there_reports_it() =>
        Assert.False(_sessions.Delete("2020-01-01_00-00-00.jsonl"));

    [Theory]
    [InlineData("../secret.jsonl")]
    [InlineData("..\\2026-12-03_12-43-07.jsonl")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("2026-12-03_12-43-07.csv")]
    public void Only_session_names_can_be_deleted(string name)
    {
        Assert.Throws<ArgumentException>(() => _sessions.Delete(name));
        Assert.Empty(_recycleBin.Sent);
    }

    [Fact]
    public void A_missing_folder_has_no_sessions()
    {
        var missing = new SessionFolder(Options.Create(new SessionFolderOptions { Path = Path.Combine(_folder.Path, "nope") }), _recycleBin);

        Assert.Empty(missing.List());
    }
}
