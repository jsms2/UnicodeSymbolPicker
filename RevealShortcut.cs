using System.Windows.Input;

namespace UnicodeSymbolPicker;

internal readonly record struct RevealShortcut(ModifierKeys Modifiers, Key Key)
{
    private const ModifierKeys SupportedModifiers =
        ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows;

    public static RevealShortcut Default => new(ModifierKeys.Control | ModifierKeys.Alt, Key.Space);
    internal uint VirtualKey => (uint)KeyInterop.VirtualKeyFromKey(Key);

    internal bool IsValid => Enum.IsDefined(Key) && Key != Key.F12
        && (Modifiers & ~SupportedModifiers) == 0 && !IsModifier(Key) && VirtualKey != 0
        && (Modifiers != ModifierKeys.None || Key is >= Key.F1 and <= Key.F24);

    public static bool IsModifier(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    internal string DisplayName
    {
        get
        {
            var parts = new List<string>();
            if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
            parts.Add(Key == Key.Space ? "空格" : new KeyConverter().ConvertToInvariantString(Key) ?? Key.ToString());
            return string.Join(" + ", parts);
        }
    }
}
