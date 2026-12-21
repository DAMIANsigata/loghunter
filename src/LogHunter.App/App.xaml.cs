using System.Windows;
using System.Windows.Threading;
using LogHunter.App.Services;
using LogHunter.Core;

namespace LogHunter.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) Log.Error("Unhandled exception", ex);
        };

        try
        {
            AppServices.Initialize();
        }
        catch (Exception ex)
        {
            Log.Error("Startup failed", ex);
            MessageBox.Show(
                "LogHunter could not start because its local data store could not be opened.\n\n" + ex.Message +
                "\n\nTry restarting the application. If the problem persists, rename the folder %LOCALAPPDATA%\\LogHunter and start again.",
                "LogHunter", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unhandled UI exception", e.Exception);
        MessageBox.Show(
            "An unexpected error occurred:\n\n" + e.Exception.Message +
            "\n\nThe error was written to the log file in %LOCALAPPDATA%\\LogHunter\\logs. LogHunter will try to continue.",
            "LogHunter", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
