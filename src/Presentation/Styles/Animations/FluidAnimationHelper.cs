using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinCarePro.Shared.Animations
{
    /// <summary>
    /// Unified GPU-composited animation helper for WinCare Pro Aura Glass UI.
    /// Automatically respects <see cref="ReducedMotionHelper.AreAnimationsEnabled"/>.
    /// </summary>
    public static class FluidAnimationHelper
    {
        public static readonly DependencyProperty CardElevationDepthProperty =
            DependencyProperty.RegisterAttached(
                "CardElevationDepth",
                typeof(double),
                typeof(FluidAnimationHelper),
                new PropertyMetadata(0.0, OnCardElevationDepthChanged));

        public static double GetCardElevationDepth(DependencyObject obj) => (double)obj.GetValue(CardElevationDepthProperty);
        public static void SetCardElevationDepth(DependencyObject obj, double value) => obj.SetValue(CardElevationDepthProperty, value);

        private static void OnCardElevationDepthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is UIElement element && e.NewValue is double depth && depth > 0)
            {
                element.Translation = new Vector3(0f, 0f, (float)depth);
            }
        }

        public static readonly DependencyProperty EnableHoverLiftProperty =
            DependencyProperty.RegisterAttached(
                "EnableHoverLift",
                typeof(bool),
                typeof(FluidAnimationHelper),
                new PropertyMetadata(false, OnEnableHoverLiftChanged));

        public static bool GetEnableHoverLift(DependencyObject obj) => (bool)obj.GetValue(EnableHoverLiftProperty);
        public static void SetEnableHoverLift(DependencyObject obj, bool value) => obj.SetValue(EnableHoverLiftProperty, value);

        private static void OnEnableHoverLiftChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is FrameworkElement fe && e.NewValue is bool enabled && enabled)
            {
                ApplyCardHoverElevation(fe, -3f);
            }
        }

        public static void SafeSetCenterPoint(UIElement element, Visual visual)
        {
            if (element == null || visual == null) return;
            if (element is FrameworkElement fe && fe.ActualWidth > 0 && fe.ActualHeight > 0)
            {
                visual.CenterPoint = new Vector3((float)(fe.ActualWidth / 2.0), (float)(fe.ActualHeight / 2.0), 0f);
            }
        }

        public static void ApplySpringEntranceAnimation(UIElement element, float delayMs = 0)
        {
            if (element == null || !ReducedMotionHelper.AreAnimationsEnabled) return;
            ApplyStaggeredEntrance(new[] { element }, delayMs, 14f);
        }

        public static void EnableHoverDepthEffect(FrameworkElement element, float maxScale = 1.02f)
        {
            ApplyCardHoverElevation(element, -3f);
        }

        public static void PrepareConnectedAnimation(string key, UIElement sourceElement) { }
        public static bool TryStartConnectedAnimation(string key, UIElement targetElement) => false;

        public static void ApplyStaggeredEntrance(IList<UIElement> elements, float baseDelayMs = 35, float slideDistanceY = 14f)
        {
            if (elements == null || elements.Count == 0) return;
            foreach (var el in elements)
            {
                if (el == null) continue;
                try
                {
                    var v = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(el);
                    v.Opacity = 1f;
                }
                catch (Exception ex)
                {
                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyStaggeredEntrance", ex);
                }
            }
        }

        public static void ApplyPulseGlow(UIElement element, float minOpacity = 0.55f, float maxOpacity = 1.0f, int cycleDurationMs = 1400)
        {
            if (element == null || !ReducedMotionHelper.AreAnimationsEnabled) return;
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;
                float minOp = Math.Clamp(minOpacity, 0.05f, 1.0f);
                float maxOp = Math.Clamp(maxOpacity, minOp, 1.0f);
                int dur = cycleDurationMs > 0 ? cycleDurationMs : 1400;

                var pulseAnim = compositor.CreateScalarKeyFrameAnimation();
                pulseAnim.InsertKeyFrame(0.0f, maxOp);
                pulseAnim.InsertKeyFrame(0.5f, minOp);
                pulseAnim.InsertKeyFrame(1.0f, maxOp);
                pulseAnim.Duration = TimeSpan.FromMilliseconds(dur);
                pulseAnim.IterationBehavior = AnimationIterationBehavior.Forever;

                visual.StartAnimation("Opacity", pulseAnim);
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyPulseGlow", ex);
            }
        }

        public static void StopPulseGlow(UIElement element, float restoreOpacity = 1.0f)
        {
            if (element == null) return;
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                visual.StopAnimation("Opacity");
                visual.Opacity = Math.Clamp(restoreOpacity, 0.0f, 1.0f);
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.StopPulseGlow", ex);
            }
        }

        public static void ApplyParallaxOnScroll(ScrollViewer scrollViewer, UIElement backgroundElement, float ratio = 0f) { }
        public static void AnimateMorph(UIElement element, Vector3 fromScale, Vector3 toScale, int durationMs = 0) { }

        public static void AnimateCountUp(TextBlock textBlock, int from, int to, int durationMs = 0, string suffix = "")
        {
            if (textBlock != null) textBlock.Text = $"{to}{suffix}";
        }

        public static void ApplySlideAndFadeOut(UIElement element, float slideX = 24f, int durationMs = 180, Action? onCompleted = null)
        {
            if (element == null || !ReducedMotionHelper.AreAnimationsEnabled)
            {
                onCompleted?.Invoke();
                return;
            }

            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;
                Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetIsTranslationEnabled(element, true);
                int dur = durationMs > 0 ? durationMs : 180;
                float targetX = Math.Abs(slideX) > 0.01f ? slideX : 24f;

                var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                batch.Completed += (s, e) => onCompleted?.Invoke();

                var slideAnim = compositor.CreateScalarKeyFrameAnimation();
                slideAnim.InsertKeyFrame(0.0f, 0.0f);
                slideAnim.InsertKeyFrame(1.0f, targetX);
                slideAnim.Duration = TimeSpan.FromMilliseconds(dur);

                var fadeAnim = compositor.CreateScalarKeyFrameAnimation();
                fadeAnim.InsertKeyFrame(0.0f, visual.Opacity);
                fadeAnim.InsertKeyFrame(1.0f, 0.0f);
                fadeAnim.Duration = TimeSpan.FromMilliseconds(dur);

                visual.StartAnimation("Translation.X", slideAnim);
                visual.StartAnimation("Opacity", fadeAnim);
                batch.End();
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplySlideAndFadeOut", ex);
                onCompleted?.Invoke();
            }
        }

        public static void AnimateSmoothScaleTransition(UIElement element, float targetScale, int durationMs = 0) { }

        public static void ApplyGlowSparkBurst(UIElement element, float peakScale = 1.05f, int durationMs = 260)
        {
            // No-op: avoid scale pop jitter on buttons
        }

        public static void AnimateFloatingDeck(UIElement deckElement, bool isVisible, float slideDistanceY = 16f, int durationMs = 200)
        {
            if (deckElement == null) return;
            if (!ReducedMotionHelper.AreAnimationsEnabled)
            {
                deckElement.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(deckElement);
                var compositor = visual.Compositor;
                Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetIsTranslationEnabled(deckElement, true);
                int dur = durationMs > 0 ? durationMs : 200;
                float dist = Math.Abs(slideDistanceY) > 0.01f ? slideDistanceY : 16f;

                if (isVisible)
                {
                    deckElement.Visibility = Visibility.Visible;
                    var slideAnim = compositor.CreateScalarKeyFrameAnimation();
                    slideAnim.InsertKeyFrame(0.0f, dist);
                    slideAnim.InsertKeyFrame(1.0f, 0.0f, compositor.CreateCubicBezierEasingFunction(
                        new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1.0f)));
                    slideAnim.Duration = TimeSpan.FromMilliseconds(dur);

                    var fadeAnim = compositor.CreateScalarKeyFrameAnimation();
                    fadeAnim.InsertKeyFrame(0.0f, 0.0f);
                    fadeAnim.InsertKeyFrame(1.0f, 1.0f);
                    fadeAnim.Duration = TimeSpan.FromMilliseconds(dur);

                    visual.StartAnimation("Translation.Y", slideAnim);
                    visual.StartAnimation("Opacity", fadeAnim);
                }
                else
                {
                    var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                    batch.Completed += (s, e) => deckElement.Visibility = Visibility.Collapsed;

                    var slideAnim = compositor.CreateScalarKeyFrameAnimation();
                    slideAnim.InsertKeyFrame(0.0f, 0.0f);
                    slideAnim.InsertKeyFrame(1.0f, dist);
                    slideAnim.Duration = TimeSpan.FromMilliseconds(dur);

                    var fadeAnim = compositor.CreateScalarKeyFrameAnimation();
                    fadeAnim.InsertKeyFrame(0.0f, visual.Opacity);
                    fadeAnim.InsertKeyFrame(1.0f, 0.0f);
                    fadeAnim.Duration = TimeSpan.FromMilliseconds(dur);

                    visual.StartAnimation("Translation.Y", slideAnim);
                    visual.StartAnimation("Opacity", fadeAnim);
                    batch.End();
                }
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.AnimateFloatingDeck", ex);
                deckElement.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public static void AnimateNumberFloat(TextBlock textBlock, double from, double to, string format = "0.00", string suffix = "", int durationMs = 0)
        {
            if (textBlock != null) textBlock.Text = $"{to.ToString(format)}{suffix}";
        }

        public static void ApplyRipplePress(UIElement element) { }

        public static void AnimateNumberInt(TextBlock textBlock, int from, int to, string suffix = "", int durationMs = 0)
        {
            if (textBlock != null) textBlock.Text = $"{to}{suffix}";
        }

        public static void ApplyImplicitOffsetAndScale(UIElement element) { }

        private static readonly ConditionalWeakTable<FrameworkElement, object> _hoverAttached = new();
        private static readonly ConditionalWeakTable<FrameworkElement, object> _pressAttached = new();

        public static void ApplyCardHoverElevation(FrameworkElement element, float elevationOffset = -2f)
        {
            if (element == null) return;
            if (_hoverAttached.TryGetValue(element, out _)) return;
            _hoverAttached.Add(element, new object());

            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;
                Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetIsTranslationEnabled(element, true);
                Microsoft.UI.Xaml.Media.Brush? originalBorderBrush = element is Border b0 ? b0.BorderBrush : null;
                Microsoft.UI.Xaml.Media.Brush? cachedHoverBrush = element is Border
                    ? WinCarePro.Services.ThemeManager.ResolveThemeResource<Microsoft.UI.Xaml.Media.Brush>(
                        "SpecularGlassBorderHoverBrush",
                        element.ActualTheme)
                    : null;

                var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1.0f), new Vector2(0.3f, 1.0f));
                float targetOffsetY = elevationOffset <= -0.1f ? elevationOffset : -2f;

                var liftAnim = compositor.CreateScalarKeyFrameAnimation();
                liftAnim.InsertKeyFrame(1.0f, targetOffsetY, easing);
                liftAnim.Duration = TimeSpan.FromMilliseconds(160);

                var dropAnim = compositor.CreateScalarKeyFrameAnimation();
                dropAnim.InsertKeyFrame(1.0f, 0.0f, easing);
                dropAnim.Duration = TimeSpan.FromMilliseconds(160);

                bool isHovered = false;
                Microsoft.UI.Xaml.Input.PointerEventHandler? onEntered = null;
                Microsoft.UI.Xaml.Input.PointerEventHandler? onExited = null;
                Windows.Foundation.TypedEventHandler<FrameworkElement, object>? onThemeChanged = null;
                RoutedEventHandler? onUnloaded = null;

                onThemeChanged = (s, e) =>
                {
                    if (element is Border)
                    {
                        cachedHoverBrush = WinCarePro.Services.ThemeManager.ResolveThemeResource<Microsoft.UI.Xaml.Media.Brush>(
                            "SpecularGlassBorderHoverBrush",
                            element.ActualTheme);
                    }
                };

                onEntered = (s, e) =>
                {
                    if (isHovered) return;
                    isHovered = true;
                    try
                    {
                        if (element is Border border && cachedHoverBrush != null)
                        {
                            originalBorderBrush ??= border.BorderBrush;
                            border.BorderBrush = cachedHoverBrush;
                        }

                        if (!ReducedMotionHelper.AreAnimationsEnabled) return;
                        visual.StartAnimation("Translation.Y", liftAnim);
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.HoverEntered", ex);
                    }
                };

                onExited = (s, e) =>
                {
                    if (!isHovered) return;
                    isHovered = false;
                    try
                    {
                        if (element is Border border && originalBorderBrush != null)
                        {
                            border.BorderBrush = originalBorderBrush;
                        }

                        if (!ReducedMotionHelper.AreAnimationsEnabled)
                        {
                            visual.StopAnimation("Translation.Y");
                            return;
                        }
                        visual.StartAnimation("Translation.Y", dropAnim);
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.HoverExited", ex);
                    }
                };

                onUnloaded = (s, e) =>
                {
                    element.PointerEntered -= onEntered;
                    element.PointerExited -= onExited;
                    element.PointerCanceled -= onExited;
                    element.ActualThemeChanged -= onThemeChanged;
                    element.Unloaded -= onUnloaded;
                    try { visual.StopAnimation("Translation.Y"); } catch { /* ignore */ }
                    _hoverAttached.Remove(element);
                };

                element.PointerEntered += onEntered;
                element.PointerExited += onExited;
                element.PointerCanceled += onExited;
                element.ActualThemeChanged += onThemeChanged;
                element.Unloaded += onUnloaded;
            }
            catch (Exception ex)
            {
                _hoverAttached.Remove(element);
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyCardHoverElevation", ex);
            }
        }

        public static void ApplyButtonPressPhysics(FrameworkElement element)
        {
            if (element == null) return;
            if (_pressAttached.TryGetValue(element, out _)) return;
            _pressAttached.Add(element, new object());

            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;

                void AnimateScale(Vector3 target)
                {
                    if (!ReducedMotionHelper.AreAnimationsEnabled)
                    {
                        visual.StopAnimation("Scale");
                        visual.Scale = Vector3.One;
                        return;
                    }
                    SafeSetCenterPoint(element, visual);
                    var spring = compositor.CreateSpringVector3Animation();
                    spring.FinalValue = target;
                    spring.DampingRatio = 0.75f;
                    spring.Period = TimeSpan.FromMilliseconds(90);
                    visual.StartAnimation("Scale", spring);
                }

                Microsoft.UI.Xaml.Input.PointerEventHandler onPressed = (s, e) => AnimateScale(new Vector3(0.98f, 0.98f, 1.0f));
                Microsoft.UI.Xaml.Input.PointerEventHandler onReleased = (s, e) => AnimateScale(Vector3.One);
                RoutedEventHandler? onUnloaded = null;
                onUnloaded = (s, e) =>
                {
                    element.PointerPressed -= onPressed;
                    element.PointerReleased -= onReleased;
                    element.PointerExited -= onReleased;
                    element.PointerCanceled -= onReleased;
                    element.Unloaded -= onUnloaded;
                    try { visual.StopAnimation("Scale"); visual.Scale = Vector3.One; } catch { /* ignore */ }
                    _pressAttached.Remove(element);
                };

                element.PointerPressed += onPressed;
                element.PointerReleased += onReleased;
                element.PointerExited += onReleased;
                element.PointerCanceled += onReleased;
                element.Unloaded += onUnloaded;
            }
            catch (Exception ex)
            {
                _pressAttached.Remove(element);
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyButtonPressPhysics", ex);
            }
        }

        /// <summary>
        /// Fluent 2.0 page entrance (180ms, 16px vertical slide + opacity fade).
        /// </summary>
        public static void AnimatePageEntrance(UIElement element, float offsetY = 16f, int durationMs = 180)
        {
            AnimateVerticalEntranceCore(element, offsetY, durationMs);
        }

        /// <summary>
        /// Fluent 2.0 tab switch (150ms, 8px vertical slide + opacity fade).
        /// </summary>
        public static void AnimateTabSwitch(UIElement element, float offsetY = 8f, int durationMs = 150)
        {
            AnimateVerticalEntranceCore(element, offsetY, durationMs);
        }

        /// <summary>
        /// Fluent 2.0 modal &amp; toast entrance (160ms, Scale 0.97 -> 1.0 + Opacity 0 -> 1).
        /// </summary>
        public static void AnimateModalOrToastEntrance(UIElement element, float startScale = 0.97f, int durationMs = 160)
        {
            if (element == null) return;
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                if (!ReducedMotionHelper.AreAnimationsEnabled)
                {
                    visual.Opacity = 1.0f;
                    visual.Scale = Vector3.One;
                    return;
                }

                var compositor = visual.Compositor;
                SafeSetCenterPoint(element, visual);
                var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1.0f));
                var dur = TimeSpan.FromMilliseconds(Math.Max(60, durationMs));

                var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
                scaleAnim.InsertKeyFrame(0.0f, new Vector3(startScale, startScale, 1.0f));
                scaleAnim.InsertKeyFrame(1.0f, Vector3.One, easing);
                scaleAnim.Duration = dur;

                var fadeAnim = compositor.CreateScalarKeyFrameAnimation();
                fadeAnim.InsertKeyFrame(0.0f, 0.0f);
                fadeAnim.InsertKeyFrame(1.0f, 1.0f, easing);
                fadeAnim.Duration = dur;

                visual.StartAnimation("Scale", scaleAnim);
                visual.StartAnimation("Opacity", fadeAnim);
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.AnimateModalOrToastEntrance", ex);
            }
        }

        private static void AnimateVerticalEntranceCore(UIElement element, float offsetY, int durationMs)
        {
            if (element == null) return;
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetIsTranslationEnabled(element, true);
                if (!ReducedMotionHelper.AreAnimationsEnabled)
                {
                    visual.Opacity = 1.0f;
                    return;
                }

                var compositor = visual.Compositor;
                var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1.0f));
                var dur = TimeSpan.FromMilliseconds(Math.Max(60, durationMs));

                var slideAnim = compositor.CreateScalarKeyFrameAnimation();
                slideAnim.InsertKeyFrame(0.0f, offsetY);
                slideAnim.InsertKeyFrame(1.0f, 0.0f, easing);
                slideAnim.Duration = dur;

                var fadeAnim = compositor.CreateScalarKeyFrameAnimation();
                fadeAnim.InsertKeyFrame(0.0f, 0.0f);
                fadeAnim.InsertKeyFrame(1.0f, 1.0f, easing);
                fadeAnim.Duration = dur;

                visual.StartAnimation("Translation.Y", slideAnim);
                visual.StartAnimation("Opacity", fadeAnim);
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.AnimateVerticalEntranceCore", ex);
            }
        }
    }
}

