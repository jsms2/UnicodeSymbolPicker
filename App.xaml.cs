using System.Threading;
using System.Windows;

namespace UnicodeSymbolPicker;

public partial class App : Application
{
    private Mutex? instanceLock;
    private EventWaitHandle? revealRequest;
    private RegisteredWaitHandle? revealWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool fromStartup = e.Args.Contains(StartupRegistration.LaunchArgument, StringComparer.OrdinalIgnoreCase);
        revealRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\UnicodeSymbolPicker.Reveal");
        instanceLock = new Mutex(false, @"Local\UnicodeSymbolPicker", out bool firstInstance);
        if (!firstInstance)
        {
            if (!fromStartup)
                revealRequest.Set();
            Shutdown();
            return;
        }

        var panel = new MainWindow();
        MainWindow = panel;
        panel.Open(fromStartup);
        revealWait = ThreadPool.RegisterWaitForSingleObject(revealRequest,
            (_, _) => Dispatcher.InvokeAsync(() => panel.Open(fromStartup: false)),
            null, Timeout.Infinite, executeOnlyOnce: false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        revealWait?.Unregister(null);
        revealRequest?.Dispose();
        instanceLock?.Dispose();
        base.OnExit(e);
    }
}
