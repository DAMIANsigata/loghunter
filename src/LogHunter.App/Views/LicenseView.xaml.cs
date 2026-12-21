using LogHunter.App.Controls;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LogHunter.App.Services;
using LogHunter.Core;
using LogHunter.Core.Licensing;
using LogHunter.Core.Models;
using LogHunter.Core.Pricing;

namespace LogHunter.App.Views;

public partial class LicenseView : UserControl, IPage, IRefreshable
{
    public string Title => "License";
    public string Subtitle => "Activation, devices and plans";

    public LicenseView()
    {
        InitializeComponent();
        AppServices.License.StateChanged += _ => Dispatcher.Invoke(RefreshState);
    }

    public void OnNavigated()
    {
        RefreshState();
        RebuildPlans();
        _ = RefreshPricingFromServerAsync();
    }

    private void RefreshState()
    {
        var state = AppServices.License.State;
        StatusTitle.Text = state.IsPro
            ? (state.Tier == LicenseTier.ProLifetime ? "LogHunter Pro Lifetime" : "LogHunter Pro Subscription")
            : "Free edition";
        StatusTitle.Foreground = state.IsPro ? (Brush)FindResource("ProBrush") : (Brush)FindResource("TextPrimaryBrush");
        StatusMessage.Text = state.StatusMessage;

        LicenseIdText.Text = string.IsNullOrEmpty(state.LicenseId) ? "—" : state.LicenseId!;
        KeyText.Text = string.IsNullOrEmpty(state.LicenseKeyMasked) ? "—" : state.LicenseKeyMasked!;
        EmailText.Text = string.IsNullOrEmpty(state.Email) ? "—" : state.Email!;
        DevicesText.Text = state.MaxDevices > 0 ? $"{state.DevicesActive ?? 0} of {state.MaxDevices} active" : "—";
        ExpiresText.Text = state.SubscriptionExpiresUtc.HasValue ? state.SubscriptionExpiresUtc.Value.LocalDateTime.ToString("yyyy-MM-dd HH:mm") : "—";
        GraceText.Text = state.GraceUntilUtc.HasValue ? state.GraceUntilUtc.Value.LocalDateTime.ToString("yyyy-MM-dd HH:mm") : "—";
        DeviceText.Text = $"{Environment.MachineName} · {AppServices.License.DeviceId[..12]}…";
        ValidatedText.Text = state.LastValidatedUtc.HasValue ? state.LastValidatedUtc.Value.LocalDateTime.ToString("yyyy-MM-dd HH:mm") : "—";
        DeactivateButton.Visibility = state.LicenseId != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task RefreshPricingFromServerAsync()
    {
        try
        {
            await AppServices.Pricing.RefreshAsync();
            RebuildPlans();
        }
        catch (Exception ex)
        {
            Log.Warn("Pricing refresh failed: " + ex.Message);
        }
    }

    private void RebuildPlans()
    {
        var config = AppServices.Pricing.Current;
        PlansPanel.Children.Clear();

        foreach (var plan in config.Plans)
        {
            var isCurrent = (plan.Edition == "free" && !AppServices.IsPro) ||
                            (plan.Edition == "pro" && AppServices.IsPro &&
                             ((plan.Interval == "one_time" && AppServices.License.State.Tier == LicenseTier.ProLifetime) ||
                              (plan.Interval != "one_time" && AppServices.License.State.Tier == LicenseTier.ProSubscription)));

            var card = new Border
            {
                Width = 250,
                Margin = new Thickness(0, 0, 12, 12),
                Padding = new Thickness(16),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(isCurrent ? 2 : 1),
                BorderBrush = isCurrent ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("BorderBrush"),
                Background = isCurrent ? new SolidColorBrush(Color.FromRgb(0x13, 0x26, 0x40)) : (Brush)FindResource("CardBrush")
            };

            var panel = new StackPanel();
            var header = new DockPanel();
            header.Children.Add(new TextBlock { Text = plan.Name, FontSize = 15, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(plan.Badge))
            {
                var badge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x23, 0x50)),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6, 1, 6, 1),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Child = new TextBlock { Text = plan.Badge, FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0xB5, 0xFD)), FontWeight = FontWeights.SemiBold }
                };
                DockPanel.SetDock(badge, Dock.Right);
                header.Children.Insert(0, badge);
            }
            panel.Children.Add(header);

            var price = PricingService.FormatPrice(config, plan);
            var billing = PricingService.FormatBilling(plan);
            panel.Children.Add(new TextBlock { Text = price + billing, FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0), Foreground = (Brush)FindResource("TextPrimaryBrush") });
            panel.Children.Add(new TextBlock { Text = plan.Tagline, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("TextSecondaryBrush"), Margin = new Thickness(0, 4, 0, 10) });

            foreach (var feature in plan.Features.Take(7))
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                row.Children.Add(new TextBlock { Text = "\uE73E", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Foreground = (Brush)FindResource("SuccessBrush"), Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Top });
                row.Children.Add(new TextBlock { Text = feature, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("TextSecondaryBrush") });
                panel.Children.Add(row);
            }

            var button = new Button
            {
                Margin = new Thickness(0, 12, 0, 0),
                Style = (Style)FindResource(isCurrent ? "SecondaryButton" : "AccentButton"),
                IsEnabled = !isCurrent,
                Content = isCurrent ? "Current plan" : plan.Edition == "free" ? "Free forever" : "Buy now"
            };
            button.Click += (_, _) => OpenCheckout(plan);
            panel.Children.Add(button);

            card.Child = panel;
            PlansPanel.Children.Add(card);
        }

        FeatureList.ItemsSource = config.Features.Select(f => new FeatureRowView
        {
            Name = f.Name,
            FreeMark = f.Free ? "✓" : "—",
            ProMark = f.Pro ? "✓" : "—"
        }).ToList();

        PricingNoteText.Text = config.PriceNote;
        MerchantNoteText.Text = config.MerchantNote;
    }

    public sealed class FeatureRowView
    {
        public string Name { get; init; } = "";
        public string FreeMark { get; init; } = "";
        public string ProMark { get; init; } = "";
    }

    private static void OpenCheckout(PricingPlan plan)
    {
        if (plan.Price <= 0) return;
        var url = !string.IsNullOrWhiteSpace(plan.CheckoutUrl) ? plan.CheckoutUrl : AppInfo.PricingUrl;
        AppServices.OpenUrl(url);
    }

    private async void Activate_Click(object sender, RoutedEventArgs e)
    {
        var key = KeyBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            ShowActivation("Enter the license key you received after purchase.", false);
            return;
        }
        ActivateButton.IsEnabled = false;
        ShowActivation("Contacting the licensing server…", true);
        try
        {
            var result = await AppServices.License.ActivateAsync(key);
            ShowActivation(result.Message, result.Ok);
            if (result.Ok)
            {
                KeyBox.Text = "";
                RefreshState();
                RebuildPlans();
            }
        }
        finally
        {
            ActivateButton.IsEnabled = true;
        }
    }

    private void ShowActivation(string message, bool positive)
    {
        ActivationResult.Text = message;
        ActivationResult.Foreground = positive ? (Brush)FindResource("SuccessBrush") : (Brush)FindResource("WarningBrush");
    }

    private async void Validate_Click(object sender, RoutedEventArgs e)
    {
        var result = await AppServices.License.ValidateAsync();
        ShowActivation(result.Message, result.Ok);
        RefreshState();
    }

    private async void Deactivate_Click(object sender, RoutedEventArgs e)
    {
        if (!UiHelpers.Confirm("Deactivate LogHunter on this device?\n\nThe device slot is released so you can activate another PC. You can activate this device again at any time.")) return;
        var result = await AppServices.License.DeactivateAsync();
        ShowActivation(result.Message, result.Ok);
        RefreshState();
        RebuildPlans();
    }

    private async void RefreshPricing_Click(object sender, RoutedEventArgs e)
    {
        await RefreshPricingFromServerAsync();
        AppServices.Toast("Pricing refreshed.");
    }

    private void Privacy_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppConfig.PrivacyPolicyUrl);
    private void Terms_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppConfig.TermsUrl);
    private void Support_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl("mailto:" + AppConfig.SupportEmail);
}
