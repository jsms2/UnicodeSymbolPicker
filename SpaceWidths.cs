using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UnicodeSymbolPicker;

internal static class SpaceWidths
{
    private const double ReferenceSize = 16;
    private static readonly Typeface ReferenceFont = new("Segoe UI");

    public static string? Measure(Symbol symbol)
    {
        if (symbol.IsDefaultIgnorable)
            return "0 em";
        if (symbol.Group != SymbolGroup.Spaces)
            return null;

        // Include the trailing space in the advance and use ideal metrics independent of monitor DPI.
        var text = new FormattedText(symbol.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            ReferenceFont, ReferenceSize, Brushes.Black, null, TextFormattingMode.Ideal, 1);
        double width = text.WidthIncludingTrailingWhitespace / ReferenceSize;
        return width.ToString("0.###", CultureInfo.InvariantCulture) + " em";
    }

    public static string? NominalWidth(int point) => point switch
    {
        0x2000 or 0x2002 => "1/2 em",
        0x2001 or 0x2003 or 0x3000 => "1 em",
        0x2004 => "1/3 em",
        0x2005 => "1/4 em",
        0x2006 => "1/6 em",
        0x2007 => "等宽数字的宽度",
        0x2008 => "句点的宽度",
        0x205F => "4/18 em",
        _ => null,
    };
}
