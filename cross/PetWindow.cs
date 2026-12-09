using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace AgyPet
{
    // Floating always-on-top transparent companion overlay for macOS & Linux built with Avalonia.
    class PetWindow : Window
    {
        readonly PetSettings settings;
        readonly ActivityMonitor monitor;
        readonly Updater updater;
        readonly PlatformWindowTracker tracker = new PlatformWindowTracker();

        readonly Canvas stage = new Canvas { ClipToBounds = false };
        readonly Border petHitArea;

        // Dead-center Hover Card Window matching the website's OKLCH hue-250 popover & motion system
        readonly Window hoverWindow;
        readonly Border hoverCard;
        readonly Border hoverAccentBar = new Border { Height = 3 };
        readonly StackPanel hoverTail = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        readonly StackPanel cardHeaderWrap = new StackPanel();
        readonly ScrollViewer sessionScroll;
        readonly StackPanel sessionList = new StackPanel();
        readonly ScaleTransform cardScale = new ScaleTransform(0.96, 0.96);
        readonly TranslateTransform cardSlide = new TranslateTransform(0, 4);
        bool isHoverOpen;

        readonly Window bubbleWindow;
        readonly Border bubbleCard;
        readonly Border bubbleAccentBar = new Border { Height = 3 };
        readonly StackPanel bubbleTail = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        readonly TextBlock bubbleTitleText = new TextBlock();
        readonly TextBlock bubbleHeaderText = new TextBlock();
        readonly TextBlock bubbleBodyText = new TextBlock();
        readonly Border bubbleProgressFill = new Border();
        readonly Border bubbleProgressTrack = new Border();
        readonly DispatcherTimer bubbleHideTimer;
        bool isBubbleOpen;
        bool milestoneBaselineReady;
        string lastMilestoneSignature = "";
        int lastAccountSwitchedEpoch;

        public event Action LanguageChanged;

        // Custom website-themed dark rounded right-click menu overlay (with hoverable submenus)
        Window menuWindow;
        Window submenuWindow;
        Control activeSubmenuRow;
        bool isMenuOpen;

        MascotView mascot;
        readonly DispatcherTimer pollTimer;
        readonly DispatcherTimer animTimer;
        readonly DispatcherTimer hoverLeaveTimer;
        readonly DispatcherTimer menuDeactivateTimer;

        bool mouseDown;
        bool dragging;
        bool wokeFromSleepOnPress;
        PixelPoint dragStartCursorPx;
        double dragStartLeftDip, dragStartTopDip;
        bool wasOnChatScreen;
        bool userMovedWhileInFront;

        bool previewMode;
        double activeRenderPixelSize = PetSettings.DefaultPixelSize;
        double targetEffectivePixelSize = PetSettings.DefaultPixelSize;
        MascotMood previewMood = MascotMood.Idle;
        MascotMood lastAppliedMood = MascotMood.Idle;
        string lastFocusedSessionId = "";
        string lastHoverSignature = "";
        DateTime lastBusySwitchAt = DateTime.MinValue;
        double targetLeftDip = double.NaN, targetTopDip = double.NaN;
        MascotCore.TransitionState moveState = new MascotCore.TransitionState { BaseX = double.NaN, BaseY = double.NaN, ScaleX = 1.0, ScaleY = 1.0, DisplayPx = PetSettings.DefaultPixelSize };
        DateTime lastAnimTime = DateTime.UtcNow;

        const int MinBusyDwellMs = 280;
        const double StagePadX = 36;
        const double StagePadY = 24;
        const double StagePadBottom = 4;
        const double CardWidth = 288;
        const double DragThresholdPx = 5.0;

        public event Action StateChanged;
        public bool IsPreviewMode { get { return previewMode; } }
        public MascotMood PreviewMood { get { return previewMood; } }
        public bool IsAnyAntigravityOpen { get { return tracker.IsAnyAntigravityOpen; } }
        double ActivePixelSize
        {
            get
            {
                double p = moveState.DisplayPx > 0 ? moveState.DisplayPx : activeRenderPixelSize;
                return PetSettings.ClampPixelSize(p > 0 ? p : settings.PixelSize);
            }
        }

        public static bool ShouldAllowRightClickContextMenu(bool isMacOs)
        {
            return !isMacOs;
        }

        public static string ResolveAwayCornerForPlatform(bool isMacOs, bool isAnyAntigravityOpen, string effectiveCorner)
        {
            return effectiveCorner;
        }

        static string PlatformLabel(string label)
        {
            return OperatingSystem.IsMacOS() ? label.Replace("Taskbar", "Dock") : label;
        }

        void NotifyStateChanged()
        {
            if (StateChanged != null) StateChanged();
        }

        public PetWindow(PetSettings settings, ActivityMonitor monitor, Updater updater)
        {
            this.settings = settings;
            this.monitor = monitor;
            this.updater = updater;

            Title = "AgyPet";
            SystemDecorations = SystemDecorations.None;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            CanResize = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Icon = PetTheme.CreateMascotWindowIcon();

            stage.Background = PetTheme.FrozenArgb(0x01, 0, 0, 0);
            stage.Cursor = new Cursor(StandardCursorType.Hand);

            petHitArea = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(StagePadX, StagePadY, StagePadX, StagePadBottom),
                Child = stage,
            };
            Content = petHitArea;

            sessionScroll = new ScrollViewer
            {
                MaxHeight = 204,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = sessionList,
            };

            var cardRoot = new StackPanel();
            cardRoot.Children.Add(cardHeaderWrap);
            cardRoot.Children.Add(sessionScroll);

            var cardTransform = new TransformGroup();
            cardTransform.Children.Add(cardScale);
            cardTransform.Children.Add(cardSlide);

            var initPalette = PetTheme.ForSkin(settings.Skin);
            hoverAccentBar.Margin = new Thickness(0, 0, 0, 10);
            hoverAccentBar.CornerRadius = new CornerRadius(1.5);
            hoverAccentBar.Background = initPalette.ProgressFill;
            cardRoot.Children.Insert(0, hoverAccentBar);
            hoverCard = new Border
            {
                Width = CardWidth,
                Background = initPalette.PopoverBg,
                BorderBrush = initPalette.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 12, 14, 14),
                Child = cardRoot,
                Opacity = 0,
                Margin = new Thickness(4, 4, 4, 6),
                RenderTransformOrigin = new RelativePoint(0.5, 0.9, RelativeUnit.Relative),
                RenderTransform = cardTransform,
                Transitions = new Transitions
                {
                    new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(170), Easing = new QuarticEaseOut() },
                },
            };
            RebuildPixelTail(hoverTail, initPalette.BorderStrong);
            var hoverShell = new StackPanel();
            hoverShell.Children.Add(hoverCard);
            hoverShell.Children.Add(hoverTail);

            hoverWindow = new Window
            {
                Title = "AgyPet Card",
                SystemDecorations = SystemDecorations.None,
                TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                CanResize = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = hoverShell,
            };
            hoverWindow.Opened += (s, e) => ConfigureNativeOverlayWindow(hoverWindow);
            hoverWindow.SizeChanged += (s, e) => { if (isHoverOpen) UpdateHoverPosition(); };
            hoverCard.PointerEntered += (s, e) => ShowCard();
            hoverCard.PointerExited += (s, e) => ScheduleHideCard();

            bubbleTitleText.FontSize = 11.2;
            bubbleTitleText.FontWeight = FontWeight.Bold;
            bubbleTitleText.FontFamily = PetTheme.UiFont;
            bubbleTitleText.TextWrapping = TextWrapping.Wrap;
            bubbleTitleText.Margin = new Thickness(0, 0, 0, 3);

            bubbleHeaderText.FontSize = 11.0;
            bubbleHeaderText.FontWeight = FontWeight.SemiBold;
            bubbleHeaderText.FontFamily = PetTheme.UiFont;
            bubbleHeaderText.TextWrapping = TextWrapping.Wrap;

            bubbleBodyText.FontSize = 11.5;
            bubbleBodyText.FontFamily = PetTheme.UiFont;
            bubbleBodyText.TextWrapping = TextWrapping.Wrap;
            bubbleBodyText.Margin = new Thickness(0, 6, 0, 0);

            bubbleProgressFill.Height = 5.0;
            bubbleProgressFill.CornerRadius = new CornerRadius(2.5);
            bubbleProgressFill.HorizontalAlignment = HorizontalAlignment.Left;
            bubbleProgressTrack.Height = 5.0;
            bubbleProgressTrack.CornerRadius = new CornerRadius(2.5);
            bubbleProgressTrack.Margin = new Thickness(0, 6, 0, 0);
            bubbleProgressTrack.Child = bubbleProgressFill;

            bubbleAccentBar.Margin = new Thickness(0, 0, 0, 8);
            bubbleAccentBar.CornerRadius = new CornerRadius(1.5);
            bubbleAccentBar.Background = initPalette.ProgressFill;

            var bubbleStack = new StackPanel();
            bubbleStack.Children.Add(bubbleAccentBar);
            bubbleStack.Children.Add(bubbleTitleText);
            bubbleStack.Children.Add(bubbleHeaderText);
            bubbleStack.Children.Add(bubbleProgressTrack);
            bubbleStack.Children.Add(bubbleBodyText);

            bubbleCard = new Border
            {
                MaxWidth = 264,
                Background = initPalette.PopoverBg,
                BorderBrush = initPalette.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 10, 12, 12),
                Margin = new Thickness(4, 4, 4, 6),
                Child = bubbleStack,
                Opacity = 0,
                IsHitTestVisible = false,
            };
            RebuildPixelTail(bubbleTail, initPalette.BorderStrong);
            var bubbleShell = new StackPanel { IsHitTestVisible = false };
            bubbleShell.Children.Add(bubbleCard);
            bubbleShell.Children.Add(bubbleTail);

            bubbleWindow = new Window
            {
                Title = "AgyPet Progress Bubble",
                SystemDecorations = SystemDecorations.None,
                TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                IsHitTestVisible = false,
                CanResize = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = bubbleShell,
            };
            bubbleWindow.Opened += (s, e) => ConfigureNativeOverlayWindow(bubbleWindow);
            bubbleWindow.SizeChanged += (s, e) => { if (isBubbleOpen) UpdateBubblePosition(); };
            bubbleHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5.5) };
            bubbleHideTimer.Tick += (s, e) => { bubbleHideTimer.Stop(); CloseProgressBubble(); };

            RebuildMascot();

            stage.PointerPressed += OnPetPointerPressed;
            stage.PointerMoved += OnPetPointerMoved;
            stage.PointerReleased += OnPetPointerReleased;
            stage.PointerEntered += (s, e) => ShowCard();
            stage.PointerExited += (s, e) => ScheduleHideCard();

            hoverLeaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(240) };
            hoverLeaveTimer.Tick += (s, e) => { hoverLeaveTimer.Stop(); HideCard(); };

            menuDeactivateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(75) };
            menuDeactivateTimer.Tick += (s, e) =>
            {
                menuDeactivateTimer.Stop();
                if ((menuWindow == null || !menuWindow.IsActive) && (submenuWindow == null || !submenuWindow.IsActive))
                    CloseContextMenu();
            };

            pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            pollTimer.Tick += (s, e) => PollTarget();
            pollTimer.Start();

            animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            animTimer.Tick += (s, e) => TickSmoothGlide();
            animTimer.Start();

            monitor.Updated += () => Dispatcher.UIThread.Post(SyncActivity);
            Opened += (s, e) =>
            {
                ConfigureNativeOverlayWindow(this);
                SyncActivity();
                SnapToTarget();
                if (!settings.HasCompletedOnboarding)
                    Dispatcher.UIThread.Post(OpenOnboardingWalkthrough);
            };
            Deactivated += (s, e) =>
            {
                if (IsVisible) ConfigureNativeOverlayWindow(this);
            };
            Closed += (s, e) =>
            {
                CloseContextMenu();
                CloseHoverWindow();
                CloseProgressBubble();
                try { hoverWindow.Close(); } catch { }
                try { bubbleWindow.Close(); } catch { }
            };
        }

        static void ConfigureNativeOverlayWindow(Window win, bool bringFront = false)
        {
            if (!OperatingSystem.IsMacOS()) return;
            try
            {
                var ph = win.TryGetPlatformHandle();
                if (ph == null || ph.Handle == IntPtr.Zero) return;
                MacOverlay.ConfigureWindow(ph.Handle, bringFront);
            }
            catch { }
        }

        Screen ActiveScreen
        {
            get
            {
                if (Screens != null && Screens.Primary != null) return Screens.Primary;
                if (Screens != null && Screens.All != null && Screens.All.Count > 0) return Screens.All[0];
                return null;
            }
        }

        double CurrentScaling
        {
            get
            {
                var sc = ActiveScreen;
                return sc != null && sc.Scaling > 0.1 ? sc.Scaling : 1.0;
            }
        }

        ScreenRectDip[] GetAllScreensDip()
        {
            if (Screens == null || Screens.All == null || Screens.All.Count == 0)
                return new[] { new ScreenRectDip(0, 0, 1440, 900) };
            var arr = new ScreenRectDip[Screens.All.Count];
            for (int i = 0; i < Screens.All.Count; i++)
            {
                var sc = Screens.All[i];
                double s = sc.Scaling > 0.1 ? sc.Scaling : 1.0;
                var b = sc.Bounds;
                arr[i] = new ScreenRectDip(b.X / s, b.Y / s, b.Width / s, b.Height / s);
            }
            return arr;
        }

        void GetScreenRectsDip(out ScreenRectDip work, out ScreenRectDip screen)
        {
            var sc = ActiveScreen;
            double scale = CurrentScaling;
            if (sc != null)
            {
                var wa = sc.WorkingArea;
                var b = sc.Bounds;
                work = new ScreenRectDip(wa.X / scale, wa.Y / scale, wa.Width / scale, wa.Height / scale);
                screen = new ScreenRectDip(b.X / scale, b.Y / scale, b.Width / scale, b.Height / scale);
            }
            else
            {
                work = new ScreenRectDip(0, 0, 1440, 860);
                screen = new ScreenRectDip(0, 0, 1440, 900);
            }
        }

        double CurrentLeftDip
        {
            get { return Position.X / CurrentScaling; }
        }

        double CurrentTopDip
        {
            get { return Position.Y / CurrentScaling; }
        }

        void SetPositionDip(double leftDip, double topDip)
        {
            double s = CurrentScaling;
            Position = new PixelPoint((int)Math.Round(leftDip * s), (int)Math.Round(topDip * s));
        }

        public static string ResolveEffectiveSize(
            string userSize,
            string corner,
            bool pinAboveTaskbar,
            bool hasCustomFreePos,
            bool outsideApp,
            bool previewMode,
            ScreenRectDip workArea,
            ScreenRectDip screenBounds)
        {
            string normalizedSize = (userSize == "small" || userSize == "large") ? userSize : "medium";
            if (!outsideApp || hasCustomFreePos)
                return normalizedSize;

            string effectiveCorner = PetSettings.ResolvePinnedCorner(corner, pinAboveTaskbar);
            if (!effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase))
                return normalizedSize;

            double bottomGap = screenBounds.Bottom - workArea.Bottom;
            double topGap = workArea.Top - screenBounds.Top;
            double barHeight = bottomGap >= 16.0 ? bottomGap : (topGap >= 16.0 ? topGap : 0.0);
            if (barHeight < 16.0)
                return normalizedSize;

            const double MinBufferDip = 6.0;
            if (barHeight >= 9.0 * PetSettings.PixelSizeFor("large") + MinBufferDip) return "large";
            if (barHeight >= 9.0 * PetSettings.PixelSizeFor("medium") + MinBufferDip) return "medium";
            return "small";
        }

        public static double ResolveEffectivePixelSize(
            double userPx,
            string corner,
            bool pinAboveTaskbar,
            bool hasCustomFreePos,
            bool outsideApp,
            bool previewMode,
            ScreenRectDip workArea,
            ScreenRectDip screenBounds)
        {
            double clamped = PetSettings.ClampPixelSize(userPx);
            if (!outsideApp || hasCustomFreePos)
                return clamped;

            string effectiveCorner = PetSettings.ResolvePinnedCorner(corner, pinAboveTaskbar);
            if (!effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase))
                return clamped;

            double bottomGap = screenBounds.Bottom - workArea.Bottom;
            double topGap = workArea.Top - screenBounds.Top;
            double barHeight = bottomGap >= 16.0 ? bottomGap : (topGap >= 16.0 ? topGap : 0.0);
            if (barHeight < 16.0)
                return clamped;

            const double MinBufferDip = 6.0;
            double maxFitPx = Math.Floor(((barHeight - MinBufferDip) / 9.0) * 10.0) / 10.0;
            return Math.Max(PetSettings.MinPixelSize, Math.Min(clamped, maxFitPx));
        }

        double ResolveCurrentEffectivePixelSize()
        {
            ScreenRectDip work, screen;
            GetScreenRectsDip(out work, out screen);
            bool outsideApp = !tracker.IsInFront || tracker.IsMinimized;
            string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);
            string awayCorner = ResolveAwayCornerForPlatform(OperatingSystem.IsMacOS(), tracker.IsAnyAntigravityOpen, effectiveCorner);
            return ResolveEffectivePixelSize(
                settings.PixelSize, awayCorner, settings.PinAboveTaskbar,
                settings.HasCustomFreePos, outsideApp, previewMode, work, screen);
        }

        void UpdateTargetEffectiveSize()
        {
            targetEffectivePixelSize = ResolveCurrentEffectivePixelSize();
        }

        void CommitEffectiveSizeNow()
        {
            UpdateTargetEffectiveSize();
            if (Math.Abs(targetEffectivePixelSize - activeRenderPixelSize) > 0.02)
                RebuildMascot(targetEffectivePixelSize);
        }

        public void RebuildMascot(double? targetPx = null)
        {
            double resolved = targetPx.HasValue ? PetSettings.ClampPixelSize(targetPx.Value) : ResolveCurrentEffectivePixelSize();
            activeRenderPixelSize = resolved;
            targetEffectivePixelSize = resolved;
            moveState.SegStartPx = resolved;
            moveState.SegEndPx = resolved;
            moveState.DisplayPx = resolved;
            MascotView prevMascot = mascot;
            stage.Children.Clear();
            mascot = new MascotView(activeRenderPixelSize, settings.Skin);
            mascot.CopyAnimationStateFrom(prevMascot);
            mascot.SetVisualScale(1.0);
            ApplyResolvedMascotState();
            stage.Width = mascot.Width;
            stage.Height = mascot.Height;
            stage.Children.Add(mascot);
        }

        public void ApplySkin(string skin)
        {
            settings.Skin = MascotCore.NormalizeSkin(skin);
            settings.Save();
            if (mascot != null) mascot.SetSkin(settings.Skin);
            SyncActivity();
            NotifyStateChanged();
        }

        public void SetPopupTheme(string popupTheme)
        {
            settings.PopupTheme = PetSettings.NormalizePopupTheme(popupTheme);
            settings.Save();
            lastHoverSignature = "";
            RenderHoverContent();
            NotifyStateChanged();
        }

        public void ApplyPixelSize(double px, bool save = true)
        {
            settings.SetPixelSize(px);
            if (save) settings.Save();
            RebuildMascot(ResolveCurrentEffectivePixelSize());
            SnapToTarget();
            NotifyStateChanged();
        }

        public void ApplySize(string size)
        {
            ApplyPixelSize(PetSettings.PixelSizeFor(size), true);
        }

        public void SetPreviewMood(MascotMood? mood)
        {
            if (mood.HasValue)
            {
                previewMode = true;
                previewMood = mood.Value;
                lastHoverSignature = "";
                ApplyResolvedMascotState();
                RenderHoverContent();
            }
            else
            {
                previewMode = false;
                lastBusySwitchAt = DateTime.MinValue;
                lastHoverSignature = "";
                SyncActivity();
            }
            SyncVisibility();
            NotifyStateChanged();
        }

        public void SetMinimizedCorner(string corner)
        {
            settings.HasCustomFreePos = false;
            settings.MinimizedCorner = PetSettings.NormalizeCorner(corner);
            settings.Save();
            if (!tracker.IsInFront || settings.PinAboveTaskbar) SnapToTarget();
            NotifyStateChanged();
        }

        public void SetPinAboveTaskbar(bool pin)
        {
            settings.PinAboveTaskbar = pin;
            if (pin)
            {
                settings.HasCustomFreePos = false;
                if (!PetSettings.IsBottomOrTaskbarCorner(settings.MinimizedCorner))
                    settings.MinimizedCorner = "bottom-right";
            }
            settings.Save();
            userMovedWhileInFront = false;
            SnapToTarget();
            NotifyStateChanged();
        }

        public void SetLockPosition(bool locked)
        {
            settings.LockPosition = locked;
            settings.Save();
            NotifyStateChanged();
        }

        public void SetTransitionStyle(string style)
        {
            settings.TransitionStyle = MascotCore.NormalizeTransitionStyle(style);
            settings.Save();
            NotifyStateChanged();
        }

        public void SetAutoGeminiSkin(bool enabled)
        {
            settings.AutoGeminiSkin = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            RenderHoverContent();
            NotifyStateChanged();
        }

        public void SetCliPlacement(string placement)
        {
            settings.CliPlacement = PetSettings.NormalizeCliPlacement(placement);
            settings.Save();
            tracker.TrackCliWindows = settings.CliPlacement != "off";
            if (tracker.IsInFront && tracker.IsCliInFront)
            {
                userMovedWhileInFront = false;
                SnapToTarget();
            }
            NotifyStateChanged();
        }

        public void SetHideWhenInactive(bool hide)
        {
            settings.HideWhenInactive = hide;
            settings.Save();
            SyncVisibility();
            NotifyStateChanged();
        }

        public void SetHideWhenMinimized(bool hide)
        {
            settings.HideWhenMinimized = hide;
            settings.Save();
            SyncVisibility();
            NotifyStateChanged();
        }

        public void SetHideInFullscreen(bool hide)
        {
            settings.HideInFullscreen = hide;
            settings.Save();
            SyncVisibility();
            NotifyStateChanged();
        }

        public void SetShowProgressBubble(bool show)
        {
            settings.ShowProgressBubble = show;
            settings.Save();
            if (!show) CloseProgressBubble();
            NotifyStateChanged();
        }

        public void SetShowHoverCard(bool show)
        {
            settings.ShowHoverCard = show;
            settings.Save();
            if (!show) CloseHoverWindow();
            NotifyStateChanged();
        }

        public void SetStartWithWindows(bool enabled)
        {
            settings.StartWithWindows = enabled;
            PetSettings.ApplyStartup(enabled, Updater.ResolveExecutablePath());
            settings.Save();
            NotifyStateChanged();
        }

        public void SetAutoUpdate(bool enabled)
        {
            settings.AutoUpdate = enabled;
            settings.Save();
            if (enabled && updater != null) updater.NotifyAutoUpdateEnabled();
            NotifyStateChanged();
        }

        public void OpenOnboardingWalkthrough()
        {
            OnboardingWindow.ShowOnce(this, settings);
        }

        void CloseProgressBubble()
        {
            isBubbleOpen = false;
            if (bubbleHideTimer != null) bubbleHideTimer.Stop();
            if (bubbleWindow != null && bubbleWindow.IsVisible) bubbleWindow.Hide();
        }

        void UpdateBubblePosition()
        {
            if (bubbleWindow == null) return;
            ScreenRectDip work, screen;
            GetScreenRectsDip(out work, out screen);
            double spriteW = 11.0 * ActivePixelSize;
            double spriteH = 9.0 * ActivePixelSize;
            double visLeft = CurrentLeftDip + StagePadX + 5.5 * activeRenderPixelSize - spriteW * 0.5;
            double visTop = CurrentTopDip + StagePadY + 9.0 * activeRenderPixelSize - spriteH;
            bubbleCard.Measure(new Size(256, 200));
            double bw = bubbleWindow.Bounds.Width > 10 ? bubbleWindow.Bounds.Width : Math.Max(140.0, bubbleCard.DesiredSize.Width + 8.0);
            double bh = bubbleWindow.Bounds.Height > 10 ? bubbleWindow.Bounds.Height : Math.Max(48.0, bubbleCard.DesiredSize.Height + 8.0);
            double desiredX = visLeft + spriteW * 0.5 - bw * 0.5;
            double x = Math.Max(work.Left + 4.0, Math.Min(work.Right - bw - 4.0, desiredX));
            double y = visTop - bh - 6.0;
            if (y < work.Top + 4.0) y = visTop + spriteH + 6.0;
            double scale = CurrentScaling;
            bubbleWindow.Position = new PixelPoint((int)Math.Round(x * scale), (int)Math.Round(y * scale));
        }

        static void RebuildPixelTail(StackPanel tail, IBrush fill)
        {
            if (tail == null) return;
            tail.Children.Clear();
            tail.IsVisible = false;
        }

        public void SetLanguage(string lang)
        {
            settings.Language = L.NormalizeLanguage(lang);
            L.Apply(settings.Language);
            settings.Save();
            lastHoverSignature = "";
            SyncActivity();
            NotifyStateChanged();
            if (LanguageChanged != null) LanguageChanged();
        }

        internal static bool BuildProgressBubbleContent(ActivitySnapshot snap, out string header, out string body, out string milestoneKey)
        {
            header = "";
            body = "";
            milestoneKey = "";
            if (snap == null || !snap.HasProgress || !snap.IsSignificantMilestone)
                return false;

            if (snap.StepsTotal > 0)
            {
                milestoneKey = snap.SessionId + "|steps|" + snap.StepsDone + "/" + snap.StepsTotal + "|" + snap.LastCompletedStepTitle;
                int leftSteps = Math.Max(0, snap.StepsTotal - snap.StepsDone);
                string tail = snap.StepsDone >= snap.StepsTotal ? L.T("bubble.all_done") : L.F("bubble.pct_left", snap.PercentLeft);
                header = L.F("bubble.steps_header", snap.StepsDone, snap.StepsTotal, tail);
                string donePart = !string.IsNullOrEmpty(snap.LastCompletedStepTitle)
                    ? L.F("bubble.done_prefix", snap.LastCompletedStepTitle)
                    : L.F("bubble.done_of", snap.StepsDone, snap.StepsTotal);
                string leftPart = leftSteps > 0
                    ? (!string.IsNullOrEmpty(snap.CurrentStepTitle) ? L.F("bubble.next_prefix", snap.CurrentStepTitle) : (leftSteps == 1 ? L.T("bubble.step_left_1") : L.F("bubble.step_left_n", leftSteps)))
                    : L.T("bubble.checklist_complete");
                body = donePart + "\n" + leftPart;
                return true;
            }

            if (snap.IsEstimatedProgress)
            {
                milestoneKey = snap.SessionId + "|est|" + (snap.PercentDone / 20) + "|" + snap.LastCompletedStepTitle;
                header = L.F("status.progress.est", snap.PercentDone, snap.PercentLeft);
                body = !string.IsNullOrEmpty(snap.LastCompletedStepTitle)
                    ? L.F("bubble.milestone_prefix", snap.LastCompletedStepTitle)
                    : snap.ActionLabel;
                return true;
            }
            return false;
        }

        void EvaluateProgressBubble(ActivitySnapshot snap)
        {
            if (snap == null) return;
            string hdr, body, key;
            bool valid = BuildProgressBubbleContent(snap, out hdr, out body, out key);
            if (!milestoneBaselineReady)
            {
                milestoneBaselineReady = true;
                lastMilestoneSignature = key;
                return;
            }
            if (!valid || string.IsNullOrEmpty(key) || string.Equals(key, lastMilestoneSignature, StringComparison.Ordinal))
                return;

            lastMilestoneSignature = key;
            if (tracker.IsInFront)
            {
                if (isBubbleOpen) CloseProgressBubble();
                return;
            }
            if (!settings.ShowProgressBubble || isHoverOpen || isMenuOpen || dragging || !IsVisible)
                return;

            var pal = PetTheme.ForSkin(ResolveEffectivePopupTheme());
            bubbleCard.Background = pal.PopoverBg;
            bubbleCard.BorderBrush = pal.BorderStrong;
            bubbleAccentBar.Background = pal.ProgressFill;
            bubbleProgressTrack.IsVisible = snap.HasProgress;
            bubbleAccentBar.IsVisible = !snap.HasProgress;
            RebuildPixelTail(bubbleTail, pal.BorderStrong);

            string chatTitle = (snap.SessionTitle ?? "").Trim();
            if (!string.IsNullOrEmpty(chatTitle))
            {
                bubbleTitleText.Text = "▪ " + chatTitle;
                bubbleTitleText.Foreground = pal.InkPrimary;
                bubbleTitleText.IsVisible = true;
            }
            else
            {
                bubbleTitleText.Text = "";
                bubbleTitleText.IsVisible = false;
            }

            bubbleHeaderText.Text = hdr;
            bubbleHeaderText.Foreground = pal.Accent;
            bubbleBodyText.Text = body;
            bubbleBodyText.Foreground = pal.InkPrimary;
            bubbleProgressTrack.Background = pal.PillHover;
            bubbleProgressTrack.Width = 210;
            bubbleProgressFill.Background = pal.ProgressFill;
            bubbleProgressFill.Width = Math.Max(4.0, 210.0 * (Math.Max(0, Math.Min(100, snap.PercentDone)) / 100.0));

            isBubbleOpen = true;
            UpdateBubblePosition();
            if (!bubbleWindow.IsVisible) bubbleWindow.Show();
            bubbleCard.Opacity = 1.0;
            bubbleHideTimer.Stop();
            bubbleHideTimer.Start();
        }

        public void SetHeadphones(bool enabled)
        {
            settings.Headphones = enabled;
            settings.Save();
            tracker.TrackMusicAudio = enabled;
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
            NotifyStateChanged();
        }

        public void SetDarkEyes(bool enabled)
        {
            settings.DarkEyes = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
            NotifyStateChanged();
        }

        public void SetNewYearsCap(bool enabled)
        {
            settings.NewYearsCap = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
            NotifyStateChanged();
        }

        public void SetIdleSnow(bool enabled)
        {
            settings.IdleSnow = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
            NotifyStateChanged();
        }

        public void ResetPosition()
        {
            settings.HasCustomFreePos = false;
            settings.Save();
            userMovedWhileInFront = false;
            SnapToTarget();
        }

        public static bool ShouldHideMascot(
            bool hideWhenInactive,
            bool hideWhenMinimized,
            bool isAppOpen,
            bool isAppMinimized,
            bool hasActiveCli,
            bool hasVisibleCli,
            bool isCliMinimized,
            bool previewMode,
            bool menuActive,
            bool hideInFullscreen = false,
            bool otherAppFullscreen = false)
        {
            return MascotCore.ShouldHideMascot(
                hideWhenInactive, hideWhenMinimized, isAppOpen, isAppMinimized,
                hasActiveCli, hasVisibleCli, isCliMinimized, previewMode, menuActive,
                hideInFullscreen, otherAppFullscreen);
        }

        bool SyncVisibility()
        {
            ScreenRectDip work, screen;
            GetScreenRectsDip(out work, out screen);
            bool otherFs = tracker.IsOtherAppFullscreen &&
                (tracker.FullscreenBoundsDip.IsEmpty ||
                 !(tracker.FullscreenBoundsDip.Right <= screen.Left || tracker.FullscreenBoundsDip.Left >= screen.Right ||
                   tracker.FullscreenBoundsDip.Bottom <= screen.Top || tracker.FullscreenBoundsDip.Top >= screen.Bottom));

            bool shouldHide = ShouldHideMascot(
                settings.HideWhenInactive, settings.HideWhenMinimized,
                tracker.IsAppOpen, tracker.IsAppMinimized,
                tracker.HasActiveCli, tracker.HasVisibleCli, tracker.IsCliMinimized,
                previewMode, isMenuOpen,
                settings.HideInFullscreen, otherFs);

            if (shouldHide)
            {
                hoverLeaveTimer.Stop();
                CloseHoverWindow();
                CloseProgressBubble();
                if (IsVisible) Hide();
                return true;
            }
            if (!IsVisible)
            {
                if (!dragging) CommitEffectiveSizeNow();
                double dx, dy;
                ComputeDesiredPositionDip(out dx, out dy, targetEffectivePixelSize);
                SetPositionDip(dx, dy);
                double fx = dx + StagePadX + 5.5 * targetEffectivePixelSize;
                double fy = dy + StagePadY + 9.0 * targetEffectivePixelSize;
                targetLeftDip = fx;
                targetTopDip = fy;
                moveState.Reset(fx, fy, activeRenderPixelSize);
                if (mascot != null) { mascot.SetTransitionScale(1.0, 1.0); mascot.SetVisualScale(1.0); }
                Show();
                ConfigureNativeOverlayWindow(this);
            }
            return false;
        }

        internal string EffectiveSkin { get { return ResolveEffectiveSkin(); } }
        internal string EffectivePopupTheme { get { return ResolveEffectivePopupTheme(); } }

        string ResolveEffectivePopupTheme()
        {
            return settings.ResolveEffectivePopupTheme(ResolveEffectiveSkin());
        }

        string ResolveEffectiveSkin()
        {
            if (!previewMode && tracker.IsGeminiInFront && settings.AutoGeminiSkin)
                return MascotCore.GeminiSkin;
            return MascotCore.NormalizeSkin(settings.Skin);
        }

        ActivitySnapshot BuildGeminiSnapshot()
        {
            return new ActivitySnapshot
            {
                Mood = MascotMood.Idle,
                SessionId = "gemini-app",
                SessionTitle = "Google Gemini",
                Source = "Google Gemini",
                ActionLabel = "At rest · Gemini ready",
                FocusDetail = tracker.WindowBoundsDip.Height > 0 && tracker.WindowBoundsDip.Height < 280 ? "Mini Chat Bar" : "Gemini Desktop App",
                IsBusy = false,
                UpdatedAt = DateTime.Now,
            };
        }

        MascotMood ResolveCurrentMood()
        {
            if (previewMode) return previewMood;
            if (tracker.IsGeminiInFront) return MascotMood.Idle;
            var actives = monitor.ActiveSessions;
            int activeCount = actives != null ? actives.Count : 0;
            bool hasSurface = !tracker.WindowBoundsDip.IsEmpty;

            var focused = monitor.FocusedSession;
            if (!tracker.IsInFront || settings.PinAboveTaskbar || !hasSurface)
            {
                if (activeCount >= 2) return MascotMood.Multitasking;
                if (activeCount == 1) return actives[0].Mood;
                if ((focused != null && focused.IsQuotaExhausted) || (monitor.Latest != null && monitor.Latest.IsQuotaExhausted))
                    return MascotMood.QuotaExhausted;
                if (monitor.Latest != null && monitor.Latest.Mood != MascotMood.Idle && monitor.Latest.Mood != MascotMood.Sleeping)
                    return monitor.Latest.Mood;
                if ((focused != null && focused.IsLowQuota) || (monitor.Latest != null && monitor.Latest.IsLowQuota))
                    return MascotMood.LowUsage;
                return monitor.Latest.Mood;
            }

            if (focused != null && focused.IsBusy) return focused.Mood;
            if (focused != null) return focused.Mood;
            return monitor.Latest.Mood;
        }

        static bool IsBusyWorkMood(MascotMood mood)
        {
            return mood == MascotMood.Thinking || mood == MascotMood.Typing || mood == MascotMood.Working ||
                   mood == MascotMood.Terminal || mood == MascotMood.Browsing || mood == MascotMood.Reading ||
                   mood == MascotMood.Searching || mood == MascotMood.Delegating || mood == MascotMood.Multitasking;
        }

        void ApplyResolvedMascotState()
        {
            if (mascot == null) return;
            var focused = monitor.FocusedSession;
            string focusedId = focused != null ? (focused.SessionId ?? "") : "";
            if (!string.Equals(focusedId, lastFocusedSessionId, StringComparison.OrdinalIgnoreCase))
            {
                lastFocusedSessionId = focusedId;
                lastBusySwitchAt = DateTime.MinValue;
            }

            MascotMood nextMood = ResolveCurrentMood();
            if (!previewMode && IsBusyWorkMood(lastAppliedMood) && IsBusyWorkMood(nextMood) &&
                nextMood != lastAppliedMood &&
                (DateTime.UtcNow - lastBusySwitchAt).TotalMilliseconds < MinBusyDwellMs)
            {
                nextMood = lastAppliedMood;
            }

            if (nextMood != lastAppliedMood)
            {
                lastAppliedMood = nextMood;
                lastBusySwitchAt = DateTime.UtcNow;
            }
            var actives = monitor.ActiveSessions;
            bool insideFocusedSurface = tracker.IsInFront && !settings.PinAboveTaskbar && !tracker.WindowBoundsDip.IsEmpty;
            ActivitySnapshot activeSnap = null;
            if (insideFocusedSurface && focused != null)
            {
                activeSnap = focused;
            }
            else if (actives != null && actives.Count == 1)
            {
                activeSnap = actives[0];
            }
            else if (actives != null && actives.Count >= 2)
            {
                foreach (var a in actives)
                {
                    if (a != null && a.IsQuotaExhausted) { activeSnap = a; break; }
                }
                if (activeSnap == null)
                {
                    foreach (var a in actives)
                    {
                        if (a != null && a.IsLowQuota) { activeSnap = a; break; }
                    }
                }
                if (activeSnap == null) activeSnap = actives[0];
            }
            else
            {
                activeSnap = (focused != null && (focused.IsQuotaExhausted || focused.IsLowQuota))
                    ? focused
                    : (monitor.Latest ?? focused);
            }
            if (!previewMode && nextMood == MascotMood.Idle && activeSnap != null)
            {
                if (activeSnap.IsQuotaExhausted)
                    nextMood = MascotMood.QuotaExhausted;
                else if (activeSnap.IsLowQuota)
                    nextMood = MascotMood.LowUsage;
            }

            mascot.ActiveSessionCount = previewMode ? 3 : (actives != null && actives.Count > 0 ? actives.Count : 3);
            mascot.LimitScope = previewMode
                ? (nextMood == MascotMood.LowUsage || nextMood == MascotMood.QuotaExhausted ? QuotaLimitScope.Both : QuotaLimitScope.None)
                : ((tracker.IsGeminiInFront || activeSnap == null) ? QuotaLimitScope.None : activeSnap.LimitScope);
            mascot.IsLowUsage = previewMode
                ? (nextMood == MascotMood.LowUsage)
                : (!tracker.IsGeminiInFront && activeSnap != null && activeSnap.IsLowQuota && !activeSnap.IsQuotaExhausted &&
                   nextMood != MascotMood.QuotaExhausted && nextMood != MascotMood.LowUsage);
            string desiredSkin = ResolveEffectiveSkin();
            if (mascot.SkinName != desiredSkin)
            {
                mascot.SetSkin(desiredSkin);
                NotifyStateChanged();
            }
            mascot.ShowHeadphones = settings.Headphones;
            mascot.IsPlayingMusic = settings.Headphones && (tracker.IsMusicPlaying || (previewMode && previewMood == MascotMood.Listening));
            mascot.ShowNewYearsCap = settings.NewYearsCap;
            mascot.ShowIdleSnow = settings.IdleSnow;
            mascot.DarkEyes = settings.DarkEyes;
            mascot.Mood = nextMood;
        }

        void SyncActivity()
        {
            ApplyResolvedMascotState();
            if (isHoverOpen || !previewMode)
                RenderHoverContent();
            if (!previewMode && mascot != null)
            {
                if (tracker.IsInFront)
                {
                    if (isBubbleOpen) CloseProgressBubble();
                }
                var bubbleSnap = (tracker.IsInFront && monitor.FocusedSession != null)
                    ? monitor.FocusedSession
                    : ((monitor.ActiveSessions != null && monitor.ActiveSessions.Count == 1) ? monitor.ActiveSessions[0] : monitor.Latest);
                EvaluateProgressBubble(bubbleSnap);
            }
        }

        static string BuildHoverSignature(string skin, string nowPlaying, bool preview, MascotMood previewMood, ActivitySnapshot single, IList<ActivitySnapshot> actives)
        {
            var sb = new System.Text.StringBuilder(256);
            sb.Append(skin).Append('|').Append(nowPlaying).Append('|').Append(preview ? (int)previewMood : -1);
            if (!preview && actives != null && actives.Count > 1)
            {
                for (int i = 0; i < actives.Count; i++) AppendSnapSig(sb, actives[i]);
            }
            else if (!preview && single != null)
            {
                AppendSnapSig(sb, single);
            }
            return sb.ToString();
        }

        static void AppendSnapSig(System.Text.StringBuilder sb, ActivitySnapshot s)
        {
            sb.Append(';').Append((int)s.Mood).Append('|').Append(s.SessionTitle).Append('|')
              .Append(s.ActionLabel).Append('|').Append(s.FocusDetail).Append('|')
              .Append(s.LastModelName).Append('|').Append((int)s.LimitScope).Append('|')
              .Append(s.QuotaResetText).Append('|').Append(s.HasProgress ? 1 : 0).Append('|')
              .Append(s.IsEstimatedProgress ? 1 : 0).Append('|').Append(s.PercentDone).Append('|')
              .Append(s.StepsDone).Append('/').Append(s.StepsTotal).Append('|')
              .Append(s.StepsInProgress).Append('|').Append(s.IsBusy ? 1 : 0);
        }

        void RenderHoverContent()
        {
            string effectiveSkin = ResolveEffectiveSkin();
            string effectiveTheme = ResolveEffectivePopupTheme();
            var pal = PetTheme.ForSkin(effectiveTheme);
            hoverCard.Background = pal.PopoverBg;
            hoverCard.BorderBrush = pal.BorderStrong;
            hoverAccentBar.Background = pal.ProgressFill;

            string nowPlaying = (settings.Headphones && (tracker.IsMusicPlaying || (previewMode && previewMood == MascotMood.Listening)))
                ? (!string.IsNullOrWhiteSpace(tracker.NowPlayingTrack) ? tracker.NowPlayingTrack : "Audio Playing")
                : "";

            bool showGeminiCard = !previewMode && tracker.IsGeminiInFront;
            var actives = showGeminiCard ? null : monitor.ActiveSessions;
            ActivitySnapshot single = showGeminiCard
                ? BuildGeminiSnapshot()
                : ((!previewMode && (actives == null || actives.Count <= 1))
                    ? ((actives != null && actives.Count == 1) ? actives[0] : monitor.Latest)
                    : null);

            bool anyProgressBar = !previewMode && ((single != null && single.HasProgress) ||
                (actives != null && actives.Exists(s => s != null && s.HasProgress)));
            hoverAccentBar.IsVisible = !anyProgressBar;

            string sig = BuildHoverSignature(effectiveTheme, nowPlaying, previewMode, previewMood, single, actives);
            if (string.Equals(sig, lastHoverSignature, StringComparison.Ordinal))
                return;
            lastHoverSignature = sig;

            double savedY = sessionScroll.Offset.Y;
            cardHeaderWrap.Children.Clear();
            sessionList.Children.Clear();

            if (previewMode)
            {
                sessionScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                sessionList.Children.Add(BuildSessionItem(new ActivitySnapshot
                {
                    Mood = previewMood,
                    SessionTitle = "Preview Mode",
                    ActionLabel = ActivityMonitor.MoodDefaultLabel(previewMood),
                    FocusDetail = previewMood == MascotMood.LowUsage
                        ? "Gemini (High) · 5-hour & weekly usage limits low"
                        : (previewMood == MascotMood.QuotaExhausted
                            ? "Resets in 2h 15m · Live Mode to resume"
                            : (OperatingSystem.IsMacOS()
                                ? "Menu bar → Preview Mood → Live Mode to resume tracking"
                                : "Right-click → Live Mode to resume tracking")),
                    LastModelName = (previewMood == MascotMood.LowUsage || previewMood == MascotMood.QuotaExhausted) ? "Gemini (High)" : "",
                    LimitScope = (previewMood == MascotMood.LowUsage || previewMood == MascotMood.QuotaExhausted) ? QuotaLimitScope.Both : QuotaLimitScope.None,
                }, pal, false, nowPlaying));
                return;
            }

            if (actives != null && actives.Count > 1)
            {
                var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                if (!string.IsNullOrEmpty(nowPlaying))
                {
                    var npBadge = BuildNowPlayingBadge(nowPlaying, pal);
                    DockPanel.SetDock(npBadge, Dock.Right);
                    hdr.Children.Add(npBadge);
                }
                else if (actives.Count > 2)
                {
                    var scrollHint = new TextBlock
                    {
                        Text = "Scroll ↕",
                        Foreground = pal.InkMuted,
                        FontSize = 10.5,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        FontFamily = PetTheme.UiFont,
                    };
                    DockPanel.SetDock(scrollHint, Dock.Right);
                    hdr.Children.Add(scrollHint);
                }
                hdr.Children.Add(new TextBlock
                {
                    Text = L.F("status.sessions", actives.Count),
                    Foreground = pal.InkPrimary,
                    FontSize = 11.5,
                    FontWeight = FontWeight.SemiBold,
                    FontFamily = PetTheme.UiFont,
                });
                cardHeaderWrap.Children.Add(hdr);
                sessionScroll.VerticalScrollBarVisibility = actives.Count > 2 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
                for (int i = 0; i < actives.Count; i++)
                    sessionList.Children.Add(BuildSessionItem(actives[i], pal, i > 0, ""));
                if (actives.Count > 2 && savedY > 0)
                    sessionScroll.Offset = new Vector(sessionScroll.Offset.X, savedY);
            }
            else
            {
                sessionScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                sessionList.Children.Add(BuildSessionItem(single, pal, false, nowPlaying));
            }
        }

        Border BuildNowPlayingBadge(string track, PetTheme.SkinPalette pal)
        {
            return new Border
            {
                Background = pal.PillHover,
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(7, 2, 7, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "♪ " + track,
                    Foreground = pal.Accent,
                    FontSize = 10,
                    FontWeight = FontWeight.SemiBold,
                    FontFamily = PetTheme.UiFont,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = CardWidth - 48,
                },
            };
        }

        Control BuildSessionItem(ActivitySnapshot snap, PetTheme.SkinPalette pal, bool withTopDivider, string nowPlayingBadge)
        {
            var stack = new StackPanel();
            if (withTopDivider)
            {
                stack.Children.Add(new Border
                {
                    Height = 1,
                    Background = pal.BorderSubtle,
                    Margin = new Thickness(0, 8, 0, 8),
                });
            }

            double innerW = CardWidth - 34;
            if (!string.IsNullOrEmpty(nowPlayingBadge))
            {
                var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
                var np = BuildNowPlayingBadge(nowPlayingBadge, pal);
                DockPanel.SetDock(np, Dock.Right);
                np.HorizontalAlignment = HorizontalAlignment.Right;
                topRow.Children.Add(np);
                stack.Children.Add(topRow);
            }

            var titleGrid = new Grid();
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });

            var dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = PetTheme.DotBrushForMood(snap.Mood, ResolveEffectiveSkin()),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 7, 0),
            };
            Grid.SetColumn(dot, 0);
            titleGrid.Children.Add(dot);

            var titleTb = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(snap.SessionTitle) ? snap.Source : snap.SessionTitle,
                Foreground = pal.InkSecondary,
                FontSize = 11.2,
                FontWeight = FontWeight.SemiBold,
                FontFamily = PetTheme.UiFont,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.None,
            };
            Grid.SetColumn(titleTb, 1);
            titleGrid.Children.Add(titleTb);
            stack.Children.Add(titleGrid);

            stack.Children.Add(new TextBlock
            {
                Text = snap.ActionLabel,
                Foreground = pal.InkPrimary,
                FontSize = 12.5,
                FontWeight = FontWeight.SemiBold,
                FontFamily = PetTheme.UiFont,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0),
            });

            if (!string.IsNullOrWhiteSpace(snap.FocusDetail) &&
                !string.Equals(snap.FocusDetail, snap.ActionLabel, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(snap.FocusDetail, snap.SessionTitle, StringComparison.OrdinalIgnoreCase))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = snap.FocusDetail,
                    Foreground = pal.InkMuted,
                    FontSize = 11,
                    FontFamily = PetTheme.UiFont,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0),
                });
            }

            if ((snap.IsLowQuota || snap.IsQuotaExhausted || snap.Mood == MascotMood.LowUsage || snap.Mood == MascotMood.QuotaExhausted) &&
                (!string.IsNullOrEmpty(snap.LastModelName) || snap.LimitScope != QuotaLimitScope.None))
            {
                string badgeText = "";
                if (!string.IsNullOrEmpty(snap.LastModelName))
                    badgeText = snap.LastModelName;
                if (snap.LimitScope != QuotaLimitScope.None)
                    badgeText = !string.IsNullOrEmpty(badgeText)
                        ? (badgeText + " · " + MascotCore.FormatQuotaScopeBadge(snap.LimitScope))
                        : MascotCore.FormatQuotaScopeBadge(snap.LimitScope);
                if (!string.IsNullOrEmpty(badgeText))
                {
                    stack.Children.Add(new Border
                    {
                        Background = pal.PillHover,
                        BorderBrush = pal.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(6, 2, 6, 2),
                        Margin = new Thickness(0, 5, 0, 0),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Child = new TextBlock
                        {
                            Text = badgeText,
                            Foreground = pal.Accent,
                            FontSize = 10,
                            FontWeight = FontWeight.SemiBold,
                            FontFamily = PetTheme.UiFont,
                        },
                    });
                }
            }

            if (snap.HasProgress)
            {
                double doneW = innerW * (snap.PercentDone / 100.0);
                double activeSliceW = (snap.StepsInProgress > 0 && snap.StepsTotal > 0 && snap.PercentDone < 100)
                    ? Math.Min(innerW - doneW, innerW * (snap.StepsInProgress / (double)snap.StepsTotal))
                    : 0;

                var barRow = new StackPanel { Orientation = Orientation.Horizontal };
                if (doneW > 0)
                {
                    barRow.Children.Add(new Border
                    {
                        Height = 5,
                        Width = Math.Max(4, doneW),
                        CornerRadius = activeSliceW > 0 ? new CornerRadius(2.5, 0, 0, 2.5) : new CornerRadius(2.5),
                        Background = pal.ProgressFill,
                    });
                }
                if (activeSliceW > 1)
                {
                    barRow.Children.Add(new Border
                    {
                        Height = 5,
                        Width = activeSliceW,
                        CornerRadius = doneW > 0 ? new CornerRadius(0, 2.5, 2.5, 0) : new CornerRadius(2.5),
                        Background = pal.ActiveSliceFill,
                    });
                }
                stack.Children.Add(new Border
                {
                    Height = 5,
                    Width = innerW,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(2.5),
                    Background = pal.PillHover,
                    Child = barRow,
                    Margin = new Thickness(0, 8, 0, 4),
                });

                string stepInfo = snap.StepsTotal > 0 ? ("  ·  " + snap.StepsDone + "/" + snap.StepsTotal + " steps") : "";
                string pctText = snap.IsEstimatedProgress
                    ? L.F("status.progress.est", snap.PercentDone, snap.PercentLeft)
                    : (L.F("status.progress.exact", snap.PercentDone, snap.PercentLeft) + stepInfo);
                stack.Children.Add(new TextBlock
                {
                    Text = pctText,
                    Foreground = pal.InkSecondary,
                    FontSize = 10.8,
                    FontFamily = PetTheme.UiFont,
                });
            }
            else if (snap.IsBusy)
            {
                stack.Children.Add(new Border
                {
                    Height = 4,
                    Width = innerW,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(2),
                    Background = pal.PillHover,
                    Child = new Border
                    {
                        Height = 4,
                        Width = innerW * 0.28,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        CornerRadius = new CornerRadius(2),
                        Background = pal.ActiveSliceFill,
                    },
                    Margin = new Thickness(0, 8, 0, 4),
                });
            }

            return stack;
        }

        void PollTarget()
        {
            tracker.TrackCliWindows = settings.CliPlacement != "off";
            tracker.TrackMusicAudio = settings.Headphones;
            tracker.Poll(CurrentScaling, GetAllScreensDip());

            monitor.PreferredChatCandidates = tracker.ActiveChatCandidates;
            monitor.PreferredChatTitle = tracker.ActiveChatTitle;
            monitor.PreferredSource = tracker.IsCliInFront ? "Antigravity CLI" : "";
            monitor.PreferAppOnly = tracker.IsInFront && !tracker.IsCliInFront;

            int curAccountEpoch = monitor.AccountSwitchedEpoch;
            if (curAccountEpoch != lastAccountSwitchedEpoch)
            {
                lastAccountSwitchedEpoch = curAccountEpoch;
                lastHoverSignature = "";
                CloseProgressBubble();
            }

            if (!previewMode)
                ApplyResolvedMascotState();

            if (SyncVisibility()) return;

            bool nowInFront = tracker.IsInFront;
            bool nowOnChatScreen = !settings.PinAboveTaskbar && nowInFront && !tracker.IsMinimized && !tracker.WindowBoundsDip.IsEmpty;

            if (nowInFront && isHoverOpen)
                CloseHoverWindow();

            if (nowOnChatScreen && !wasOnChatScreen)
                userMovedWhileInFront = false;
            wasOnChatScreen = nowOnChatScreen;

            if (nowOnChatScreen && userMovedWhileInFront) return;
            if (!dragging) UpdateTargetEffectiveSize();

            double dx, dy;
            ComputeDesiredPositionDip(out dx, out dy, targetEffectivePixelSize);
            targetLeftDip = dx + StagePadX + 5.5 * targetEffectivePixelSize;
            targetTopDip = dy + StagePadY + 9.0 * targetEffectivePixelSize;
            UpdateMascotEyeGaze();
        }

        void UpdateMascotEyeGaze()
        {
            if (mascot == null || mascot.Mood != MascotMood.Idle) return;
            double cx, cy;
            if (!PlatformWindowTracker.TryGetCursorDip(CurrentScaling, out cx, out cy)) return;
            double footX = CurrentLeftDip + StagePadX + 5.5 * activeRenderPixelSize;
            double footY = CurrentTopDip + StagePadY + 9.0 * activeRenderPixelSize;
            double eyeCenterX = footX;
            double eyeCenterY = footY - 5.6 * ActivePixelSize;
            double nx, ny;
            MascotCore.NormalizeLookOffset(cx - eyeCenterX, cy - eyeCenterY, out nx, out ny);
            mascot.SetLookOffset(nx, ny);
        }

        void TickSmoothGlide()
        {
            DateTime now = DateTime.UtcNow;
            double dt = Math.Min(0.05, Math.Max(0.001, (now - lastAnimTime).TotalSeconds));
            lastAnimTime = now;
            if (dragging || isMenuOpen || !IsVisible || double.IsNaN(targetLeftDip)) return;

            double curFootX = CurrentLeftDip + StagePadX + 5.5 * activeRenderPixelSize;
            double curFootY = CurrentTopDip + StagePadY + 9.0 * activeRenderPixelSize;
            if (double.IsNaN(moveState.BaseX) || double.IsNaN(moveState.BaseY))
                moveState.Reset(curFootX, curFootY, activeRenderPixelSize);

            double dispFootX, dispFootY;
            if (!MascotCore.StepPlacementTransition(
                settings.TransitionStyle,
                targetLeftDip,
                targetTopDip,
                targetEffectivePixelSize,
                dt,
                ref moveState,
                out dispFootX,
                out dispFootY))
            {
                if (mascot != null)
                    mascot.SetTransitionScale(1.0, 1.0);

                if (Math.Abs(targetEffectivePixelSize - activeRenderPixelSize) > 0.02)
                {
                    RebuildMascot(targetEffectivePixelSize);
                    UpdateLayout();
                }
                else if (mascot != null)
                {
                    mascot.SetVisualScale(1.0);
                }

                double finalLeft = targetLeftDip - StagePadX - 5.5 * activeRenderPixelSize;
                double finalTop = targetTopDip - StagePadY - 9.0 * activeRenderPixelSize;
                if (Math.Abs(finalLeft - CurrentLeftDip) > 0.05 || Math.Abs(finalTop - CurrentTopDip) > 0.05)
                {
                    SetPositionDip(finalLeft, finalTop);
                    if (isBubbleOpen) UpdateBubblePosition();
                    if (isHoverOpen) UpdateHoverPosition();
                }
                return;
            }
            if (mascot != null)
            {
                mascot.SetTransitionScale(moveState.ScaleX, moveState.ScaleY);
                double scale = activeRenderPixelSize > 0.1 && moveState.DisplayPx > 0.1
                    ? (moveState.DisplayPx / activeRenderPixelSize)
                    : 1.0;
                mascot.SetVisualScale(scale);
            }
            SetPositionDip(
                dispFootX - StagePadX - 5.5 * activeRenderPixelSize,
                dispFootY - StagePadY - 9.0 * activeRenderPixelSize);
            if (isBubbleOpen) UpdateBubblePosition();
            if (isHoverOpen) UpdateHoverPosition();
        }

        void SnapToTarget()
        {
            tracker.TrackCliWindows = settings.CliPlacement != "off";
            tracker.Poll(CurrentScaling, GetAllScreensDip());
            wasOnChatScreen = !settings.PinAboveTaskbar && tracker.IsInFront && !tracker.IsMinimized && !tracker.WindowBoundsDip.IsEmpty;
            if (!dragging) CommitEffectiveSizeNow();
            double dx, dy;
            ComputeDesiredPositionDip(out dx, out dy, targetEffectivePixelSize);
            SetPositionDip(dx, dy);
            double fx = dx + StagePadX + 5.5 * targetEffectivePixelSize;
            double fy = dy + StagePadY + 9.0 * targetEffectivePixelSize;
            targetLeftDip = fx;
            targetTopDip = fy;
            moveState.Reset(fx, fy, activeRenderPixelSize);
            if (mascot != null)
            {
                mascot.SetTransitionScale(1.0, 1.0);
                mascot.SetVisualScale(1.0);
            }
            SyncVisibility();
        }

        public static void PlaceInCorner(
            string corner,
            ScreenRectDip workArea,
            ScreenRectDip screenBounds,
            double spriteW,
            double spriteH,
            double padX,
            double padY,
            out double leftDip,
            out double topDip)
        {
            string normalized = PetSettings.NormalizeCorner(corner);
            double petW = spriteW + padX * 2;
            bool isTaskbar = normalized.StartsWith("taskbar-", StringComparison.Ordinal);

            if (normalized.EndsWith("-left", StringComparison.Ordinal))
                leftDip = workArea.Left + 8.0;
            else if (normalized.EndsWith("-center", StringComparison.Ordinal))
                leftDip = workArea.Left + (workArea.Width - petW) * 0.5;
            else
                leftDip = workArea.Right - petW - 8.0;

            if (isTaskbar)
            {
                double bottomGap = screenBounds.Bottom - workArea.Bottom;
                double topGap = workArea.Top - screenBounds.Top;
                if (bottomGap >= 16.0)
                {
                    topDip = workArea.Bottom + (bottomGap - spriteH) * 0.5 - padY;
                }
                else if (topGap >= 16.0)
                {
                    topDip = screenBounds.Top + (topGap - spriteH) * 0.5 - padY;
                }
                else
                {
                    double barH = Math.Max(spriteH + 8.0, 44.0);
                    topDip = screenBounds.Bottom - barH + (barH - spriteH) * 0.5 - padY;
                }
            }
            else if (normalized.StartsWith("bottom-", StringComparison.Ordinal))
            {
                topDip = workArea.Bottom - spriteH - padY;
            }
            else
            {
                topDip = workArea.Top + 8.0;
            }
        }

        void ComputeDesiredPositionDip(out double petLeft, out double petTop, double? pxOverride = null)
        {
            ScreenRectDip work, screen;
            GetScreenRectsDip(out work, out screen);
            double usePx = pxOverride ?? targetEffectivePixelSize;
            double spriteW = 11.0 * usePx;
            double spriteH = 9.0 * usePx;
            double petW = spriteW + StagePadX * 2;
            string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);
            string awayCorner = ResolveAwayCornerForPlatform(OperatingSystem.IsMacOS(), tracker.IsAnyAntigravityOpen, effectiveCorner);

            bool targetFullscreen = !settings.PinAboveTaskbar && tracker.IsInFront && !tracker.IsMinimized && tracker.IsTargetFullscreen;
            ScreenRectDip effectiveWork = targetFullscreen ? screen : work;

            if (!settings.PinAboveTaskbar && tracker.IsInFront && !tracker.IsMinimized && !tracker.WindowBoundsDip.IsEmpty)
            {
                var winDip = tracker.WindowBoundsDip;
                if (tracker.IsCliInFront && settings.CliPlacement != "off")
                {
                    string cli = PetSettings.NormalizeCliPlacement(settings.CliPlacement);
                    bool isLeft = cli.EndsWith("-left", StringComparison.Ordinal);
                    bool isCenter = cli.EndsWith("-center", StringComparison.Ordinal);
                    bool isTop = cli.StartsWith("top-", StringComparison.Ordinal);
                    petLeft = isLeft ? (winDip.Left + 22.0 - StagePadX)
                        : isCenter ? (winDip.Left + (winDip.Width - petW) * 0.5)
                        : (winDip.Right - 22.0 - spriteW - StagePadX);
                    double vBot = isTop
                        ? Math.Max(effectiveWork.Top + spriteH + 6.0, winDip.Top + 2.0)
                        : Math.Min(effectiveWork.Bottom, winDip.Bottom - 20.0);
                    petTop = vBot - spriteH - StagePadY;
                }
                else
                {
                    // Perch neatly along the bottom-right composer area or top-right header edge inside Antigravity
                    double rightInset = Math.Min(42.0, Math.Max(22.0, winDip.Width * 0.04));
                    petLeft = winDip.Right - rightInset - spriteW - StagePadX;
                    double perchBottom = Math.Max(effectiveWork.Top + spriteH + 8.0, winDip.Top + 28.0);
                    petTop = perchBottom - spriteH - StagePadY;
                }
            }
            else if (settings.HasCustomFreePos)
            {
                petLeft = settings.FreeX;
                petTop = settings.FreeY;
            }
            else
            {
                PlaceInCorner(awayCorner, work, screen, spriteW, spriteH, StagePadX, StagePadY, out petLeft, out petTop);
            }

            bool pinnedAway = !tracker.IsInFront || settings.PinAboveTaskbar;
            bool allowBar = targetFullscreen || (pinnedAway && (settings.HasCustomFreePos || awayCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase)));
            ScreenRectDip clampX = targetFullscreen ? screen : work;
            double maxBottom = allowBar ? Math.Max(work.Bottom, screen.Bottom) : work.Bottom;
            double minTop = allowBar ? Math.Min(work.Top, screen.Top) : work.Top;
            petLeft = Math.Max(clampX.Left - StagePadX, Math.Min(clampX.Right - spriteW - StagePadX, petLeft));
            petTop = Math.Max(minTop - StagePadY * 0.4, Math.Min(maxBottom - spriteH - StagePadY, petTop));
        }

        // ---- Dead-Center Website-Themed Hover Progress Card ----

        public void HideHoverCard()
        {
            CloseHoverWindow();
        }

        void CloseHoverWindow()
        {
            isHoverOpen = false;
            if (hoverWindow.IsVisible) hoverWindow.Hide();
        }

        void UpdateHoverPosition()
        {
            ScreenRectDip work, screen;
            GetScreenRectsDip(out work, out screen);
            double spriteW = 11.0 * ActivePixelSize;
            double spriteH = 9.0 * ActivePixelSize;
            hoverCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double popupW = hoverWindow.Width > 10 && !double.IsNaN(hoverWindow.Width)
                ? hoverWindow.Width
                : Math.Max(CardWidth + 12.0, hoverCard.DesiredSize.Width);
            double popupH = hoverWindow.Bounds.Height > 10
                ? hoverWindow.Bounds.Height
                : Math.Max(70.0, hoverCard.DesiredSize.Height);

            double winLeft = CurrentLeftDip + (5.5 * activeRenderPixelSize - spriteW * 0.5);
            double winTop = CurrentTopDip + (9.0 * activeRenderPixelSize - spriteH);
            string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);
            string awayCorner = ResolveAwayCornerForPlatform(OperatingSystem.IsMacOS(), tracker.IsAnyAntigravityOpen, effectiveCorner);
            bool inTaskbar = !settings.HasCustomFreePos && (!tracker.IsInFront || settings.PinAboveTaskbar) &&
                             awayCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase);
            bool nearBottom = (winTop + StagePadY + spriteH) > (work.Bottom - 70.0);
            bool dockTopEdge = winTop < work.Top + 12.0;

            double x, y;
            if (inTaskbar || nearBottom)
            {
                double desiredX = winLeft + StagePadX + spriteW * 0.5 - popupW * 0.5;
                x = Math.Max(work.Left + 4.0, Math.Min(work.Right - popupW - 4.0, desiredX));
                y = dockTopEdge ? (winTop + StagePadY + spriteH) : (winTop + StagePadY - popupH);
                if (y < work.Top + 4.0 && !dockTopEdge) y = winTop + StagePadY + spriteH;
            }
            else
            {
                bool openOnRight = winLeft < work.Left + popupW + 24.0;
                x = openOnRight
                    ? (winLeft + StagePadX + spriteW + 4.0)
                    : Math.Max(work.Left + 4.0, winLeft + StagePadX - popupW - 4.0);
                y = Math.Max(work.Top + 4.0, Math.Min(work.Bottom - popupH - 4.0, winTop + StagePadY * 0.35));
            }

            double scale = CurrentScaling;
            hoverWindow.Position = new PixelPoint((int)Math.Round(x * scale), (int)Math.Round(y * scale));
        }

        void ShowCard()
        {
            hoverLeaveTimer.Stop();
            CloseProgressBubble();
            if (!settings.ShowHoverCard || dragging || isMenuOpen || tracker.IsInFront || !IsVisible) return;
            RenderHoverContent();

            if (!isHoverOpen)
            {
                hoverCard.Opacity = 0;
                cardScale.ScaleX = 0.96;
                cardScale.ScaleY = 0.96;
                cardSlide.Y = 4;
                isHoverOpen = true;
                UpdateHoverPosition();
                hoverWindow.Show();
                hoverWindow.Topmost = false;
                hoverWindow.Topmost = true;
            }
            UpdateHoverPosition();
            hoverCard.Opacity = 1.0;
            cardScale.ScaleX = 1.0;
            cardScale.ScaleY = 1.0;
            cardSlide.Y = 0;
        }

        void ScheduleHideCard()
        {
            hoverLeaveTimer.Stop();
            hoverLeaveTimer.Start();
        }

        void HideCard()
        {
            if (!isHoverOpen) return;
            if (!stage.IsPointerOver && !hoverCard.IsPointerOver)
            {
                hoverCard.Opacity = 0;
                CloseHoverWindow();
            }
        }

        // ---- Pointer Drag + Clicks + Dark Website-Themed Context Menu ----

        void OnPetPointerPressed(object sender, PointerPressedEventArgs e)
        {
            var pt = e.GetCurrentPoint(this);
            bool isRightClick = pt.Properties.IsRightButtonPressed ||
                (OperatingSystem.IsMacOS() && pt.Properties.IsLeftButtonPressed && e.KeyModifiers.HasFlag(KeyModifiers.Control));
            if (isRightClick)
            {
                if (!ShouldAllowRightClickContextMenu(OperatingSystem.IsMacOS()))
                {
                    e.Handled = true;
                    return;
                }
                CloseHoverWindow();
                OpenContextMenu(e);
                e.Handled = true;
                return;
            }
            if (!pt.Properties.IsLeftButtonPressed) return;

            wokeFromSleepOnPress = false;
            if (!previewMode && mascot != null && mascot.Mood == MascotMood.Sleeping)
            {
                wokeFromSleepOnPress = true;
                monitor.WakeUp();
                SyncActivity();
                mascot.Poke();
            }

            mouseDown = true;
            dragging = false;
            var screenPt = this.PointToScreen(pt.Position);
            dragStartCursorPx = screenPt;
            dragStartLeftDip = CurrentLeftDip;
            dragStartTopDip = CurrentTopDip;
            e.Pointer.Capture(stage);
            e.Handled = true;
        }

        void OnPetPointerMoved(object sender, PointerEventArgs e)
        {
            if (!mouseDown || settings.LockPosition) return;
            var screenPt = this.PointToScreen(e.GetPosition(this));
            double dxPx = screenPt.X - dragStartCursorPx.X;
            double dyPx = screenPt.Y - dragStartCursorPx.Y;

            if (!dragging)
            {
                if (Math.Abs(dxPx) < DragThresholdPx && Math.Abs(dyPx) < DragThresholdPx) return;
                dragging = true;
                if (mascot != null) mascot.CancelHurt();
                CloseHoverWindow();
            }

            double s = CurrentScaling;
            double nx = dragStartLeftDip + dxPx / s;
            double ny = dragStartTopDip + dyPx / s;
            SetPositionDip(nx, ny);
            double fx = nx + StagePadX + 5.5 * activeRenderPixelSize;
            double fy = ny + StagePadY + 9.0 * activeRenderPixelSize;
            targetLeftDip = fx;
            targetTopDip = fy;
            moveState.Reset(fx, fy, ActivePixelSize);
            if (mascot != null) mascot.SetTransitionScale(1.0, 1.0);
        }

        void OnPetPointerReleased(object sender, PointerReleasedEventArgs e)
        {
            if (!mouseDown) return;
            mouseDown = false;
            try { e.Pointer.Capture(null); } catch { }

            if (!dragging)
            {
                if (wokeFromSleepOnPress)
                {
                    wokeFromSleepOnPress = false;
                    return;
                }
                if (mascot != null) mascot.RegisterClick();
                return;
            }
            wokeFromSleepOnPress = false;

            dragging = false;
            double fx = CurrentLeftDip + StagePadX + 5.5 * activeRenderPixelSize;
            double fy = CurrentTopDip + StagePadY + 9.0 * activeRenderPixelSize;
            targetLeftDip = fx;
            targetTopDip = fy;
            if (mascot != null) mascot.SetTransitionScale(1.0, 1.0);
            if (tracker.IsInFront && !settings.PinAboveTaskbar)
            {
                moveState.Reset(fx, fy, ActivePixelSize);
                userMovedWhileInFront = true;
            }
            else
            {
                settings.HasCustomFreePos = true;
                double nextPx = ResolveCurrentEffectivePixelSize();
                targetEffectivePixelSize = nextPx;
                if (Math.Abs(nextPx - activeRenderPixelSize) > 0.02)
                {
                    RebuildMascot(nextPx);
                    SetPositionDip(fx - StagePadX - 5.5 * activeRenderPixelSize, fy - StagePadY - 9.0 * activeRenderPixelSize);
                }
                else if (mascot != null)
                {
                    mascot.SetVisualScale(1.0);
                }
                moveState.Reset(fx, fy, activeRenderPixelSize);
                settings.FreeX = CurrentLeftDip;
                settings.FreeY = CurrentTopDip;
                settings.Save();
            }
        }

        static void CloseMenuWindowSafely(Window win)
        {
            if (win == null) return;
            try
            {
                var border = win.Content as Border;
                var scroll = border != null ? border.Child as ScrollViewer : null;
                if (scroll != null) scroll.Content = null;
                win.Content = null;
            }
            catch { }
            try { win.Close(); } catch { }
        }

        void ScheduleMenuFocusCheck()
        {
            if (menuDeactivateTimer == null) return;
            menuDeactivateTimer.Stop();
            menuDeactivateTimer.Start();
        }

        void CloseContextMenu()
        {
            if (menuDeactivateTimer != null) menuDeactivateTimer.Stop();
            isMenuOpen = false;
            activeSubmenuRow = null;
            CloseMenuWindowSafely(submenuWindow);
            submenuWindow = null;
            CloseMenuWindowSafely(menuWindow);
            menuWindow = null;
            Dispatcher.UIThread.Post(() =>
            {
                if (!IsVisible) return;
                Topmost = true;
                ConfigureNativeOverlayWindow(this, bringFront: true);
            });
        }

        static readonly Dictionary<string, WriteableBitmap> CachedSkinThumbs =
            new Dictionary<string, WriteableBitmap>(StringComparer.Ordinal);

        static WriteableBitmap GetCachedSkinThumb(string skin)
        {
            string norm = MascotCore.NormalizeSkin(skin);
            WriteableBitmap cached;
            if (CachedSkinThumbs.TryGetValue(norm, out cached)) return cached;

            int w, h;
            byte[] px = MascotCore.RenderSkinThumbnailBgra(norm, out w, out h);
            var wb = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
            using (var buf = wb.Lock())
            {
                Marshal.Copy(px, 0, buf.Address, px.Length);
            }
            CachedSkinThumbs[norm] = wb;
            return wb;
        }

        Control BuildQuickSkinHeader(string activeSkin)
        {
            var pal = PetTheme.ForSkin(activeSkin);
            bool isLightTheme = activeSkin == MascotCore.LightSkin;

            var cardPanel = new StackPanel();
            var hdrDock = new DockPanel { Margin = new Thickness(2, 0, 2, 8) };
            var moodPill = new Border
            {
                Background = pal.PillHover,
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(7, 2.5, 8, 2.5),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var pillRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            pillRow.Children.Add(new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 5.5,
                Height = 5.5,
                Fill = PetTheme.DotBrushForMood(lastAppliedMood, activeSkin),
                VerticalAlignment = VerticalAlignment.Center,
            });
            pillRow.Children.Add(new TextBlock
            {
                Text = L.MoodName(lastAppliedMood),
                Foreground = pal.InkSecondary,
                FontSize = 10,
                FontWeight = FontWeight.SemiBold,
                FontFamily = PetTheme.UiFont,
                VerticalAlignment = VerticalAlignment.Center,
            });
            moodPill.Child = pillRow;
            DockPanel.SetDock(moodPill, Dock.Right);
            hdrDock.Children.Add(moodPill);

            hdrDock.Children.Add(new TextBlock
            {
                Text = "AgyPet",
                Foreground = pal.InkPrimary,
                FontSize = 12.5,
                FontWeight = FontWeight.Bold,
                FontFamily = PetTheme.UiFont,
                VerticalAlignment = VerticalAlignment.Center,
            });
            cardPanel.Children.Add(hdrDock);

            var skinGrid = new Grid();
            for (int i = 0; i < 4; i++) skinGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            var skins = new[]
            {
                new { Id = MascotCore.ClassicSkin, Label = "Classic" },
                new { Id = MascotCore.DarkSkin, Label = "Dark" },
                new { Id = MascotCore.LightSkin, Label = "Light" },
                new { Id = MascotCore.GeminiSkin, Label = "Gemini" },
            };

            for (int i = 0; i < skins.Length; i++)
            {
                string skinId = skins[i].Id;
                string label = skins[i].Label;
                bool isSelected = activeSkin == skinId;
                IBrush normalBg = isLightTheme
                    ? PetTheme.FrozenArgb(0x10, 0x20, 0x21, 0x24)
                    : PetTheme.FrozenRgb(0x13, 0x16, 0x1F);
                IBrush hoverBg = isLightTheme
                    ? PetTheme.FrozenArgb(0x1C, 0x20, 0x21, 0x24)
                    : PetTheme.FrozenRgb(0x1D, 0x22, 0x30);
                IBrush selectedBg = isSelected
                    ? PetTheme.FrozenArgb(0x28, 0x31, 0x86, 0xFF)
                    : normalBg;
                IBrush idleBorder = isSelected
                    ? PetTheme.FrozenRgb(0x31, 0x86, 0xFF)
                    : pal.BorderSubtle;

                var previewImg = new Image
                {
                    Source = GetCachedSkinThumb(skinId),
                    Width = 24,
                    Height = 22,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                RenderOptions.SetBitmapInterpolationMode(previewImg, BitmapInterpolationMode.None);

                var previewWrap = new Border
                {
                    Width = 30,
                    Height = 26,
                    CornerRadius = new CornerRadius(7),
                    Background = skinId == MascotCore.LightSkin ? PetTheme.FrozenRgb(0x18, 0x1C, 0x26) : Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 1, 0, 3),
                    Child = previewImg,
                };

                var labelTb = new TextBlock
                {
                    Text = label,
                    Foreground = isSelected ? pal.InkPrimary : pal.InkSecondary,
                    FontSize = 9.8,
                    FontWeight = isSelected ? FontWeight.Bold : FontWeight.SemiBold,
                    FontFamily = PetTheme.UiFont,
                    HorizontalAlignment = HorizontalAlignment.Center,
                };

                var tileStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                tileStack.Children.Add(previewWrap);
                tileStack.Children.Add(labelTb);

                var tile = new Border
                {
                    Height = 52,
                    Margin = new Thickness(2.5, 0, 2.5, 0),
                    Padding = new Thickness(3, 5, 3, 4),
                    CornerRadius = new CornerRadius(10),
                    Background = selectedBg,
                    BorderBrush = idleBorder,
                    BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                    Cursor = new Cursor(StandardCursorType.Hand),
                    Child = tileStack,
                };
                tile.PointerEntered += (s, e) =>
                {
                    if (!isSelected)
                    {
                        tile.Background = hoverBg;
                        tile.BorderBrush = pal.BorderStrong;
                    }
                };
                tile.PointerExited += (s, e) =>
                {
                    if (!isSelected)
                    {
                        tile.Background = normalBg;
                        tile.BorderBrush = idleBorder;
                    }
                };
                tile.PointerPressed += (s, e) =>
                {
                    if (e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed)
                    {
                        e.Handled = true;
                        CloseContextMenu();
                        ApplySkin(skinId);
                    }
                };
                Grid.SetColumn(tile, i);
                skinGrid.Children.Add(tile);
            }
            cardPanel.Children.Add(skinGrid);

            return new Border
            {
                Width = 236,
                Background = isLightTheme ? PetTheme.FrozenArgb(0x0A, 0x20, 0x21, 0x24) : PetTheme.FrozenRgb(0x0D, 0x0F, 0x16),
                BorderBrush = pal.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(7, 8, 7, 8),
                Margin = new Thickness(2, 2, 2, 2),
                Child = cardPanel,
            };
        }

        void OpenContextMenu(PointerPressedEventArgs e)
        {
            CloseContextMenu();
            CloseProgressBubble();
            isMenuOpen = true;

            string activeSkin = ResolveEffectiveSkin();
            var rows = new StackPanel { Spacing = 1 };

            // Quick mini-website header card with live mood badge + 4 square skin buttons
            rows.Children.Add(BuildQuickSkinHeader(activeSkin));
            rows.Children.Add(MenuSeparator());

            // 1. Appearance (Menu/Popup Theme, Auto-Gemini, Size, Headphones)
            rows.Children.Add(SubmenuRow(L.T("menu.group.appearance"), () => new Control[]
            {
                SubmenuRow(L.T("menu.popup_theme"), () =>
                {
                    var themeRows = new List<Control>();
                    string curTheme = PetSettings.NormalizePopupTheme(settings.PopupTheme);
                    bool addedThemeSep = false;
                    foreach (var opt in PetSettings.PopupThemeOptions)
                    {
                        if (!addedThemeSep && opt.Id != "auto")
                        {
                            themeRows.Add(MenuSeparator());
                            addedThemeSep = true;
                        }
                        string id = opt.Id;
                        themeRows.Add(CheckRow(L.PopupThemeLabel(id), curTheme == id, () => SetPopupTheme(id)));
                    }
                    return themeRows;
                }),
                CheckRow(L.T("menu.auto_gemini"), settings.AutoGeminiSkin, () => SetAutoGeminiSkin(!settings.AutoGeminiSkin)),
                MenuSeparator(),
                BuildSizeSliderPanel(),
                ActionRow(L.T("menu.size.reset"), () => ApplyPixelSize(PetSettings.DefaultPixelSize, true)),
                MenuSeparator(),
                CheckRow(L.T("menu.headphones"), settings.Headphones, () => SetHeadphones(!settings.Headphones)),
                CheckRow(L.T("menu.new_years_cap"), settings.NewYearsCap, () => SetNewYearsCap(!settings.NewYearsCap)),
                CheckRow(L.T("menu.idle_snow"), settings.IdleSnow, () => SetIdleSnow(!settings.IdleSnow)),
                CheckRow(L.T("menu.dark_eyes"), settings.DarkEyes, () => SetDarkEyes(!settings.DarkEyes)),
            }));

            // 2. Placement & Motion
            rows.Children.Add(SubmenuRow(L.T("menu.group.placement"), () => new Control[]
            {
                SubmenuRow(L.T("menu.location"), () =>
                {
                    var awayRows = new List<Control>();
                    bool addedSep = false;
                    foreach (var opt in PetSettings.AwayLocations)
                    {
                        if (!addedSep && opt.Id.StartsWith("taskbar-", StringComparison.Ordinal))
                        {
                            awayRows.Add(MenuSeparator());
                            addedSep = true;
                        }
                        string id = opt.Id;
                        awayRows.Add(CheckRow(L.AwayLocationLabel(id, OperatingSystem.IsMacOS()), !settings.HasCustomFreePos && settings.MinimizedCorner == id, () => SetMinimizedCorner(id)));
                    }
                    return awayRows;
                }),
                SubmenuRow(L.T("menu.cli_location"), () =>
                {
                    var cliRows = new List<Control>();
                    foreach (var opt in PetSettings.CliLocations)
                    {
                        string id = opt.Id;
                        cliRows.Add(CheckRow(L.CliLocationLabel(id, OperatingSystem.IsMacOS()), settings.CliPlacement == id, () => SetCliPlacement(id)));
                    }
                    return cliRows;
                }),
                SubmenuRow(L.T("menu.transition"), () =>
                {
                    var trRows = new List<Control>();
                    foreach (var opt in PetSettings.TransitionOptions)
                    {
                        string id = opt.Id;
                        trRows.Add(CheckRow(L.TransitionLabel(id), settings.TransitionStyle == id, () => SetTransitionStyle(id)));
                    }
                    return trRows;
                }),
                MenuSeparator(),
                CheckRow(PlatformLabel(L.T("menu.pin_taskbar")), settings.PinAboveTaskbar, () => SetPinAboveTaskbar(!settings.PinAboveTaskbar)),
                CheckRow(L.T("menu.lock_pos"), settings.LockPosition, () => SetLockPosition(!settings.LockPosition)),
                ActionRow(settings.PinAboveTaskbar
                    ? L.T("menu.reset_pinned")
                    : L.T("menu.reset_pos.window"), ResetPosition),
            }));

            // 3. Behavior & Display
            rows.Children.Add(SubmenuRow(L.T("menu.group.behavior"), () => new Control[]
            {
                SubmenuRow(L.T("menu.autohide"), () => new Control[]
                {
                    CheckRow(L.T("menu.autohide.inactive"), settings.HideWhenInactive, () => SetHideWhenInactive(!settings.HideWhenInactive)),
                    CheckRow(L.T("menu.autohide.minimized"), settings.HideWhenMinimized, () => SetHideWhenMinimized(!settings.HideWhenMinimized)),
                    CheckRow(L.T("menu.autohide.fullscreen"), settings.HideInFullscreen, () => SetHideInFullscreen(!settings.HideInFullscreen)),
                }),
                MenuSeparator(),
                CheckRow(L.T("menu.hover_card"), settings.ShowHoverCard, () =>
                {
                    settings.ShowHoverCard = !settings.ShowHoverCard;
                    settings.Save();
                    if (!settings.ShowHoverCard) CloseHoverWindow();
                    NotifyStateChanged();
                }),
                CheckRow(L.T("menu.progress_bubble"), settings.ShowProgressBubble, () => SetShowProgressBubble(!settings.ShowProgressBubble)),
            }));

            // 4. Preview Mood
            rows.Children.Add(SubmenuRow(L.T("menu.preview"), () =>
            {
                var prevRows = new List<Control>();
                prevRows.Add(CheckRow(L.T("menu.preview.live"), !previewMode, () => SetPreviewMood(null)));
                prevRows.Add(MenuSeparator());
                foreach (MascotMood m in Enum.GetValues<MascotMood>())
                {
                    var captured = m;
                    prevRows.Add(CheckRow(L.MoodName(captured), previewMode && previewMood == captured, () => SetPreviewMood(captured)));
                }
                return prevRows;
            }));

            // 5. Preferences & Updates
            rows.Children.Add(SubmenuRow(L.T("menu.group.system"), () =>
            {
                var sysRows = new List<Control>
                {
                    SubmenuRow(L.T("menu.language"), () =>
                    {
                        var langRows = new List<Control>();
                        foreach (var opt in L.LanguageOptions)
                        {
                            string code = opt.Id;
                            langRows.Add(CheckRow(L.LanguageOptionLabel(code), settings.Language == code, () => SetLanguage(code)));
                        }
                        return langRows;
                    }),
                    MenuSeparator(),
                    CheckRow(L.T("menu.startup.login"), settings.StartWithWindows, () =>
                    {
                        settings.StartWithWindows = !settings.StartWithWindows;
                        settings.Save();
                        PetSettings.ApplyStartup(settings.StartWithWindows, Updater.ResolveExecutablePath());
                        NotifyStateChanged();
                    }),
                    CheckRow(L.T("menu.autoupdate"), settings.AutoUpdate, () => SetAutoUpdate(!settings.AutoUpdate)),
                };
                if (updater != null)
                {
                    string updLabel = updater.UpdateReady
                        ? L.F("menu.install_update", updater.ReadyTag)
                        : L.F("menu.check_updates.status", updater.Status);
                    sysRows.Add(ActionRow(updLabel, () => updater.CheckNow()));
                }
                return sysRows;
            }));

            rows.Children.Add(MenuSeparator());
            rows.Children.Add(ActionRow(L.T("menu.walkthrough"), OpenOnboardingWalkthrough));
            rows.Children.Add(ActionRow(L.T("menu.feedback"), () => FeedbackWindow.ShowDialogOnce(ResolveEffectivePopupTheme(), settings.Size)));
            rows.Children.Add(SubmenuRow(L.T("menu.credits"), () => new Control[]
            {
                ActionRow(L.T("menu.credits.author"), () => OpenUrl("https://yassinr.me")),
                ActionRow(L.T("menu.credits.github"), () => OpenUrl("https://github.com/yvs1n/agypet")),
                ActionRow(L.T("menu.credits.agy"), () => OpenUrl("https://antigravity.google")),
            }));
            rows.Children.Add(MenuSeparator());
            rows.Children.Add(ActionRow(L.T("menu.restart"), Program.RestartApplication));
            rows.Children.Add(ActionRow(L.T("menu.quit"), () => Program.ShutdownApplication()));

            menuWindow = CreateDarkMenuWindow(rows);
            ScreenRectDip work, screen;
            GetScreenRectsDip(out work, out screen);
            double scale = CurrentScaling;
            double ax = CurrentLeftDip + StagePadX + 5.5 * ActivePixelSize;
            double ay = CurrentTopDip + StagePadY;

            menuWindow.Deactivated += (s, ev) => ScheduleMenuFocusCheck();
            menuWindow.KeyDown += (s, ke) => { if (ke.Key == Key.Escape) CloseContextMenu(); };

            menuWindow.Show();
            double mw = Math.Max(220, menuWindow.Bounds.Width);
            double mh = Math.Max(200, menuWindow.Bounds.Height);
            double mx = Math.Max(work.Left + 6, Math.Min(work.Right - mw - 6, ax - mw * 0.5));
            double my = ay - mh - 6;
            if (my < work.Top + 6)
                my = Math.Min(work.Bottom - mh - 6, ay + 9.0 * ActivePixelSize + 6);
            menuWindow.Position = new PixelPoint((int)Math.Round(mx * scale), (int)Math.Round(my * scale));
            menuWindow.Activate();
        }

        Window CreateDarkMenuWindow(Control body)
        {
            var pal = PetTheme.ForSkin(ResolveEffectivePopupTheme());
            var scroll = new ScrollViewer
            {
                MaxHeight = 460,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = body,
            };
            var stripe = new Border
            {
                Height = 3,
                Background = pal.ProgressFill,
                CornerRadius = new CornerRadius(1.5),
                Margin = new Thickness(6, 8, 6, 6),
            };
            var stack = new StackPanel();
            stack.Children.Add(stripe);
            stack.Children.Add(scroll);
            var card = new Border
            {
                Background = pal.PopoverBg,
                BorderBrush = pal.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6, 0, 6, 6),
                Child = stack,
            };
            var win = new Window
            {
                SystemDecorations = SystemDecorations.None,
                TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                CanResize = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = card,
            };
            win.Opened += (s, e) => ConfigureNativeOverlayWindow(win);
            return win;
        }

        Control MenuSeparator()
        {
            var pal = PetTheme.ForSkin(ResolveEffectivePopupTheme());
            return new Border
            {
                Height = 1,
                Background = pal.BorderSubtle,
                Margin = new Thickness(8, 4, 8, 4),
            };
        }

        Control BuildSizeSliderPanel()
        {
            var pal = PetTheme.ForSkin(ResolveEffectivePopupTheme());
            var valueText = new TextBlock
            {
                Text = PetSettings.FormatSizeLabel(settings.PixelSize),
                Foreground = pal.Accent,
                FontSize = 11.5,
                FontWeight = FontWeight.SemiBold,
                FontFamily = PetTheme.UiFont,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            var labelText = new TextBlock
            {
                Text = "Size",
                Foreground = pal.InkSecondary,
                FontSize = 11.5,
                FontWeight = FontWeight.SemiBold,
                FontFamily = PetTheme.UiFont,
            };
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(valueText, Dock.Right);
            hdr.Children.Add(valueText);
            hdr.Children.Add(labelText);

            var slider = new Slider
            {
                Minimum = PetSettings.MinPixelSize,
                Maximum = PetSettings.MaxPixelSize,
                Value = settings.PixelSize,
                TickFrequency = 0.1,
                IsSnapToTickEnabled = true,
                Width = 186,
                Cursor = new Cursor(StandardCursorType.Hand),
            };
            slider.PropertyChanged += (s, e) =>
            {
                if (e.Property == RangeBase.ValueProperty)
                {
                    double next = PetSettings.ClampPixelSize(slider.Value);
                    valueText.Text = PetSettings.FormatSizeLabel(next);
                    ApplyPixelSize(next, save: false);
                }
            };
            slider.PointerReleased += (s, e) => settings.Save();

            var panel = new StackPanel
            {
                Width = 190,
                Margin = new Thickness(8, 6, 8, 6),
            };
            panel.Children.Add(hdr);
            panel.Children.Add(slider);
            return panel;
        }

        Control CheckRow(string label, bool isChecked, Action onClick)
        {
            bool state = isChecked;
            Border row = null;
            Border track = null;
            Border knob = null;
            var pal = PetTheme.ForSkin(ResolveEffectivePopupTheme());

            row = BuildMenuRow(label, state, true, false, out track, out knob, () =>
            {
                state = !state;
                if (track != null && knob != null)
                {
                    track.Background = state ? PetTheme.FrozenRgb(0x31, 0x86, 0xFF) : pal.PillHover;
                    track.BorderBrush = state ? PetTheme.FrozenRgb(0x31, 0x86, 0xFF) : pal.BorderStrong;
                    knob.Background = state ? PetTheme.FrozenRgb(0xFF, 0xFF, 0xFF) : pal.InkMuted;
                    knob.HorizontalAlignment = state ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                }
                onClick();
            });
            return row;
        }

        Control ActionRow(string label, Action onClick)
        {
            Border unusedTrack, unusedKnob;
            return BuildMenuRow(label, false, false, false, out unusedTrack, out unusedKnob, () =>
            {
                CloseContextMenu();
                onClick();
            });
        }

        internal static Control BuildFreshMenuBody(Func<IEnumerable<Control>> buildItems)
        {
            var stack = new StackPanel { Spacing = 1 };
            if (buildItems != null)
            {
                foreach (var it in buildItems())
                    if (it != null) stack.Children.Add(it);
            }
            return stack;
        }

        Control SubmenuRow(string label, Func<IEnumerable<Control>> buildItems)
        {
            Border row = null;
            Border unusedTrack, unusedKnob;
            row = BuildMenuRow(label, false, false, true, out unusedTrack, out unusedKnob, () => OpenSubmenu(row, buildItems));
            row.PointerEntered += (s, e) => OpenSubmenu(row, buildItems);
            return row;
        }

        void OpenSubmenu(Control anchorRow, Func<IEnumerable<Control>> buildItems)
        {
            if (menuWindow == null || anchorRow == null) return;
            if (activeSubmenuRow == anchorRow && submenuWindow != null) return;
            CloseMenuWindowSafely(submenuWindow);
            submenuWindow = null;
            activeSubmenuRow = anchorRow;

            submenuWindow = CreateDarkMenuWindow(BuildFreshMenuBody(buildItems));
            submenuWindow.Deactivated += (s, ev) => ScheduleMenuFocusCheck();
            submenuWindow.KeyDown += (s, ke) => { if (ke.Key == Key.Escape) CloseContextMenu(); };
            submenuWindow.Show();

            ScreenRectDip work, screen;
            GetScreenRectsDip(out work, out screen);
            double scale = CurrentScaling;
            var pt = anchorRow.PointToScreen(new Point(anchorRow.Bounds.Width, 0));
            var leftPt = anchorRow.PointToScreen(new Point(0, 0));
            double sw = Math.Max(180, submenuWindow.Bounds.Width);
            double sh = Math.Max(80, submenuWindow.Bounds.Height);
            double sx = (pt.X / scale) + 4;
            if (sx + sw > work.Right - 6) sx = (leftPt.X / scale) - sw - 4;
            double sy = Math.Max(work.Top + 6, Math.Min(work.Bottom - sh - 6, (pt.Y / scale) - 5));
            submenuWindow.Position = new PixelPoint((int)Math.Round(sx * scale), (int)Math.Round(sy * scale));
        }

        Border BuildMenuRow(string label, bool isChecked, bool isCheckable, bool hasSubmenu, out Border toggleTrack, out Border toggleKnob, Action onClick)
        {
            var pal = PetTheme.ForSkin(ResolveEffectivePopupTheme());
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

            var txt = new TextBlock
            {
                Text = label,
                Foreground = pal.InkPrimary,
                FontSize = 12.5,
                FontWeight = FontWeight.Medium,
                FontFamily = PetTheme.UiFont,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(txt, 0);
            grid.Children.Add(txt);

            toggleTrack = null;
            toggleKnob = null;
            if (isCheckable)
            {
                toggleKnob = new Border
                {
                    Width = 10,
                    Height = 10,
                    CornerRadius = new CornerRadius(5),
                    Background = isChecked ? PetTheme.FrozenRgb(0xFF, 0xFF, 0xFF) : pal.InkMuted,
                    HorizontalAlignment = isChecked ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 2, 0),
                };
                toggleTrack = new Border
                {
                    Width = 28,
                    Height = 16,
                    CornerRadius = new CornerRadius(8),
                    Background = isChecked ? PetTheme.FrozenRgb(0x31, 0x86, 0xFF) : pal.PillHover,
                    BorderBrush = isChecked ? PetTheme.FrozenRgb(0x31, 0x86, 0xFF) : pal.BorderStrong,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(14, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = toggleKnob,
                };
                Grid.SetColumn(toggleTrack, 1);
                grid.Children.Add(toggleTrack);
            }
            else if (hasSubmenu)
            {
                var arrow = new TextBlock
                {
                    Text = "›",
                    FontSize = 14,
                    Foreground = pal.InkMuted,
                    Margin = new Thickness(12, -1, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(arrow, 1);
                grid.Children.Add(arrow);
            }

            var row = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 6, 10, 6),
                Margin = new Thickness(0, 1, 0, 1),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = grid,
            };
            row.PointerEntered += (s, e) =>
            {
                row.Background = pal.PillHover;
                row.BorderBrush = pal.BorderSubtle;
                if (!hasSubmenu && submenuWindow != null)
                {
                    CloseMenuWindowSafely(submenuWindow);
                    submenuWindow = null;
                    activeSubmenuRow = null;
                }
            };
            row.PointerExited += (s, e) =>
            {
                row.Background = Brushes.Transparent;
                row.BorderBrush = Brushes.Transparent;
            };
            row.PointerPressed += (s, e) =>
            {
                if (e.GetCurrentPoint(row).Properties.IsLeftButtonPressed)
                {
                    onClick();
                    e.Handled = true;
                }
            };
            return row;
        }

        public static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        // macOS Objective-C NSWindow helper so overlay stays visible across Spaces without hiding when menus deactivate
        static class MacOverlay
        {
            const string ObjC = "/usr/lib/libobjc.A.dylib";
            [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
            [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendVoid(IntPtr receiver, IntPtr selector);
            [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendULong(IntPtr receiver, IntPtr selector, ulong arg);
            [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendBool(IntPtr receiver, IntPtr selector, bool arg);

            public static void ConfigureWindow(IntPtr nsWindow, bool bringFront = false)
            {
                if (nsWindow == IntPtr.Zero) return;
                // NSWindowCollectionBehaviorCanJoinAllSpaces (1) | NSWindowCollectionBehaviorFullScreenAuxiliary (256)
                SendULong(nsWindow, sel_registerName("setCollectionBehavior:"), 1UL | 256UL);
                SendBool(nsWindow, sel_registerName("setHidesOnDeactivate:"), false);
                if (bringFront)
                    SendVoid(nsWindow, sel_registerName("orderFrontRegardless"));
            }
        }
    }
}
