using GpbStats.Infrastructure.Sessions;

namespace GpbStats.Infrastructure.Tests;

public sealed class PluginSettingsTests : IDisposable
{
    private readonly string _game = Directory.CreateTempSubdirectory("gpbstats-game-").FullName;

    public void Dispose() => Directory.Delete(_game, recursive: true);

    [Fact]
    public void The_plugins_output_folder_is_read_from_its_settings()
    {
        Write("[gpbstats]\nenabled=1\noutput_folder = D:\\Telemetry\\gpbstats \nkeep_sessions=50\n");

        Assert.Equal(@"D:\Telemetry\gpbstats", PluginSettings.OutputFolder(_game));
    }

    [Theory]
    [InlineData("[gpbstats]\noutput_folder=\n")]
    [InlineData("[gpbstats]\nenabled=1\n")]
    public void An_empty_or_missing_output_folder_leaves_the_default(string ini)
    {
        Write(ini);

        Assert.Null(PluginSettings.OutputFolder(_game));
    }

    [Fact]
    public void The_game_folder_is_the_one_around_the_apps_folder_when_it_has_plugins()
    {
        var app = Directory.CreateDirectory(Path.Combine(_game, "gpbstats-app")).FullName;
        Assert.Null(PluginSettings.GameFolderAround(app));

        Directory.CreateDirectory(Path.Combine(_game, "plugins"));
        Assert.Equal(_game, PluginSettings.GameFolderAround(app));
        Assert.Null(PluginSettings.OutputFolder(null));
    }

    private void Write(string ini)
    {
        Directory.CreateDirectory(Path.Combine(_game, "plugins"));
        File.WriteAllText(Path.Combine(_game, "plugins", "gpbstats.ini"), ini);
    }
}
