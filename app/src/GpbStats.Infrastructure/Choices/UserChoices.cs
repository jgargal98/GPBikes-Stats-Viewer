using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Choices;

/// <summary>Where the rider's choices are kept.</summary>
public sealed class UserChoicesOptions
{
    public string Path { get; set; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GpbStats", "choices.json");
}

/// <summary>How the interface looks.</summary>
/// <param name="Theme">"system" (follow Windows), "light" or "dark".</param>
/// <param name="TextSize">"small", "normal", "large" or "x-large".</param>
public sealed record Appearance(string Theme, string TextSize)
{
    public static readonly IReadOnlyList<string> Themes = ["system", "light", "dark"];
    public static readonly IReadOnlyList<string> TextSizes = ["small", "normal", "large", "x-large"];
    public static readonly Appearance Default = new("system", "normal");

    [JsonIgnore]
    public bool IsValid => Themes.Contains(Theme) && TextSizes.Contains(TextSize);
}

/// <summary>
/// What the rider chose in the interface and the app remembers: bike categories set by
/// hand and the appearance. Kept as JSON next to the app's settings, written on every change.
/// </summary>
public sealed class UserChoices
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string _path;
    private readonly Lock _lock = new();
    private readonly Stored _stored;

    public UserChoices(IOptions<UserChoicesOptions> options)
    {
        _path = options.Value.Path;
        _stored = Load(_path);
    }

    public IReadOnlyDictionary<string, string> Categories
    {
        get
        {
            lock (_lock)
            {
                return new Dictionary<string, string>(_stored.Categories);
            }
        }
    }

    /// <summary>The appearance chosen, or the default if none was (or it is no longer valid).</summary>
    public Appearance Appearance
    {
        get
        {
            lock (_lock)
            {
                return _stored.Appearance is { IsValid: true } a ? a : Appearance.Default;
            }
        }
    }

    /// <summary>Sets a bike's category, or with null goes back to the one from its name.</summary>
    public void SetCategory(string bike, string? category) => Change(s =>
    {
        if (category is null)
        {
            s.Categories.Remove(bike);
        }
        else
        {
            s.Categories[bike] = category;
        }
    });

    /// <exception cref="ArgumentException">A theme or text size that does not exist.</exception>
    public void SetAppearance(Appearance appearance)
    {
        if (!appearance.IsValid)
        {
            throw new ArgumentException($"Unknown theme or text size: {appearance}", nameof(appearance));
        }

        Change(s => s.Appearance = appearance);
    }

    private void Change(Action<Stored> change)
    {
        lock (_lock)
        {
            change(_stored);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(_stored, Json));
        }
    }

    // A missing or damaged file starts from no choices rather than stopping the app
    private static Stored Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Stored>(File.ReadAllText(path)) ?? new Stored() : new Stored();
        }
        catch (JsonException)
        {
            return new Stored();
        }
    }

    private sealed class Stored
    {
        public Dictionary<string, string> Categories { get; set; } = [];

        public Appearance? Appearance { get; set; }
    }
}
