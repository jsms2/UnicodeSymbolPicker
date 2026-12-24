using System.Runtime.InteropServices;

namespace UnicodeSymbolPicker;

internal static class NativeMethods
{
    public const int ActivateMessage = 0x0006;
    public const int HotKeyMessage = 0x0312;
    public const int MouseActivate = 0x0021;
    public const int NoActivate = 3;
    private const int ExStyle = -20;
    private const int ExNoActivate = 0x08000000;
    private const uint InputKeyboard = 1;
    private const uint KeyUp = 0x0002;
    private const uint Unicode = 0x0004;
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivateWindow = 0x0010;

    public static void PreventActivation(nint window)
    {
        int style = GetWindowLong(window, ExStyle);
        SetWindowLong(window, ExStyle, style | ExNoActivate);
    }

    public static void MoveWindow(nint window, int left, int top)
    {
        SetWindowPos(window, 0, left, top, 0, 0, NoSize | NoZOrder | NoActivateWindow);
    }

    public static void MinimizeWindow(nint window) => ShowWindow(window, 7); // SW_SHOWMINNOACTIVE

    public static void RestoreWindow(nint window) => ShowWindow(window, 4); // SW_SHOWNOACTIVATE

    public static void RaiseWindow(nint window, bool topmost)
    {
        nint insertAfter = topmost ? -1 : 0; // HWND_TOPMOST or HWND_TOP
        SetWindowPos(window, insertAfter, 0, 0, 0, 0, NoMove | NoSize | NoActivateWindow);
    }

    public static bool RegisterRevealHotKey(nint window, int id, RevealShortcut shortcut)
    {
        const uint noRepeat = 0x4000;
        return RegisterHotKey(window, id, (uint)shortcut.Modifiers | noRepeat, shortcut.VirtualKey);
    }

    public static nint ForegroundWindow() => GetForegroundWindow();

    public static bool TryActivate(nint window) => SetForegroundWindow(window);

    public static string? SendText(nint target, string text)
    {
        if (Pressed(0x11) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C))
            return "请松开 Ctrl、Alt 或 Windows 键后重试。";

        var events = new Input[text.Length * 2];
        for (int i = 0; i < text.Length; i++)
        {
            events[2 * i] = UnicodeInput(text[i], Unicode);
            events[2 * i + 1] = UnicodeInput(text[i], Unicode | KeyUp);
        }

        if (GetForegroundWindow() != target)
            return "前台窗口已切换，请确认输入位置后重试。";
        return SendInput((uint)events.Length, events, Marshal.SizeOf<Input>()) == events.Length
            ? null : "发送失败。请确认目标应用可输入，且权限级别允许接收。";
    }

    private static bool Pressed(int key) => GetAsyncKeyState(key) < 0;

    private static Input UnicodeInput(char codeUnit, uint flags) => new()
    {
        Type = InputKeyboard,
        Data = new InputData
        {
            Keyboard = new KeyboardInput { ScanCode = codeUnit, Flags = flags }
        }
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        [FieldOffset(0)] public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(nint window, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y,
        int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int size);
}
