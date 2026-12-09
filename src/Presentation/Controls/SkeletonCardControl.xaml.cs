using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinCarePro.Presentation.Controls;

/// <summary>
/// Skeleton Card shimmer placeholder control for smooth list loading states.
/// </summary>
public sealed partial class SkeletonCardControl : UserControl
{
    public SkeletonCardControl()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (WinCarePro.Shared.Animations.ReducedMotionHelper.AreAnimationsEnabled)
            {
                ShimmerPulseStoryboard.Begin();
            }
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("SkeletonCardControl.OnLoaded", ex);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ShimmerPulseStoryboard.Stop();
        }
        catch
        {
            // Ignore on teardown
        }
    }
}

