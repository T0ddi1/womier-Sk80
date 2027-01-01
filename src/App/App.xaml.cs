using System.Windows;
using SK80.Core;

namespace SK80.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, x) =>
        {
            MessageBox.Show(L.Cap(x.Exception.Message), "SK80 Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
            x.Handled = true;
        };
        if (e.Args.Contains("--acertar-relogio")) { SyncClockAndExit(); return; }
        L.Use(Store.Current.Language);
        new MainWindow().Show();
    }

    /// <summary>Usado ao iniciar o Windows: acerta o relógio da telinha e sai, sem ficar na memória.</summary>
    async void SyncClockAndExit()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        for (int i = 0; i < 6; i++)
        {
            try { await Device.Run(k => k.SyncClock(DateTime.Now)); break; }
            catch (KeyboardException) { await Task.Delay(5000); } // o USB pode demorar a aparecer
        }
        Shutdown();
    }
}
