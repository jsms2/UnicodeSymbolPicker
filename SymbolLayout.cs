using System.IO;
using System.Text.Json;

namespace UnicodeSymbolPicker;

internal sealed class SymbolLayout
{
    private readonly string file;
    private readonly HashSet<int> supported;
    private LayoutData data = new([], []);

    public SymbolLayout(SymbolCatalog catalog)
        : this(catalog, Path.Combine(ConfigurationDirectory.Path, "layout.json"))
    {
    }

    internal SymbolLayout(SymbolCatalog catalog, string file)
    {
        this.file = file;
        supported = catalog.Browse(SymbolGroup.All).Select(symbol => symbol.CodePoint).ToHashSet();
        try
        {
            if (File.Exists(file))
            {
                var saved = JsonSerializer.Deserialize<LayoutData>(File.ReadAllText(file));
                data = new LayoutData(Clean(saved?.Favorites ?? []),
                    (saved?.Orders ?? []).ToDictionary(pair => pair.Key, pair => Clean(pair.Value ?? [])));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Keep a usable default layout if a local configuration is damaged.
        }
    }

    public IReadOnlyList<int> Favorites => data.Favorites;
    public bool IsFavorite(int point) => data.Favorites.Contains(point);

    public bool ToggleFavorite(int point)
    {
        if (!supported.Contains(point))
            return false;
        int[] favorites = IsFavorite(point)
            ? data.Favorites.Where(value => value != point).ToArray()
            : [.. data.Favorites, point];
        return Save(data with { Favorites = favorites });
    }

    public SymbolPreview[] ApplyOrder(string key, IEnumerable<SymbolPreview> items)
    {
        var available = items.ToDictionary(item => item.Symbol.CodePoint);
        int[] order = key == "Favorites" ? data.Favorites : data.Orders.GetValueOrDefault(key, []);
        var result = new List<SymbolPreview>(available.Count);
        foreach (int point in order)
            if (available.Remove(point, out SymbolPreview? item))
                result.Add(item);
        result.AddRange(available.Values);
        return result.ToArray();
    }

    public bool SaveOrder(string key, IEnumerable<int> reordered, IEnumerable<int> fullOrder)
    {
        int[] visible = Clean(reordered.ToArray());
        int[] baseline = Clean(fullOrder.ToArray());
        var included = visible.ToHashSet();
        int index = 0;
        // Reordering filtered results leaves the slots of the hidden characters intact.
        int[] merged = baseline.Select(point => included.Contains(point) ? visible[index++] : point).ToArray();
        if (index != visible.Length)
            return false;

        if (key == "Favorites")
            return Save(data with { Favorites = merged });
        var orders = new Dictionary<string, int[]>(data.Orders) { [key] = merged };
        return Save(data with { Orders = orders });
    }

    public bool ResetOrdinaryOrders() => Save(data with { Orders = [] });

    private int[] Clean(int[] points) => points.Where(supported.Contains).Distinct().ToArray();

    private bool Save(LayoutData updated)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(updated));
            File.Move(file + ".tmp", file, overwrite: true);
            data = updated;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed record LayoutData(int[] Favorites, Dictionary<string, int[]> Orders);
}
