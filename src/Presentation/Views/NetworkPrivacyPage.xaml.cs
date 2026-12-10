using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinCarePro.Services;
using WinCarePro.ViewModels;

namespace WinCarePro.Views;

public sealed partial class NetworkPrivacyPage : Page, IDisposable
{
    public DefenderPrivacyViewModel PrivacyVm { get; }

    private string _activeTab = "network";
    private bool _networkLoaded;
    private bool _privacyLoaded;

    public NetworkPrivacyPage()
    {
        PrivacyVm = App.Services.GetRequiredService<DefenderPrivacyViewModel>();
        InitializeComponent();
        this.Unloaded += OnPageUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        string target = e.Parameter is string s && !string.IsNullOrWhiteSpace(s) ? s.ToLowerInvariant() : "network";
        SelectTab(target);
    }

    public void SelectTab(string tab)
    {
        if (_activeTab == "privacy" && tab != "privacy") PrivacyVm.Cancel();

        _activeTab = tab == "privacy" ? "privacy" : "network";

        var activeStyle = Application.Current.Resources["VibrantPrimaryButtonStyle"] as Style;
        var defaultStyle = Application.Current.Resources["DefaultButtonStyle"] as Style;

        if (BtnTabNetwork != null) BtnTabNetwork.Style = _activeTab == "network" ? activeStyle : defaultStyle;
        if (BtnTabPrivacy != null) BtnTabPrivacy.Style = _activeTab == "privacy" ? activeStyle : defaultStyle;

        if (NetworkFrame != null) NetworkFrame.Visibility = _activeTab == "network" ? Visibility.Visible : Visibility.Collapsed;
        if (PrivacyPanel != null) PrivacyPanel.Visibility = _activeTab == "privacy" ? Visibility.Visible : Visibility.Collapsed;

        UIElement? activePanel = _activeTab == "privacy" ? PrivacyPanel : NetworkFrame;
        if (activePanel != null) WinCarePro.Shared.Animations.FluidAnimationHelper.AnimateTabSwitch(activePanel);

        if (_activeTab == "network" && !_networkLoaded)
        {
            _networkLoaded = true;
            NetworkFrame?.Navigate(typeof(NetworkPage));
        }
        else if (_activeTab == "privacy" && !_privacyLoaded)
        {
            _privacyLoaded = true;
            _ = PrivacyVm.RefreshAsync();
        }

        TranslationManager.Instance.Translate(this);
    }

    private void OnTabNetworkClick(object sender, RoutedEventArgs e) => SelectTab("network");
    private void OnTabPrivacyClick(object sender, RoutedEventArgs e) => SelectTab("privacy");
    private async void OnRefreshPrivacyClick(object sender, RoutedEventArgs e) => await PrivacyVm.RefreshAsync();

    private async void OnAdvertisingIdToggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch ts && ts.IsOn != PrivacyVm.AdvertisingIdDisabled)
        {
            await PrivacyVm.ToggleAdvertisingIdAsync(ts.IsOn);
        }
    }

    private async void OnTailoredExperiencesToggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch ts && ts.IsOn != PrivacyVm.DiagnosticTelemetryMinimized)
        {
            await PrivacyVm.ToggleTailoredExperiencesAsync(ts.IsOn);
        }
    }

    public bool IsNotBusy(bool isBusy) => !isBusy;
    private void OnPageUnloaded(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        this.Unloaded -= OnPageUnloaded;
        PrivacyVm.Dispose();
        if (NetworkFrame?.Content is IDisposable d) d.Dispose();
    }
}
