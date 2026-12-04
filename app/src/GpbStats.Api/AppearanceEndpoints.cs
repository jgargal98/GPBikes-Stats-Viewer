using System.Text.Json;
using GpbStats.Infrastructure.Choices;

namespace GpbStats.Api;

/// <summary>GET /appearance, PUT /appearance with {"theme", "textSize"}.</summary>
public sealed class AppearanceEndpoints(UserChoices choices) : IEndpoints
{
    private const string Path = "/appearance";

    public ApiResponse? TryHandle(ApiRequest request) => (request.Method, request.Path) switch
    {
        ("GET", Path) => ApiResponse.Json(ToDto(choices.Appearance), ApiJson.Default),
        ("PUT", Path) => Set(request.Body),
        _ => null,
    };

    private ApiResponse Set(byte[] body)
    {
        AppearanceDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(body, ApiJson.Default.AppearanceDto);
        }
        catch (JsonException)
        {
            dto = null;
        }

        var appearance = dto is null ? null : new Appearance(dto.Theme, dto.TextSize);
        if (appearance is not { IsValid: true })
        {
            return ApiResponse.Error(400, $"Expected a theme ({string.Join(", ", Appearance.Themes)}) and a text size ({string.Join(", ", Appearance.TextSizes)})");
        }

        choices.SetAppearance(appearance);
        return ApiResponse.NoContent();
    }

    private static AppearanceDto ToDto(Appearance a) => new(a.Theme, a.TextSize);
}
