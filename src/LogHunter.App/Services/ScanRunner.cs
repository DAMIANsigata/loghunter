using System.Windows;
using LogHunter.Core;
using LogHunter.Core.Models;
using LogHunter.Core.Scanning;

namespace LogHunter.App.Services;

/// <summary>Runs a scan with progress reporting in the MainWindow status bar.</summary>
public static class ScanRunner
{
    private static bool _running;

    public static bool IsRunning => _running;

    public static async Task<ScanResult?> RunAsync(int rangeHours, Action<ScanProgress>? onProgress = null)
    {
        if (_running) return null;
        _running = true;
        var window = Application.Current?.MainWindow as MainWindow;
        var settings = AppServices.Settings;
        var options = new ScanOptions
        {
            Channels = settings.Channels,
            FromUtc = DateTime.UtcNow.AddHours(-Math.Max(1, rangeHours)),
            ToUtc = DateTime.UtcNow,
            MaxEventsPerChannel = settings.MaxEventsPerChannel,
            IncludePro = AppServices.IsPro
        };

        var dispatcher = Application.Current?.Dispatcher;
        EventHandler<ScanProgress> handler = (_, p) =>
        {
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(() => onProgress?.Invoke(p)));
            }
            else
            {
                onProgress?.Invoke(p);
            }
            window?.SetStatus(p.Message);
        };

        AppServices.Scans.Progress += handler;
        window?.SetBusy(true, "Starting scan…");
        try
        {
            return await Task.Run(() => AppServices.Scans.RunAsync(options));
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Log.Error("Scan failed", ex);
            AppServices.Toast("The scan failed: " + ex.Message, Severity.High);
            return null;
        }
        finally
        {
            AppServices.Scans.Progress -= handler;
            window?.SetBusy(false);
            _running = false;
        }
    }
}
