using System.IO;

namespace UnicodeSymbolPicker;

internal static class ConfigurationDirectory
{
    public static string Path { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UnicodeSymbolPicker");
}
