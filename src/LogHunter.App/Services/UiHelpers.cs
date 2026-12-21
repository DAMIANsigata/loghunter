using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LogHunter.App.Services;
using LogHunter.Core;

namespace LogHunter.App.Controls;

/// <summary>Overlay shown on Pro pages while the Free edition is active.</summary>
public sealed class ProGate : Border
{
    public ProGate(string featureTitle, string description)
    {
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x12, 0x20));
        CornerRadius = new CornerRadius(10);
        Padding = new Thickness(28);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;

        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 560
        };
        panel.Children.Add(new TextBlock
        {
            Text = "\uE72E",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 34,
            Foreground = new SolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 14)
        });
        panel.Children.Add(new TextBlock
        {
            Text = featureTitle,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        });
        panel.Children.Add(new TextBlock
        {
            Text = description,
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 12, 0, 0)
        });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
        var upgrade = new Button { Content = "See Pro plans", Style = (Style)Application.Current.FindResource("AccentButton"), Padding = new Thickness(20, 9, 20, 9) };
        upgrade.Click += (_, _) => AppServices.RequestUpgrade();
        var key = new Button { Content = "I already have a key", Style = (Style)Application.Current.FindResource("SecondaryButton"), Margin = new Thickness(10, 0, 0, 0) };
        key.Click += (_, _) => AppServices.RequestUpgrade();
        buttons.Children.Add(upgrade);
        buttons.Children.Add(key);
        panel.Children.Add(buttons);

        panel.Children.Add(new TextBlock
        {
            Text = "LogHunter continues to work in Free mode at any time.",
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 18, 0, 0)
        });

        Child = panel;
    }
}

public static class UiHelpers
{
    public static Window? Owner => Application.Current?.MainWindow;

    public static void Info(string message, string title = "LogHunter") =>
        MessageBox.Show(Owner!, message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(string message, string title = "LogHunter") =>
        MessageBox.Show(Owner!, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    public static bool Confirm(string message, string title = "LogHunter") =>
        MessageBox.Show(Owner!, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static string? SaveFile(string title, string filter, string defaultName)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { Title = title, Filter = filter, FileName = defaultName, OverwritePrompt = true };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public static string? OpenFile(string title, string filter)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public static void RevealInExplorer(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            else if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            }
            else
            {
                var dir = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Could not open Explorer: " + ex.Message);
        }
    }

    public static Brush Brush(string resourceKey) => (Brush)Application.Current.FindResource(resourceKey);
}
