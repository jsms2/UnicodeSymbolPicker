using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace UnicodeSymbolPicker;

internal enum SymbolGroup
{
    All, Chinese, English, Special, Layout, Spaces, Greek, Math, Arrows, Box, Numbers, Marks, Other, Favorites
}

internal sealed record Symbol(int CodePoint, string Name, string ChineseName, string Aliases, SymbolGroup Group,
                              string Category, string PreviewOverride, bool IsDefaultIgnorable)
{
    public string Code => $"U+{CodePoint:X4}";
    public string Text => char.ConvertFromUtf32(CodePoint);
    public string Preview => PreviewOverride.Length != 0 ? PreviewOverride
        : Category.StartsWith('M') ? "◌" + Text : Text;
    public string SearchText { get; } = SymbolCatalog.Normalize($"{Name} {ChineseName} {Aliases.Replace('|', ' ')}");
    public string ChineseSearchName { get; } = SymbolCatalog.Normalize(ChineseName);
}

internal sealed class SymbolCatalog
{
    private readonly Symbol[] entries;
    private readonly Dictionary<int, Symbol> byCodePoint;

    private static readonly Dictionary<SymbolGroup, string> commonSymbols = new()
    {
        [SymbolGroup.Chinese] = "，。！？、：；（）【】《》〈〉「」『』“”‘’…—·￥",
        [SymbolGroup.English] = ".,!?:;'\u0022-–—()[]{}<>/\\@#&*_",
        [SymbolGroup.Special] = "©®™§¶†‡•★☆○●◇◆□■※℃℉",
        [SymbolGroup.Layout] = "\t\n\r\u2028\u2029\u200B\u200C\u200D",
        [SymbolGroup.Spaces] = " \u3000\u00A0\u202F\u2002\u2003\u2009\u200A\u200B\u200C\u200D\u2060\uFEFF",
        [SymbolGroup.Greek] = "αβγδεζηθικλμνξοπρστυφχψωΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ",
        [SymbolGroup.Math] = "±×÷≠≈≤≥∞√∑∏∫∂∆∇∈∉∪∩⊂⊆∅",
        [SymbolGroup.Arrows] = "←→↑↓↔↕↖↗↘↙⇒⇔↩↪",
        [SymbolGroup.Box] = "─│┌┐└┘├┤┬┴┼═║╔╗╚╝█▓▒░",
        [SymbolGroup.Numbers] = "0123456789①②③④⑤⑥⑦⑧⑨⑩½⅓¼",
    };

    public SymbolCatalog()
    {
        var translations = new Dictionary<int, string>();
        using (var names = new StreamReader(OpenResource("names-zh.tsv")))
        {
            while (names.ReadLine() is { } line)
            {
                string[] fields = line.Split('\t', 2);
                translations.Add(int.Parse(fields[0], NumberStyles.HexNumber), fields[1]);
            }
        }

        using Stream source = OpenResource("symbols.tsv.gz");
        using var reader = new StreamReader(new GZipStream(source, CompressionMode.Decompress));
        var symbols = new List<Symbol>();
        while (reader.ReadLine() is { } line)
        {
            string[] fields = line.Split('\t');
            int point = int.Parse(fields[0], NumberStyles.HexNumber);
            if (!translations.Remove(point, out string? chineseName) || string.IsNullOrWhiteSpace(chineseName))
                throw new InvalidDataException($"Missing Chinese name for U+{point:X4}.");
            symbols.Add(new Symbol(point, fields[1], chineseName, fields[2],
                Enum.Parse<SymbolGroup>(fields[3]), fields[4], fields[5], fields[6] == "1"));
        }
        if (translations.Count != 0)
            throw new InvalidDataException("The Chinese names include code points outside the catalog.");

        entries = symbols.ToArray();
        byCodePoint = entries.ToDictionary(symbol => symbol.CodePoint);
    }

    private static Stream OpenResource(string file) => typeof(SymbolCatalog).Assembly
        .GetManifestResourceStream($"UnicodeSymbolPicker.Data.{file}")
        ?? throw new InvalidOperationException($"Missing resource {file}.");

    public Symbol? Get(int codePoint) => byCodePoint.GetValueOrDefault(codePoint);

    public Symbol[] Browse(SymbolGroup group)
    {
        if (group == SymbolGroup.All)
            return entries;

        var first = new List<Symbol>();
        if (commonSymbols.TryGetValue(group, out string? common))
        {
            foreach (Rune rune in common.EnumerateRunes())
                if (Get(rune.Value) is { } symbol)
                    first.Add(symbol);
        }
        return first.Concat(entries.Where(symbol => symbol.Group == group
            || (group == SymbolGroup.Spaces && symbol.IsDefaultIgnorable))).Distinct().ToArray();
    }

    public Symbol[] Search(string query)
    {
        if (Rune.TryGetRuneAt(query, 0, out Rune literal) && literal.Utf16SequenceLength == query.Length
            && Get(literal.Value) is { } exact)
            return [exact];

        query = query.Trim();
        if (query.Length == 0)
            return [];

        string[] prefixes = ["U+", "0x", "\\u"];
        if (prefixes.Any(prefix => query.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            return LookupHex(query.AsSpan(2)) is { } explicitMatch ? [explicitMatch] : [];

        Symbol? hexMatch = null;
        if (query.Length is >= 4 and <= 6 && query.All(char.IsAsciiHexDigit))
        {
            hexMatch = LookupHex(query);
            if (query.Any(char.IsAsciiDigit))
                return hexMatch is null ? [] : [hexMatch];
        }

        string nameQuery = Normalize(query);
        string[] words = nameQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return hexMatch is null ? [] : [hexMatch];

        var byName = entries.Where(symbol =>
                words.All(word => symbol.SearchText.Contains(word, StringComparison.Ordinal)))
            .OrderByDescending(symbol => Normalize(symbol.Name) == nameQuery
                || symbol.ChineseSearchName == nameQuery
                || symbol.Aliases.Split('|').Any(alias => Normalize(alias) == nameQuery))
            .ThenByDescending(symbol => symbol.SearchText.StartsWith(nameQuery, StringComparison.Ordinal));
        return hexMatch is null ? byName.ToArray() : byName.Prepend(hexMatch).Distinct().ToArray();
    }

    private Symbol? LookupHex(ReadOnlySpan<char> code) =>
        code.Length is >= 1 and <= 6 && int.TryParse(code, NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture, out int point) ? Get(point) : null;

    internal static string Normalize(string name) =>
        string.Join(' ', name.Replace('-', ' ').Replace('_', ' ')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
