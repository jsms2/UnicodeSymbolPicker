using System.IO;
using System.Text.Json;

namespace UnicodeSymbolPicker;

internal sealed class RecentSymbols
{
    public const int Capacity = 30;

    private readonly string file = Path.Combine(ConfigurationDirectory.Path, "recent.json");

    private readonly List<int> points = [];
    public IReadOnlyList<int> CodePoints => points;

    public RecentSymbols(SymbolCatalog catalog)
    {
        try
        {
            if (File.Exists(file))
            {
                int[] saved = JsonSerializer.Deserialize<int[]>(File.ReadAllText(file)) ?? [];
                points.AddRange(saved.Where(point => catalog.Get(point) is not null)
                    .Distinct().Take(Capacity));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Start with an empty history if the local data cannot be read.
        }
    }

    public bool Record(int point)
    {
        points.Remove(point);
        points.Insert(0, point);
        if (points.Count > Capacity)
            points.RemoveAt(Capacity);

        string temporary = file + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(points));
            File.Move(temporary, file, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The in-memory history remains available for this session.
            return false;
        }
    }
}
