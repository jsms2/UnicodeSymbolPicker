using System.IO;
using System.Text.Json;

namespace UnicodeSymbolPicker;

internal sealed class PickerSettings
{
    private readonly string file;

    public PickerSettings()
        : this(Path.Combine(ConfigurationDirectory.Path, "settings.json"))
    {
    }

    internal PickerSettings(string file)
    {
        this.file = file;
        try
        {
            if (File.Exists(file))
            {
                var saved = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(file));
                CloseToTray = saved?.CloseToTray ?? false;
                ShortcutEnabled = saved?.ShortcutEnabled ?? true;
                StartInTray = saved?.StartInTray ?? false;
                if (saved?.Shortcut is { IsValid: true } shortcut)
                    Shortcut = shortcut;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Use the default if the saved settings cannot be read.
        }
    }

    public bool CloseToTray { get; private set; }
    public RevealShortcut Shortcut { get; private set; } = RevealShortcut.Default;
    public bool ShortcutEnabled { get; private set; } = true;
    public bool StartInTray { get; private set; }

    public bool ShouldStartInTray(bool fromStartup) => fromStartup && CloseToTray && StartInTray;

    public bool SaveCloseToTray(bool value) => Save(new SettingsData(value, Shortcut, ShortcutEnabled, StartInTray));

    public bool SaveShortcut(RevealShortcut shortcut) => Save(new SettingsData(CloseToTray, shortcut, ShortcutEnabled, StartInTray));

    public bool SaveShortcutEnabled(bool enabled) => Save(new SettingsData(CloseToTray, Shortcut, enabled, StartInTray));

    public bool SaveStartInTray(bool value) => Save(new SettingsData(CloseToTray, Shortcut, ShortcutEnabled, value));

    private bool Save(SettingsData data)
    {
        string temporary = file + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(data));
            File.Move(temporary, file, overwrite: true);
            CloseToTray = data.CloseToTray;
            Shortcut = data.Shortcut;
            ShortcutEnabled = data.ShortcutEnabled ?? true;
            StartInTray = data.StartInTray;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed record SettingsData(bool CloseToTray, RevealShortcut Shortcut, bool? ShortcutEnabled, bool StartInTray);
}
