using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinCarePro.Services;

namespace WinCarePro.Views;

public sealed partial class AppsUpdatesPage : Page, IDisposable
{
    private string _activeTab = "uninstall";
    private bool _uninstallLoaded;
    private bool _updaterLoaded;

    public AppsUpdatesPage()
    {
        InitializeComponent();
        this.Unloaded += OnPageUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        string target = e.Parameter is string s && !string.IsNullOrWhiteSpace(s) ? s.ToLowerInvariant() : "uninstall";
        SelectTab(target);
    }

    public void SelectTab(string tab)
    {
        _activeTab = tab == "updater" ? "updater" : "uninstall";

        var activeStyle = Application.Current.Resources["VibrantPrimaryButtonStyle"] as Style;
        var defaultStyle = Application.Current.Resources["DefaultButtonStyle"] as Style;

        if (BtnTabUninstall != null) BtnTabUninstall.Style = _activeTab == "uninstall" ? activeStyle : defaultStyle;
        if (BtnTabUpdater != null) BtnTabUpdater.Style = _activeTab == "updater" ? activeStyle : defaultStyle;

        if (UninstallFrame != null) UninstallFrame.Visibility = _activeTab == "uninstall" ? Visibility.Visible : Visibility.Collapsed;
        if (UpdaterFrame != null) UpdaterFrame.Visibility = _activeTab == "updater" ? Visibility.Visible : Visibility.Collapsed;

        if (_activeTab == "uninstall" && !_uninstallLoaded)
        {
            _uninstallLoaded = true;
            UninstallFrame?.Navigate(typeof(UninstallPage));
        }
        else if (_activeTab == "updater")
        {
            if (!_updaterLoaded)
            {
                _updaterLoaded = true;
                UpdaterFrame?.Navigate(typeof(UpdaterPage));
            }
            else if (UpdaterFrame?.Content is UpdaterPage updaterPage)
            {
                updaterPage.ViewModel.Initialize();
            }
        }

        TranslationManager.Instance.Translate(this);
    }

    private void OnTabUninstallClick(object sender, RoutedEventArgs e) => SelectTab("uninstall");
    private void OnTabUpdaterClick(object sender, RoutedEventArgs e) => SelectTab("updater");
    private void OnPageUnloaded(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        this.Unloaded -= OnPageUnloaded;
        if (UninstallFrame?.Content is IDisposable d0) d0.Dispose();
        if (UpdaterFrame?.Content is IDisposable d1) d1.Dispose();
    }
}
