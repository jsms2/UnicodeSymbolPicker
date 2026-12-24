using System.Drawing;
using System.IO;
using System.Windows;
using Forms = System.Windows.Forms;

namespace UnicodeSymbolPicker;

internal sealed class TrayIcon : IDisposable
{
    private readonly Stream source;
    private readonly Icon image;
    private readonly Forms.ContextMenuStrip menu;
    private readonly Forms.NotifyIcon notifyIcon;

    public TrayIcon(Action show, Action exit)
    {
        var iconUri = new Uri("/UnicodeSymbolPicker;component/Assets/SymbolPicker.ico", UriKind.Relative);
        source = Application.GetResourceStream(iconUri)?.Stream
            ?? throw new FileNotFoundException("The tray icon resource is missing.");
        image = new Icon(source, Forms.SystemInformation.SmallIconSize);
        menu = new Forms.ContextMenuStrip();
        menu.Items.Add("显示面板", null, (_, _) => show());
        menu.Items.Add("退出", null, (_, _) => exit());
        notifyIcon = new Forms.NotifyIcon
        {
            Icon = image,
            Text = "Unicode 符号输入器",
            ContextMenuStrip = menu,
        };
        notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                show();
        };
    }

    public bool Visible
    {
        set => notifyIcon.Visible = value;
    }

    public void Dispose()
    {
        notifyIcon.Dispose();
        menu.Dispose();
        image.Dispose();
        source.Dispose();
    }
}
