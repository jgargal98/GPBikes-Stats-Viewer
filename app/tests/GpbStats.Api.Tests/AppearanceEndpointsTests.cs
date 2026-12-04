using System.Text;
using System.Text.Json;
using GpbStats.Infrastructure.Choices;
using Microsoft.Extensions.Options;

namespace GpbStats.Api.Tests;

public sealed class AppearanceEndpointsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("gpbstats-appearance-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private ApiRouter Api() =>
        new([new AppearanceEndpoints(new UserChoices(Options.Create(new UserChoicesOptions { Path = Path.Combine(_folder, "choices.json") })))]);

    [Fact]
    public void Starts_following_windows_at_normal_size() =>
        Assert.Equal(("system", "normal"), Read(Api()));

    [Fact]
    public void A_choice_is_kept_for_the_next_start()
    {
        Assert.Equal(204, Put(Api(), """{"theme":"light","textSize":"large"}""").Status);

        Assert.Equal(("light", "large"), Read(Api()));
    }

    [Theory]
    [InlineData("""{"theme":"pink","textSize":"normal"}""")]
    [InlineData("""{"theme":"dark","textSize":"huge"}""")]
    [InlineData("""{"theme":"dark"}""")]
    [InlineData("nope")]
    public void Unknown_values_are_refused(string body) => Assert.Equal(400, Put(Api(), body).Status);

    private static ApiResponse Put(ApiRouter api, string body) =>
        api.Handle(ApiRequest.Parse("PUT", "/appearance", Encoding.UTF8.GetBytes(body)));

    private static (string, string) Read(ApiRouter api)
    {
        using var json = JsonDocument.Parse(api.Handle(ApiRequest.Parse("GET", "/appearance")).Body);
        return (json.RootElement.GetProperty("theme").GetString()!, json.RootElement.GetProperty("textSize").GetString()!);
    }
}
