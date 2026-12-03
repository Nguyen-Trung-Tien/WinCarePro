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
            if (elements == null || elements.Count == 0 || !ReducedMotionHelper.AreAnimationsEnabled) return;
            float effectiveSlide = slideDistanceY > 0 ? slideDistanceY : 14f;
            float stepDelay = baseDelayMs > 0 ? baseDelayMs : 30f;

            for (int i = 0; i < elements.Count; i++)
            {
                var element = elements[i];
                if (element == null) continue;
                try
                {
                    var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                    var compositor = visual.Compositor;
                    Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetIsTranslationEnabled(element, true);

                    visual.Opacity = 0f;
                    var offsetAnim = compositor.CreateScalarKeyFrameAnimation();
                    offsetAnim.InsertKeyFrame(0f, effectiveSlide);
                    offsetAnim.InsertKeyFrame(1f, 0f, compositor.CreateCubicBezierEasingFunction(
                        new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1.0f)));
                    offsetAnim.Duration = TimeSpan.FromMilliseconds(220);
                    offsetAnim.DelayTime = TimeSpan.FromMilliseconds(Math.Min(i * stepDelay, 350f));

                    var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
                    opacityAnim.InsertKeyFrame(0f, 0f);
                    opacityAnim.InsertKeyFrame(1f, 1f);
                    opacityAnim.Duration = TimeSpan.FromMilliseconds(200);
                    opacityAnim.DelayTime = offsetAnim.DelayTime;

                    visual.StartAnimation("Translation.Y", offsetAnim);
                    visual.StartAnimation("Opacity", opacityAnim);
                }
                catch (Exception ex)
                {
                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyStaggeredEntrance", ex);
                }
            }
        }

        public static void ApplyShimmerEffect(UIElement element)
        {
            if (element == null || !ReducedMotionHelper.AreAnimationsEnabled) return;
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;

                var shimmerAnim = compositor.CreateScalarKeyFrameAnimation();
                shimmerAnim.InsertKeyFrame(0.0f, 1.0f);
                shimmerAnim.InsertKeyFrame(0.5f, 0.86f, compositor.CreateCubicBezierEasingFunction(
                    new Vector2(0.4f, 0.0f), new Vector2(0.2f, 1.0f)));
                shimmerAnim.InsertKeyFrame(1.0f, 1.0f, compositor.CreateCubicBezierEasingFunction(
                    new Vector2(0.4f, 0.0f), new Vector2(0.2f, 1.0f)));
                shimmerAnim.Duration = TimeSpan.FromMilliseconds(1800);
                shimmerAnim.IterationBehavior = AnimationIterationBehavior.Forever;

                visual.StartAnimation("Opacity", shimmerAnim);
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyShimmerEffect", ex);
            }
        }

        public static void StopShimmerEffect(UIElement element)
        {
            if (element == null) return;
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                visual.StopAnimation("Opacity");
                visual.Opacity = 1.0f;
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.StopShimmerEffect", ex);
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
            if (element == null || !ReducedMotionHelper.AreAnimationsEnabled) return;
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;
                SafeSetCenterPoint(element, visual);

                float scale = peakScale > 1.0f ? peakScale : 1.05f;
                int dur = durationMs > 0 ? durationMs : 260;

                var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
                scaleAnim.InsertKeyFrame(0.0f, Vector3.One);
                scaleAnim.InsertKeyFrame(0.4f, new Vector3(scale, scale, 1f), compositor.CreateCubicBezierEasingFunction(
                    new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1.0f)));
                scaleAnim.InsertKeyFrame(1.0f, Vector3.One);
                scaleAnim.Duration = TimeSpan.FromMilliseconds(dur);

                visual.StartAnimation("Scale", scaleAnim);
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyGlowSparkBurst", ex);
            }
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

        public static void ApplyCardHoverElevation(FrameworkElement element, float elevationOffset = -3f)
        {
            if (element == null || !ReducedMotionHelper.AreAnimationsEnabled) return;
            if (_hoverAttached.TryGetValue(element, out _)) return;
            _hoverAttached.Add(element, new object());

            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;
                Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetIsTranslationEnabled(element, true);
                Microsoft.UI.Xaml.Media.Brush? originalBorderBrush = element is Border b0 ? b0.BorderBrush : null;
                var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1.0f));

                Microsoft.UI.Xaml.Input.PointerEventHandler? onEntered = null;
                Microsoft.UI.Xaml.Input.PointerEventHandler? onExited = null;
                RoutedEventHandler? onUnloaded = null;

                onEntered = (s, e) =>
                {
                    try
                    {
                        var liftAnim = compositor.CreateScalarKeyFrameAnimation();
                        liftAnim.InsertKeyFrame(1.0f, elevationOffset, easing);
                        liftAnim.Duration = TimeSpan.FromMilliseconds(150);
                        visual.StartAnimation("Translation.Y", liftAnim);

                        if (element is Border border && Application.Current?.Resources.TryGetValue("SpecularGlassBorderHoverBrush", out var hoverBrush) == true && hoverBrush is Microsoft.UI.Xaml.Media.Brush b)
                        {
                            originalBorderBrush ??= border.BorderBrush;
                            border.BorderBrush = b;
                        }
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.HoverEntered", ex);
                    }
                };

                onExited = (s, e) =>
                {
                    try
                    {
                        var dropAnim = compositor.CreateScalarKeyFrameAnimation();
                        dropAnim.InsertKeyFrame(1.0f, 0.0f, easing);
                        dropAnim.Duration = TimeSpan.FromMilliseconds(150);
                        visual.StartAnimation("Translation.Y", dropAnim);

                        if (element is Border border && originalBorderBrush != null)
                        {
                            border.BorderBrush = originalBorderBrush;
                        }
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
                    element.Unloaded -= onUnloaded;
                    _hoverAttached.Remove(element);
                };

                element.PointerEntered += onEntered;
                element.PointerExited += onExited;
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
            if (element == null || !ReducedMotionHelper.AreAnimationsEnabled) return;
            if (_pressAttached.TryGetValue(element, out _)) return;
            _pressAttached.Add(element, new object());

            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
                if (visual == null)
                {
                    _pressAttached.Remove(element);
                    return;
                }
                var compositor = visual.Compositor;

                void UpdateCenter()
                {
                    if (element.ActualWidth > 0 && element.ActualHeight > 0)
                    {
                        visual.CenterPoint = new Vector3((float)element.ActualWidth / 2f, (float)element.ActualHeight / 2f, 0f);
                    }
                }

                void RestoreSpring()
                {
                    try
                    {
                        UpdateCenter();
                        var springAnim = compositor.CreateSpringVector3Animation();
                        springAnim.DampingRatio = 0.6f;
                        springAnim.Period = TimeSpan.FromMilliseconds(100);
                        springAnim.FinalValue = Vector3.One;
                        visual.StartAnimation("Scale", springAnim);
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.RestoreSpring", ex);
                    }
                }

                RoutedEventHandler onLoaded = (s, e) => UpdateCenter();
                SizeChangedEventHandler onSizeChanged = (s, e) => UpdateCenter();
                Microsoft.UI.Xaml.Input.PointerEventHandler onPressed = (s, e) =>
                {
                    try
                    {
                        UpdateCenter();
                        var pressAnim = compositor.CreateVector3KeyFrameAnimation();
                        pressAnim.InsertKeyFrame(1.0f, new Vector3(0.96f, 0.96f, 1.0f));
                        pressAnim.Duration = TimeSpan.FromMilliseconds(70);
                        visual.StartAnimation("Scale", pressAnim);
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.PressDown", ex);
                    }
                };
                Microsoft.UI.Xaml.Input.PointerEventHandler onRelease = (s, e) => RestoreSpring();
                RoutedEventHandler? onUnloaded = null;
                onUnloaded = (s, e) =>
                {
                    element.Loaded -= onLoaded;
                    element.SizeChanged -= onSizeChanged;
                    element.PointerPressed -= onPressed;
                    element.PointerReleased -= onRelease;
                    element.PointerCaptureLost -= onRelease;
                    element.PointerCanceled -= onRelease;
                    element.PointerExited -= onRelease;
                    element.Unloaded -= onUnloaded;
                    _pressAttached.Remove(element);
                };

                element.Loaded += onLoaded;
                element.SizeChanged += onSizeChanged;
                element.PointerPressed += onPressed;
                element.PointerReleased += onRelease;
                element.PointerCaptureLost += onRelease;
                element.PointerCanceled += onRelease;
                element.PointerExited += onRelease;
                element.Unloaded += onUnloaded;
            }
            catch (Exception ex)
            {
                _pressAttached.Remove(element);
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FluidAnimationHelper.ApplyButtonPressPhysics", ex);
            }
        }
    }
}

