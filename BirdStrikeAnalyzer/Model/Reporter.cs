using System.Text.Json;
using Supabase.Postgrest.Attributes;

namespace BirdStrikeAnalyzer.Model;

/// <summary>Row mapping for public.reporters.</summary>
[Table("reporters")]
public sealed class Reporter : ObservableBaseModel
{
    [PrimaryKey("reporter_id")]
    [Column("reporter_id")]
    public Guid ReporterId { get; set; }

    [Column("first_name")] public string FirstName { get; set; } = string.Empty;
    [Column("last_name")] public string LastName { get; set; } = string.Empty;
    // Existing schema stores this as text; a JSON array in the text field holds multiple names.
    [Column("assigned_building")] public string AssignedBuildings { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public string FullName => string.Join(" ", new[] { FirstName, LastName }.Where(value => !string.IsNullOrWhiteSpace(value))).Trim();

    public static IReadOnlyList<string> ParseBuildingNames(string? storedValue)
    {
        if (string.IsNullOrWhiteSpace(storedValue)) return Array.Empty<string>();

        var value = storedValue.Trim();
        if (value.StartsWith("[", StringComparison.Ordinal))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<string>>(value);
                if (parsed is not null)
                    return parsed.Where(name => !string.IsNullOrWhiteSpace(name))
                        .Select(name => name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (JsonException)
            {
                // Treat existing non-JSON text as a single legacy building name.
            }
        }

        // Backward compatibility with existing rows that contain one plain building name.
        return new[] { value };
    }

    public static string? SerializeBuildingNames(IEnumerable<string>? buildingNames)
    {
        var names = buildingNames?
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();
        return names.Count == 0 ? null : JsonSerializer.Serialize(names);
    }
}