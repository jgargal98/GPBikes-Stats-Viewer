using System.Text.Json;
using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Choices;

/// <summary>Where the rider's choices are kept.</summary>
public sealed class UserChoicesOptions
{
    public string Path { get; set; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GpbStats", "choices.json");
}

/// <summary>
/// What the rider chose in the interface and the app remembers: for now, bike categories
/// set by hand. Kept as JSON next to the app's settings, written on every change.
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

    /// <summary>Sets a bike's category, or with null goes back to the one from its name.</summary>
    public void SetCategory(string bike, string? category)
    {
        lock (_lock)
        {
            if (category is null)
            {
                _stored.Categories.Remove(bike);
            }
            else
            {
                _stored.Categories[bike] = category;
            }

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
    }
}
