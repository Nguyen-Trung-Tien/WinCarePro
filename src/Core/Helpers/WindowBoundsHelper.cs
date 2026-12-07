using System;
using System.Collections.Generic;

namespace WinCarePro.Core.Helpers;

/// <summary>
/// Pure helper for validating and clamping persisted window bounds against active display work areas.
/// Ensures disconnected monitors never strand the window off-screen.
/// </summary>
public static class WindowBoundsHelper
{
    public const int DefaultMinWidth = 960;
    public const int DefaultMinHeight = 640;
    public const int DefaultWidth = 1560;
    public const int DefaultHeight = 920;

    public readonly record struct BoundsRect(int X, int Y, int Width, int Height);

    public static BoundsRect ClampToWorkAreas(
        int? savedX,
        int? savedY,
        int? savedWidth,
        int? savedHeight,
        IReadOnlyList<BoundsRect> workAreas,
        BoundsRect primaryWorkArea,
        int minWidth = DefaultMinWidth,
        int minHeight = DefaultMinHeight)
    {
        int width = Math.Max(minWidth, savedWidth ?? DefaultWidth);
        int height = Math.Max(minHeight, savedHeight ?? DefaultHeight);

        if (savedX.HasValue && savedY.HasValue && workAreas is { Count: > 0 })
        {
            var candidate = new BoundsRect(savedX.Value, savedY.Value, width, height);
            foreach (var area in workAreas)
            {
                if (IntersectsWithVisibleHeader(candidate, area))
                {
                    int clampedWidth = Math.Min(width, area.Width);
                    int clampedHeight = Math.Min(height, area.Height);
                    int clampedX = Math.Clamp(candidate.X, area.X, area.X + Math.Max(0, area.Width - clampedWidth));
                    int clampedY = Math.Clamp(candidate.Y, area.Y, area.Y + Math.Max(0, area.Height - clampedHeight));
                    return new BoundsRect(clampedX, clampedY, clampedWidth, clampedHeight);
                }
            }
        }

        // Fallback: center on primary work area
        int targetW = Math.Min(width, primaryWorkArea.Width);
        int targetH = Math.Min(height, primaryWorkArea.Height);
        int centerX = primaryWorkArea.X + Math.Max(0, (primaryWorkArea.Width - targetW) / 2);
        int centerY = primaryWorkArea.Y + Math.Max(0, (primaryWorkArea.Height - targetH) / 2);
        return new BoundsRect(centerX, centerY, targetW, targetH);
    }

    private static bool IntersectsWithVisibleHeader(BoundsRect window, BoundsRect workArea)
    {
        // Require at least 100px horizontal and 48px vertical overlap so the titlebar drag area is reachable
        int overlapLeft = Math.Max(window.X, workArea.X);
        int overlapRight = Math.Min(window.X + window.Width, workArea.X + workArea.Width);
        int overlapTop = Math.Max(window.Y, workArea.Y);
        int overlapBottom = Math.Min(window.Y + window.Height, workArea.Y + workArea.Height);

        return (overlapRight - overlapLeft) >= 100 && (overlapBottom - overlapTop) >= 48;
    }
}
