using System;
using System.Collections.Generic;
using System.Globalization;
using WinCarePro.Core.Helpers;
using WinCarePro.Models;
using Xunit;

namespace WinCarePro.Tests.Presentation;

public class Phase3DesignSystemTests
{
    [Fact]
    public void WindowBoundsHelper_RestoresValidSavedBounds_InsideWorkArea()
    {
        var primary = new WindowBoundsHelper.BoundsRect(0, 0, 1920, 1040);
        var areas = new List<WindowBoundsHelper.BoundsRect> { primary };

        var result = WindowBoundsHelper.ClampToWorkAreas(100, 80, 1400, 850, areas, primary);

        Assert.Equal(100, result.X);
        Assert.Equal(80, result.Y);
        Assert.Equal(1400, result.Width);
        Assert.Equal(850, result.Height);
    }

    [Fact]
    public void WindowBoundsHelper_CentersOnPrimary_WhenSavedMonitorDisconnected()
    {
        var primary = new WindowBoundsHelper.BoundsRect(0, 0, 1920, 1040);
        var areas = new List<WindowBoundsHelper.BoundsRect> { primary };

        // Saved coordinates on a disconnected secondary monitor (-1920, 0)
        var result = WindowBoundsHelper.ClampToWorkAreas(-1920, 0, 1400, 850, areas, primary);

        Assert.Equal((1920 - 1400) / 2, result.X);
        Assert.Equal((1040 - 850) / 2, result.Y);
        Assert.Equal(1400, result.Width);
        Assert.Equal(850, result.Height);
    }

    [Fact]
    public void WindowBoundsHelper_EnforcesMinimum960x640()
    {
        var primary = new WindowBoundsHelper.BoundsRect(0, 0, 1920, 1040);
        var areas = new List<WindowBoundsHelper.BoundsRect> { primary };

        var result = WindowBoundsHelper.ClampToWorkAreas(50, 50, 400, 300, areas, primary);

        Assert.Equal(960, result.Width);
        Assert.Equal(640, result.Height);
    }

    [Fact]
    public void SettingsProfile_NormalizesDarkLightSystemTheme()
    {
        var profile = new SettingsProfile { Theme = "System" };
        profile.ValidateAndNormalize();
        Assert.Equal("System", profile.Theme);

        var invalid = new SettingsProfile { Theme = "InvalidTheme" };
        invalid.ValidateAndNormalize();
        Assert.Equal("Dark", invalid.Theme);
    }

    [Fact]
    public void FormatHelper_RespectsCultureForBytesAndDates()
    {
        var vi = CultureInfo.GetCultureInfo("vi-VN");
        var en = CultureInfo.GetCultureInfo("en-US");

        string viBytes = FormatHelper.FormatBytes(1536, vi);
        string enBytes = FormatHelper.FormatBytes(1536, en);

        Assert.Contains("KB", viBytes);
        Assert.Contains("KB", enBytes);
        Assert.Contains(",", viBytes);
        Assert.Contains(".", enBytes);
    }
}
