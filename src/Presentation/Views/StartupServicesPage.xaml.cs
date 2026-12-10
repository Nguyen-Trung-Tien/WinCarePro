using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinCarePro.Engines;
using WinCarePro.Services;
using WinCarePro.ViewModels;

namespace WinCarePro.Views;

public sealed partial class StartupServicesPage : Page, IDisposable
{
    public StartupViewModel StartupVm { get; }
    public ServicesViewModel ServicesVm { get; }

    private string _activeTab = "startup";
    private bool _startupLoaded;
    private bool _servicesLoaded;

    public StartupServicesPage()
    {
        StartupVm = App.Services.GetRequiredService<StartupViewModel>();
        ServicesVm = App.Services.GetRequiredService<ServicesViewModel>();
        InitializeComponent();
        this.Unloaded += OnPageUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        string target = e.Parameter is string s && !string.IsNullOrWhiteSpace(s) ? s.ToLowerInvariant() : "startup";
        SelectTab(target);
    }

    public void SelectTab(string tab)
    {
        if (_activeTab == "startup" && tab != "startup") StartupVm.Cancel();
        if (_activeTab == "services" && tab != "services") ServicesVm.Cancel();

        _activeTab = tab == "services" ? "services" : "startup";

        var activeStyle = Application.Current.Resources["VibrantPrimaryButtonStyle"] as Style;
        var defaultStyle = Application.Current.Resources["DefaultButtonStyle"] as Style;

        if (BtnTabStartup != null) BtnTabStartup.Style = _activeTab == "startup" ? activeStyle : defaultStyle;
        if (BtnTabServices != null) BtnTabServices.Style = _activeTab == "services" ? activeStyle : defaultStyle;

        if (StartupPanel != null) StartupPanel.Visibility = _activeTab == "startup" ? Visibility.Visible : Visibility.Collapsed;
        if (ServicesPanel != null) ServicesPanel.Visibility = _activeTab == "services" ? Visibility.Visible : Visibility.Collapsed;

        UIElement? activePanel = _activeTab == "services" ? ServicesPanel : StartupPanel;
        if (activePanel != null) WinCarePro.Shared.Animations.FluidAnimationHelper.AnimateTabSwitch(activePanel);

        if (_activeTab == "startup" && !_startupLoaded)
        {
            _startupLoaded = true;
            _ = StartupVm.LoadAsync();
        }
        else if (_activeTab == "services" && !_servicesLoaded)
        {
            _servicesLoaded = true;
            _ = ServicesVm.LoadAsync();
        }

        TranslationManager.Instance.Translate(this);
    }

    private void OnTabStartupClick(object sender, RoutedEventArgs e) => SelectTab("startup");
    private void OnTabServicesClick(object sender, RoutedEventArgs e) => SelectTab("services");
    private async void OnRefreshStartupClick(object sender, RoutedEventArgs e) => await StartupVm.LoadAsync();
    private async void OnRefreshServicesClick(object sender, RoutedEventArgs e) => await ServicesVm.LoadAsync();

    private async void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch ts && ts.Tag is StartupItemInfo item && ts.IsOn != item.IsEnabled)
        {
            await StartupVm.ToggleAsync(item, ts.IsOn);
        }
    }

    public bool IsNotBusy(bool isBusy) => !isBusy;

    private void OnPageUnloaded(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        this.Unloaded -= OnPageUnloaded;
        StartupVm.Dispose();
        ServicesVm.Dispose();
    }
}
