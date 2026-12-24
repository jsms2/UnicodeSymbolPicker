using System.IO;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace UnicodeSymbolPicker;

internal sealed record SymbolPreview(Symbol Symbol, FontFamily Font, string Glyph, bool HasPreview,
                                     string? Width = null) : INotifyPropertyChanged
{
    private bool isFavorite;
    public bool IsFavorite
    {
        get => isFavorite;
        set
        {
            if (isFavorite == value)
                return;
            isFavorite = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFavorite)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public string AccessibleName => $"{Symbol.Code}  {Symbol.ChineseName}  {Symbol.Name}";
    public bool IsLabel => Symbol.PreviewOverride.Length != 0 || !HasPreview;
    public string TileDetail => Width ?? Symbol.Code;
    public string NameDetails
    {
        get
        {
            string details = AccessibleName;
            if (Symbol.Aliases.Length != 0)
                details += "\n" + Symbol.Aliases.Replace("|", " · ");
            if (Width is not null)
            {
                details += Symbol.IsDefaultIgnorable
                    ? $"\n独立宽度 {Width}，排版效果取决于上下文"
                    : $"\n参考宽度 {Width}（Segoe UI，可使用系统回退字体）";
                if (SpaceWidths.NominalWidth(Symbol.CodePoint) is { } nominal)
                    details += $"\n标称宽度 {nominal}";
            }
            return details;
        }
    }
}

internal sealed class SymbolPreviews
{
    private static readonly FontFamily LabelFont = new("Segoe UI, Microsoft YaHei UI");
    private readonly Dictionary<int, SymbolPreview> previews = [];

    public SymbolPreviews(IEnumerable<Symbol> entries)
    {
        var pending = new Dictionary<int, Symbol>();
        foreach (Symbol symbol in entries)
        {
            if (symbol.PreviewOverride.Length == 0)
                pending.Add(symbol.CodePoint, symbol);
            else
                previews.Add(symbol.CodePoint, new(symbol, LabelFont, symbol.PreviewOverride, true,
                    SpaceWidths.Measure(symbol)));
        }

        string[] preferred =
        [
            "Segoe UI Symbol", "Cambria Math", "Segoe UI", "Microsoft YaHei UI",
            "SimSun", "Arial", "Segoe UI Historic",
        ];
        var families = preferred.Select(name => new FontFamily(name)).Concat(Fonts.SystemFontFamilies)
            .DistinctBy(family => family.Source, StringComparer.OrdinalIgnoreCase);
        foreach (FontFamily family in families)
        {
            if (pending.Count == 0)
                break;
            foreach (var (point, glyph) in CharacterMap(family))
                if (glyph != 0 && pending.Remove(point, out Symbol? symbol))
                    previews.Add(point, new(symbol, family, symbol.Preview, true));
        }

        foreach (var (point, symbol) in pending)
            previews.Add(point, new(symbol, LabelFont, "无字形", false));
    }

    public SymbolPreview Get(Symbol symbol) => previews[symbol.CodePoint];

    private static IEnumerable<KeyValuePair<int, ushort>> CharacterMap(FontFamily family)
    {
        try
        {
            var typeface = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            return typeface.TryGetGlyphTypeface(out GlyphTypeface glyphTypeface)
                ? glyphTypeface.CharacterToGlyphMap : [];
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or FileFormatException)
        {
            return [];
        }
    }
}
