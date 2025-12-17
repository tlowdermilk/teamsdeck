using System.Threading;
using System.Windows;

namespace TeamsDeckBridge;

/// <summary>
/// Application entry point.
/// </summary>
public partial class App : Application
{
    private static Mutex? _mutex;
    private const string MutexName = "TeamsDeckBridge_SingleInstance";

    protected override void OnStartup(StartupEventArgs e)
    {
        // Ensure single instance
        _mutex = new Mutex(true, MutexName, out bool createdNew);

        if (!createdNew)
        {
            MessageBox.Show("TeamsDeck Bridge is already running.", "TeamsDeck Bridge",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
