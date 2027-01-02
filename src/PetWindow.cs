using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AgyPet
{
    // Floating, always-on-top transparent companion overlay:
    //  - Perches cleanly on top-right of Antigravity's chatbox (adapts to attachments, growth & all 3 sizes)
    //  - Click/poke him in the app for a "hurt/ouch" fidget reaction that preserves his current status!
    //  - Leaves the chatbox on Alt+Tab / minimize; hover outside app shows accurate multi-session progress
    //    (scrollable automatically when > 2 sessions are running!)
    class PetWindow : Window
    {
        readonly PetSettings settings;
        readonly ActivityMonitor monitor;
        readonly Updater updater;
        readonly WindowTracker tracker = new WindowTracker();

        readonly Canvas stage = new Canvas { ClipToBounds = false };
        readonly Border petHitArea;

        // Independent non-activating transparent Window for the hover status card (immune to WPF Popup MenuDropAlignment)
        readonly Window hoverWindow;
        readonly Border hoverCard;
        readonly Border hoverAccentBar = new Border { Height = 3 };
        readonly StackPanel hoverTail = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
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

        readonly LyricsService lyricsService = new LyricsService();
        readonly Window lyricWindow;
        readonly Grid lyricShell = new Grid { IsHitTestVisible = false };
        readonly Border lyricCard;
        readonly Border lyricTailHost = new Border { IsHitTestVisible = false };
        readonly Path lyricTailFill = new Path { IsHitTestVisible = false };
        readonly Path lyricTailStroke = new Path { IsHitTestVisible = false };
        readonly Path lyricDropBurstBg = new Path { IsHitTestVisible = false };
        readonly Path lyricDropBurst = new Path { IsHitTestVisible = false };
        readonly TextBlock lyricText = new TextBlock();
        readonly ScaleTransform lyricScale = new ScaleTransform(1.0, 1.0);
        readonly RotateTransform lyricTilt = new RotateTransform(0.0);
        readonly TranslateTransform lyricSlide = new TranslateTransform(0.0, 0.0);
        static readonly FontFamily DevanagariFont = new FontFamily("Nirmala UI");
        static readonly Brush MangaWhite = FrozenRgb(0xFF, 0xFF, 0xFF);
        static readonly Brush MangaInk = FrozenRgb(0x0D, 0x0F, 0x14);
        static readonly System.Windows.Media.Effects.DropShadowEffect NormalLyricShadow = CreateFrozenShadow(3.0, 0.95);
        static readonly System.Windows.Media.Effects.DropShadowEffect DropLyricShadow = CreateFrozenShadow(4.2, 1.0);
        static readonly Geometry TailFillLeftGeo = FrozenGeometry("M 2,-4 L 16,-4 L 13,0 L 0,10 L 4,0 Z");
        static readonly Geometry TailStrokeLeftGeo = FrozenGeometry("M 4,0 L 0,10 L 13,0");
        static readonly Geometry TailFillRightGeo = FrozenGeometry("M 0,-4 L 14,-4 L 12,0 L 16,10 L 3,0 Z");
        static readonly Geometry TailStrokeRightGeo = FrozenGeometry("M 3,0 L 16,10 L 12,0");
        static readonly Geometry DropBurstGeo = FrozenGeometry("M 0,10 L 3,0 M 9,11 L 15,2 M 14,16 L 23,12");
        bool isLyricOpen;
        bool lyricPlacedRight = true;
        bool lastLyricTailRight = true;
        double lastLyricTailStroke = -1.0;
        bool lastLyricWasDrop;
        bool lyricNeedsMeasure = true;
        double lastLyricMeasuredW = 90.0;
        double lastLyricMeasuredH = 52.0;
        double lastLyricAnchorLeft = double.NaN;
        double lastLyricAnchorTop = double.NaN;
        double lastLyricAnchorPx = double.NaN;
        bool lastLyricAnchorCap;
        double lastLyricActualW = double.NaN;
        double lastLyricActualH = double.NaN;
        Rect lastLyricWorkArea = Rect.Empty;
        DateTime liveDropAnimStartUtc = DateTime.MinValue;
        int lastLyricCueIndex = -1;
        int lastLyricFreshCueIndex = -1;
        string lastLyricTrackKey = "";
        string lastLyricDisplayText = "";
        string lastLyricStyleKey = "";

        public event Action LanguageChanged;

        // Skin-aware mini-website UI theme tokens using bundled Plus Jakarta Sans typography
        static FontFamily UiFont { get { return ThemeFonts.WpfFont; } }
        sealed class UiTheme
        {
            public Brush PopoverBg, CardBg, PillHover, BorderSubtle, BorderStrong, InkPrimary, InkSecondary, InkMuted, Accent, ProgressFill, ActiveSlice;
            public Color SliderTrackColor, SliderFillColor, SliderThumbFill, SliderThumbStroke;
        }

        static UiTheme GetTheme(string skin)
        {
            string norm = Mascot.NormalizeSkin(skin);
            if (norm == Mascot.DarkSkin)
            {
                return new UiTheme
                {
                    PopoverBg = FrozenArgb(0xF6, 0x14, 0x16, 0x1D),
                    CardBg = FrozenArgb(0xF6, 0x14, 0x16, 0x1D),
                    PillHover = FrozenArgb(0x18, 0xF4, 0xF6, 0xFA),
                    BorderSubtle = FrozenArgb(0x1E, 0xF5, 0xF7, 0xFC),
                    BorderStrong = FrozenArgb(0x30, 0xF5, 0xF7, 0xFC),
                    InkPrimary = FrozenRgb(0xF1, 0xF3, 0xF7),
                    InkSecondary = FrozenRgb(0xAD, 0xB4, 0xC2),
                    InkMuted = FrozenRgb(0x8C, 0x94, 0xA4),
                    Accent = FrozenRgb(0xE4, 0xE4, 0xE7),
                    ProgressFill = FrozenRgb(0xF1, 0xF3, 0xF7),
                    ActiveSlice = FrozenArgb(0x66, 0xE4, 0xE4, 0xE7),
                    SliderTrackColor = Color.FromArgb(0x28, 0xF4, 0xF6, 0xFA),
                    SliderFillColor = Color.FromRgb(0xE4, 0xE4, 0xE7),
                    SliderThumbFill = Color.FromRgb(0xF1, 0xF3, 0xF7),
                    SliderThumbStroke = Color.FromRgb(0xA1, 0xA1, 0xAA),
                };
            }
            if (norm == Mascot.LightSkin)
            {
                return new UiTheme
                {
                    PopoverBg = FrozenArgb(0xF4, 0xF8, 0xFA, 0xFC),
                    CardBg = FrozenArgb(0xF4, 0xF8, 0xFA, 0xFC),
                    PillHover = FrozenArgb(0x12, 0x20, 0x21, 0x24),
                    BorderSubtle = FrozenArgb(0x18, 0x20, 0x21, 0x24),
                    BorderStrong = FrozenArgb(0x2C, 0x20, 0x21, 0x24),
                    InkPrimary = FrozenRgb(0x20, 0x21, 0x24),
                    InkSecondary = FrozenRgb(0x4B, 0x55, 0x63),
                    InkMuted = FrozenRgb(0x64, 0x74, 0x8B),
                    Accent = FrozenRgb(0x31, 0x86, 0xFF),
                    ProgressFill = FrozenRgb(0x31, 0x86, 0xFF),
                    ActiveSlice = FrozenArgb(0x55, 0x31, 0x86, 0xFF),
                    SliderTrackColor = Color.FromArgb(0x22, 0x20, 0x21, 0x24),
                    SliderFillColor = Color.FromRgb(0x31, 0x86, 0xFF),
                    SliderThumbFill = Color.FromRgb(0xFF, 0xFF, 0xFF),
                    SliderThumbStroke = Color.FromRgb(0x31, 0x86, 0xFF),
                };
            }
            if (norm == Mascot.GeminiSkin || norm == Mascot.ClassicSkin)
            {
                return new UiTheme
                {
                    PopoverBg = FrozenArgb(0xF6, 0x07, 0x07, 0x08),
                    CardBg = FrozenArgb(0xF6, 0x07, 0x07, 0x08),
                    PillHover = FrozenArgb(0x1E, 0xF8, 0xFA, 0xFC),
                    BorderSubtle = FrozenArgb(0x22, 0xF5, 0xF7, 0xFC),
                    BorderStrong = FrozenArgb(0x3E, 0xF5, 0xF7, 0xFC),
                    InkPrimary = FrozenRgb(0xF8, 0xFA, 0xFC),
                    InkSecondary = FrozenRgb(0xCB, 0xD5, 0xE1),
                    InkMuted = FrozenRgb(0x94, 0xA3, 0xB8),
                    Accent = FrozenRgb(0x60, 0xA5, 0xFA),
                    ProgressFill = CreateLogoRainbowBrush(),
                    ActiveSlice = FrozenArgb(0x77, 0x31, 0x86, 0xFF),
                    SliderTrackColor = Color.FromArgb(0x28, 0xF4, 0xF6, 0xFA),
                    SliderFillColor = Color.FromRgb(0x31, 0x86, 0xFF),
                    SliderThumbFill = Color.FromRgb(0xF8, 0xFA, 0xFC),
                    SliderThumbStroke = Color.FromRgb(0x60, 0xA5, 0xFA),
                };
            }
            return new UiTheme
            {
                PopoverBg = FrozenArgb(0xF6, 0x07, 0x07, 0x08),
                CardBg = FrozenArgb(0xF6, 0x07, 0x07, 0x08),
                PillHover = FrozenArgb(0x1E, 0xF8, 0xFA, 0xFC),
                BorderSubtle = FrozenArgb(0x22, 0xF5, 0xF7, 0xFC),
                BorderStrong = FrozenArgb(0x3E, 0xF5, 0xF7, 0xFC),
                InkPrimary = FrozenRgb(0xF8, 0xFA, 0xFC),
                InkSecondary = FrozenRgb(0xCB, 0xD5, 0xE1),
                InkMuted = FrozenRgb(0x94, 0xA3, 0xB8),
                Accent = FrozenRgb(0x60, 0xA5, 0xFA),
                ProgressFill = CreateLogoRainbowBrush(),
                ActiveSlice = FrozenArgb(0x77, 0x31, 0x86, 0xFF),
                SliderTrackColor = Color.FromArgb(0x28, 0xF4, 0xF6, 0xFA),
                SliderFillColor = Color.FromRgb(0x31, 0x86, 0xFF),
                SliderThumbFill = Color.FromRgb(0xF8, 0xFA, 0xFC),
                SliderThumbStroke = Color.FromRgb(0x60, 0xA5, 0xFA),
            };
        }

        static Brush CreateLogoRainbowBrush()
        {
            var br = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0),
            };
            br.GradientStops.Add(new GradientStop(Color.FromRgb(0xFA, 0x44, 0x41), 0.0));
            br.GradientStops.Add(new GradientStop(Color.FromRgb(0xF8, 0xBF, 0x12), 0.34));
            br.GradientStops.Add(new GradientStop(Color.FromRgb(0x12, 0xBA, 0x62), 0.67));
            br.GradientStops.Add(new GradientStop(Color.FromRgb(0x32, 0x87, 0xFE), 1.0));
            br.Freeze();
            return br;
        }

        static Brush CreateClassicProgressBrush()
        {
            return CreateLogoRainbowBrush();
        }
        readonly StackPanel cardHeaderWrap = new StackPanel();
        readonly ScrollViewer sessionScroll;
        readonly StackPanel sessionList = new StackPanel();

        Mascot mascot;
        readonly DispatcherTimer pollTimer;
        readonly DispatcherTimer animTimer;
        readonly DispatcherTimer hoverLeaveTimer;
        readonly DispatcherTimer menuDismissTimer;

        bool mouseDown;
        bool dragging;
        bool wokeFromSleepOnPress;
        POINT dragStartCursor;
        double dragStartLeft, dragStartTop;
        bool wasOnChatScreen;
        bool wasUsingTaskbar;
        bool userMovedWhileInFront;
        bool contextMenuOpen;
        bool externalMenuOpen;
        DateTime menuCooldownUntil = DateTime.MinValue;
        DateTime menuOpenedAtUtc = DateTime.MinValue;
        DateTime lastTypingWakeUtc = DateTime.MinValue;
        int prevMenuMouseMask;
        HwndSource selfHwndSource;
        readonly ContextMenu contextMenu = new ContextMenu();

        bool previewMode;
        double activeRenderPixelSize = PetSettings.DefaultPixelSize;
        double targetEffectivePixelSize = PetSettings.DefaultPixelSize;
        MascotMood previewMood = MascotMood.Idle;
        MascotMood lastAppliedMood = MascotMood.Idle;
        string lastFocusedSessionId = "";
        string lastHoverSignature = "";
        DateTime lastBusySwitchAt = DateTime.MinValue;
        double targetLeft = double.NaN, targetTop = double.NaN;
        MascotCore.TransitionState moveState = new MascotCore.TransitionState { BaseX = double.NaN, BaseY = double.NaN, ScaleX = 1.0, ScaleY = 1.0, DisplayPx = PetSettings.DefaultPixelSize };
        DateTime lastAnimTime = DateTime.UtcNow;

        const int MinBusyDwellMs = 280;

        const double StagePadX = 56; // keeps total width above Win32 SM_CXMINTRACK (~136 DIP) down to MinPixelSize 2.4; click-through outside stage
        const double StagePadY = 24;
        const double StagePadBottom = 4;
        const double CardWidth = 288;
        const double DragThresholdPx = 5.0;

        public PetWindow(PetSettings settings, ActivityMonitor monitor, Updater updater)
        {
            this.settings = settings;
            this.monitor = monitor;
            this.updater = updater;

            Title = "AgyPet";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;

            stage.Background = new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0));
            stage.Cursor = Cursors.Hand;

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
                PanningMode = PanningMode.VerticalOnly,
                Content = sessionList,
            };

            var cardRoot = new StackPanel();
            hoverAccentBar.Margin = new Thickness(0, 0, 0, 10);
            hoverAccentBar.CornerRadius = new CornerRadius(1.5);
            cardRoot.Children.Add(hoverAccentBar);
            cardRoot.Children.Add(cardHeaderWrap);
            cardRoot.Children.Add(sessionScroll);

            var cardTransform = new TransformGroup();
            cardTransform.Children.Add(cardScale);
            cardTransform.Children.Add(cardSlide);

            var initTheme = GetTheme(settings.Skin);
            hoverAccentBar.Background = initTheme.ProgressFill;
            hoverCard = new Border
            {
                Width = CardWidth,
                Background = initTheme.CardBg,
                BorderBrush = initTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 12, 14, 14),
                SnapsToDevicePixels = true,
                Child = cardRoot,
                Opacity = 0,
                Margin = new Thickness(4, 4, 4, 6),
                RenderTransformOrigin = new Point(0.5, 0.9),
                RenderTransform = cardTransform,
            };
            RebuildPixelTail(hoverTail, initTheme.BorderStrong);
            var hoverShell = new StackPanel();
            hoverShell.Children.Add(hoverCard);
            hoverShell.Children.Add(hoverTail);

            hoverWindow = new Window
            {
                Title = "AgyPet Card",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = hoverShell,
            };
            hoverWindow.SourceInitialized += (s, e) =>
            {
                IntPtr hh = new WindowInteropHelper(hoverWindow).Handle;
                int ex = GetWindowLong(hh, GWL_EXSTYLE);
                SetWindowLong(hh, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                var src = HwndSource.FromHwnd(hh);
                if (src != null) src.AddHook(OnWndProc);
            };
            hoverWindow.SizeChanged += (s, e) => { if (isHoverOpen) UpdateHoverPopupPosition(); };

            bubbleTitleText.FontSize = 11.2;
            bubbleTitleText.FontWeight = FontWeights.Bold;
            bubbleTitleText.FontFamily = UiFont;
            bubbleTitleText.TextWrapping = TextWrapping.Wrap;
            bubbleTitleText.Margin = new Thickness(0, 0, 0, 3);

            bubbleHeaderText.FontSize = 11.0;
            bubbleHeaderText.FontWeight = FontWeights.SemiBold;
            bubbleHeaderText.FontFamily = UiFont;
            bubbleHeaderText.TextWrapping = TextWrapping.Wrap;

            bubbleBodyText.FontSize = 11.5;
            bubbleBodyText.FontFamily = UiFont;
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
            bubbleAccentBar.Background = initTheme.ProgressFill;

            var bubbleStack = new StackPanel();
            bubbleStack.Children.Add(bubbleAccentBar);
            bubbleStack.Children.Add(bubbleTitleText);
            bubbleStack.Children.Add(bubbleHeaderText);
            bubbleStack.Children.Add(bubbleProgressTrack);
            bubbleStack.Children.Add(bubbleBodyText);

            bubbleCard = new Border
            {
                MaxWidth = 264,
                Background = initTheme.CardBg,
                BorderBrush = initTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 10, 12, 12),
                SnapsToDevicePixels = true,
                Margin = new Thickness(4, 4, 4, 6),
                Child = bubbleStack,
                Opacity = 0,
                IsHitTestVisible = false,
            };
            RebuildPixelTail(bubbleTail, initTheme.BorderStrong);
            var bubbleShell = new StackPanel { IsHitTestVisible = false };
            bubbleShell.Children.Add(bubbleCard);
            bubbleShell.Children.Add(bubbleTail);

            bubbleWindow = new Window
            {
                Title = "AgyPet Progress Bubble",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                IsHitTestVisible = false,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = bubbleShell,
            };
            bubbleWindow.SourceInitialized += (s, e) =>
            {
                IntPtr bh = new WindowInteropHelper(bubbleWindow).Handle;
                int ex = GetWindowLong(bh, GWL_EXSTYLE);
                SetWindowLong(bh, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT);
            };
            bubbleWindow.SizeChanged += (s, e) => { if (isBubbleOpen) UpdateBubblePopupPosition(); };
            bubbleHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5.5) };
            bubbleHideTimer.Tick += (s, e) => { bubbleHideTimer.Stop(); CloseProgressBubble(); };

            lyricText.FontSize = 12.6;
            lyricText.FontWeight = FontWeights.Bold;
            lyricText.FontFamily = UiFont;
            lyricText.Foreground = MangaInk;
            lyricText.TextAlignment = TextAlignment.Center;
            lyricText.TextWrapping = TextWrapping.NoWrap;
            lyricText.MaxWidth = 280;
            lyricText.TextTrimming = TextTrimming.CharacterEllipsis;
            lyricText.IsHitTestVisible = false;

            var lyricTransforms = new TransformGroup();
            lyricTransforms.Children.Add(lyricScale);
            lyricTransforms.Children.Add(lyricTilt);
            lyricTransforms.Children.Add(lyricSlide);

            lyricCard = new Border
            {
                Background = MangaWhite,
                BorderBrush = MangaInk,
                BorderThickness = new Thickness(2.0),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(12, 6, 12, 7),
                SnapsToDevicePixels = true,
                Child = lyricText,
                Effect = NormalLyricShadow,
                IsHitTestVisible = false,
            };
            Panel.SetZIndex(lyricCard, 1);

            lyricTailFill.Fill = MangaWhite;
            lyricTailStroke.Stroke = MangaInk;
            lyricTailStroke.StrokeThickness = 2.0;
            lyricTailStroke.StrokeStartLineCap = PenLineCap.Round;
            lyricTailStroke.StrokeEndLineCap = PenLineCap.Round;
            lyricTailStroke.StrokeLineJoin = PenLineJoin.Round;

            var tailGrid = new Grid { IsHitTestVisible = false };
            tailGrid.Children.Add(lyricTailFill);
            tailGrid.Children.Add(lyricTailStroke);
            lyricTailHost.Child = tailGrid;
            lyricTailHost.VerticalAlignment = VerticalAlignment.Bottom;
            Panel.SetZIndex(lyricTailHost, 3);

            // Classic manga shout speed ticks with crisp white sticker halo so they pop on dark & light apps
            lyricDropBurstBg.Stroke = MangaWhite;
            lyricDropBurstBg.StrokeThickness = 4.8;
            lyricDropBurstBg.StrokeStartLineCap = PenLineCap.Round;
            lyricDropBurstBg.StrokeEndLineCap = PenLineCap.Round;
            lyricDropBurstBg.Data = DropBurstGeo;
            lyricDropBurstBg.HorizontalAlignment = HorizontalAlignment.Right;
            lyricDropBurstBg.VerticalAlignment = VerticalAlignment.Top;
            lyricDropBurstBg.Margin = new Thickness(0, -14, -14, 0);
            lyricDropBurstBg.Visibility = Visibility.Collapsed;
            Panel.SetZIndex(lyricDropBurstBg, 4);

            lyricDropBurst.Stroke = MangaInk;
            lyricDropBurst.StrokeThickness = 2.2;
            lyricDropBurst.StrokeStartLineCap = PenLineCap.Round;
            lyricDropBurst.StrokeEndLineCap = PenLineCap.Round;
            lyricDropBurst.Data = DropBurstGeo;
            lyricDropBurst.HorizontalAlignment = HorizontalAlignment.Right;
            lyricDropBurst.VerticalAlignment = VerticalAlignment.Top;
            lyricDropBurst.Margin = new Thickness(0, -14, -14, 0);
            lyricDropBurst.Visibility = Visibility.Collapsed;
            Panel.SetZIndex(lyricDropBurst, 5);

            lyricShell.Margin = new Thickness(16, 18, 18, 18);
            lyricShell.Opacity = 0;
            lyricShell.RenderTransformOrigin = new Point(0.15, 0.85);
            lyricShell.RenderTransform = lyricTransforms;
            lyricShell.Children.Add(lyricCard);
            lyricShell.Children.Add(lyricTailHost);
            lyricShell.Children.Add(lyricDropBurstBg);
            lyricShell.Children.Add(lyricDropBurst);
            UpdateMangaTailGeometry(true, 2.0);

            lyricWindow = new Window
            {
                Title = "AgyPet Live Lyrics",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                IsHitTestVisible = false,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = lyricShell,
            };
            lyricWindow.SourceInitialized += (s, e) =>
            {
                IntPtr lh = new WindowInteropHelper(lyricWindow).Handle;
                int ex = GetWindowLong(lh, GWL_EXSTYLE);
                SetWindowLong(lh, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT);
            };
            lyricWindow.SizeChanged += (s, e) => { if (isLyricOpen) UpdateLyricWindowPosition(true); };

            lyricsService.Enabled = settings.LiveLyrics;
            lyricsService.Start();

            RebuildMascot();
            AutomationProperties.SetName(stage, "AgyPet companion");
            AutomationProperties.SetName(hoverCard, "Active Antigravity sessions");
            AutomationProperties.SetName(contextMenu, "AgyPet options menu");

            menuDismissTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            menuDismissTimer.Tick += CheckMenuOutsideClick;

            // Pre-warm bundled fonts and tiny cached skin thumbnails so right-clicking opens instantaneously
            var _ = ThemeFonts.WpfFont;
            GetCachedSkinThumb(Mascot.ClassicSkin);
            GetCachedSkinThumb(Mascot.DarkSkin);
            GetCachedSkinThumb(Mascot.LightSkin);
            GetCachedSkinThumb(Mascot.GeminiSkin);

            contextMenu.PlacementTarget = stage;
            contextMenu.Placement = PlacementMode.Custom;
            contextMenu.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
            {
                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);
                Point stageScreen = stage.PointToScreen(new Point(0, 0));
                double stageLeftDip = stageScreen.X / dpiX;
                double stageTopDip = stageScreen.Y / dpiY;
                double mascotCenterDip = 5.5 * ActivePixelSize;
                double desiredX = stageLeftDip + mascotCenterDip - popupSize.Width * 0.5;
                double desiredY = stageTopDip - popupSize.Height - 6;

                Rect work = SystemParameters.WorkArea;
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(this).Handle;
                    var scr = System.Windows.Forms.Screen.FromHandle(hwnd);
                    if (scr != null)
                        work = new Rect(scr.WorkingArea.Left / dpiX, scr.WorkingArea.Top / dpiY, scr.WorkingArea.Width / dpiX, scr.WorkingArea.Height / dpiY);
                }
                catch { }

                double clampedX = Math.Max(work.Left + 6, Math.Min(work.Right - popupSize.Width - 6, desiredX));
                double clampedY = desiredY;
                if (clampedY < work.Top + 6)
                    clampedY = Math.Min(work.Bottom - popupSize.Height - 6, stageTopDip + targetSize.Height + 6);

                return new[]
                {
                    new CustomPopupPlacement(new Point(clampedX - stageLeftDip, clampedY - stageTopDip), PopupPrimaryAxis.Horizontal)
                };
            };

            contextMenu.Opened += (s, e) =>
            {
                contextMenuOpen = true;
                CloseHoverWindow();
                ApplyWebsiteMenuTheme(contextMenu, ResolveEffectivePopupTheme());
                PopulateContextMenu();
                menuOpenedAtUtc = DateTime.UtcNow;
                prevMenuMouseMask = CurrentMouseMask();
                menuDismissTimer.Start();
            };
            contextMenu.Closed += (s, e) =>
            {
                contextMenuOpen = false;
                menuDismissTimer.Stop();
                menuCooldownUntil = DateTime.UtcNow.AddMilliseconds(220);
            };
            ApplyWebsiteMenuTheme(contextMenu, settings.ResolveEffectivePopupTheme(settings.Skin));
            PopulateContextMenu();

            stage.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                contextMenu.PlacementTarget = stage;
                contextMenu.Placement = PlacementMode.Custom;
                contextMenu.IsOpen = true;
            };

            stage.MouseLeftButtonDown += OnPetMouseDown;
            stage.MouseMove += OnPetMouseMove;
            stage.MouseLeftButtonUp += OnPetMouseUp;
            stage.MouseEnter += (s, e) => ShowCard();
            stage.MouseLeave += (s, e) => ScheduleHideCard();
            hoverCard.MouseEnter += (s, e) => ShowCard();
            hoverCard.MouseLeave += (s, e) => ScheduleHideCard();
            hoverCard.PreviewMouseWheel += OnCardMouseWheel;

            hoverLeaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(240) };
            hoverLeaveTimer.Tick += (s, e) => { hoverLeaveTimer.Stop(); HideCard(); };

            tracker.Start();

            pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
            pollTimer.Tick += (s, e) => PollTarget();
            pollTimer.Start();

            animTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            animTimer.Tick += (s, e) => TickSmoothGlide();
            animTimer.Start();

            monitor.Updated += () => Dispatcher.BeginInvoke(new Action(SyncActivity));
            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) =>
            {
                SyncActivity();
                SnapToTarget();
                if (!settings.HasCompletedOnboarding)
                    Dispatcher.BeginInvoke(new Action(OpenOnboardingWalkthrough));
            };
            Closed += (s, e) =>
            {
                menuDismissTimer.Stop();
                CloseHoverWindow();
                CloseProgressBubble();
                HideLyricsOverlay();
                lyricsService.Dispose();
                try { hoverWindow.Close(); } catch { }
                try { bubbleWindow.Close(); } catch { }
                try { lyricWindow.Close(); } catch { }
                if (selfHwndSource != null)
                {
                    selfHwndSource.RemoveHook(OnWndProc);
                    selfHwndSource = null;
                }
            };
        }

        void OnCardMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sessionScroll.ComputedVerticalScrollBarVisibility == Visibility.Visible)
            {
                sessionScroll.ScrollToVerticalOffset(sessionScroll.VerticalOffset - e.Delta * 0.45);
                e.Handled = true;
            }
        }

        void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            selfHwndSource = HwndSource.FromHwnd(hwnd);
            if (selfHwndSource != null)
                selfHwndSource.AddHook(OnWndProc);
        }

        IntPtr OnWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Never activate PetWindow on click so keyboard focus & key-up events stay intact in the active app.
            if (msg == 0x0021) // WM_MOUSEACTIVATE
            {
                handled = true;
                return new IntPtr(3); // MA_NOACTIVATE
            }
            return IntPtr.Zero;
        }

        double ActivePixelSize
        {
            get
            {
                double p = moveState.DisplayPx > 0 ? moveState.DisplayPx : activeRenderPixelSize;
                return PetSettings.ClampPixelSize(p > 0 ? p : settings.PixelSize);
            }
        }

        public static double ResolveEffectivePixelSize(
            double userPx,
            string corner,
            bool pinAboveTaskbar,
            bool hasCustomFreePos,
            bool outsideApp,
            bool previewMode,
            Rect workArea,
            Rect screenBounds)
        {
            double clamped = PetSettings.ClampPixelSize(userPx);
            if (!outsideApp || hasCustomFreePos)
                return clamped;

            string effectiveCorner = PetSettings.ResolvePinnedCorner(corner, pinAboveTaskbar);
            if (!effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase))
                return clamped;

            double bottomGap = screenBounds.Bottom - workArea.Bottom;
            double topGap = workArea.Top - screenBounds.Top;
            double taskbarHeight = bottomGap >= 16.0 ? bottomGap : (topGap >= 16.0 ? topGap : 0.0);
            if (taskbarHeight < 16.0)
                return clamped;

            const double TaskbarMinBufferDip = 6.0;
            double maxFitPx = Math.Floor(((taskbarHeight - TaskbarMinBufferDip) / 9.0) * 10.0) / 10.0;
            return Math.Max(PetSettings.MinPixelSize, Math.Min(clamped, maxFitPx));
        }

        public static string ResolveEffectiveSize(
            string userSize,
            string corner,
            bool pinAboveTaskbar,
            bool hasCustomFreePos,
            bool outsideApp,
            bool previewMode,
            Rect workArea,
            Rect screenBounds)
        {
            string normalizedSize = (userSize == "small" || userSize == "large") ? userSize : "medium";
            if (!outsideApp || hasCustomFreePos)
                return normalizedSize;

            string effectiveCorner = PetSettings.ResolvePinnedCorner(corner, pinAboveTaskbar);
            if (!effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase))
                return normalizedSize;

            double bottomGap = screenBounds.Bottom - workArea.Bottom;
            double topGap = workArea.Top - screenBounds.Top;
            double taskbarHeight = bottomGap >= 16.0 ? bottomGap : (topGap >= 16.0 ? topGap : 0.0);
            if (taskbarHeight < 16.0)
                return normalizedSize;

            double largeSpriteH = 9.0 * PetSettings.PixelSizeFor("large");
            double mediumSpriteH = 9.0 * PetSettings.PixelSizeFor("medium");
            const double TaskbarMinBufferDip = 6.0;
            if (taskbarHeight >= largeSpriteH + TaskbarMinBufferDip)
                return "large";
            if (taskbarHeight >= mediumSpriteH + TaskbarMinBufferDip)
                return "medium";
            return "small";
        }

        bool IsInTaskbarMode(out double barTop, out double barHeight)
        {
            barTop = 0;
            barHeight = 0;
            if (settings.HasCustomFreePos) return false;
            if (tracker.IsTargetVisible && !settings.PinAboveTaskbar) return false;
            string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);
            if (!effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase)) return false;

            Rect work = SystemParameters.WorkArea;
            Rect screen = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
            double bottomGap = screen.Bottom - work.Bottom;
            double topGap = work.Top - screen.Top;
            if (bottomGap >= 16.0)
            {
                barTop = work.Bottom;
                barHeight = bottomGap;
                return true;
            }
            if (topGap >= 16.0)
            {
                barTop = screen.Top;
                barHeight = topGap;
                return true;
            }
            return false;
        }

        double ResolveCurrentEffectivePixelSize()
        {
            Rect work = SystemParameters.WorkArea;
            Rect screen = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
            bool outsideApp = !tracker.IsTargetVisible || tracker.IsMinimized;
            return ResolveEffectivePixelSize(
                settings.PixelSize,
                settings.MinimizedCorner,
                settings.PinAboveTaskbar,
                settings.HasCustomFreePos,
                outsideApp,
                previewMode,
                work,
                screen);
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
            Mascot prevMascot = mascot;
            stage.Children.Clear();
            mascot = new Mascot(activeRenderPixelSize, settings.Skin);
            mascot.CopyAnimationStateFrom(prevMascot);
            mascot.SetVisualScale(1.0);
            ApplyResolvedMascotState();
            stage.Width = mascot.Width;
            stage.Height = mascot.Height;
            stage.Children.Add(mascot);
        }

        public void SetExternalMenuOpen(bool open)
        {
            externalMenuOpen = open;
            if (!open) menuCooldownUntil = DateTime.UtcNow.AddMilliseconds(220);
        }

        bool IsAnyMenuActive
        {
            get { return contextMenuOpen || externalMenuOpen || DateTime.UtcNow < menuCooldownUntil; }
        }

        bool IsPerchedOnTarget
        {
            get
            {
                return !settings.PinAboveTaskbar && tracker.IsTargetVisible && !tracker.IsMinimized && !userMovedWhileInFront &&
                       (tracker.IsCliInFront ? !tracker.WindowBoundsPx.IsEmpty : !tracker.ChatBoxBoundsPx.IsEmpty);
            }
        }

        public void ApplySkin(string skin)
        {
            settings.Skin = Mascot.NormalizeSkin(skin);
            settings.Save();
            if (mascot != null) mascot.SetSkin(settings.Skin);
            ApplyWebsiteMenuTheme(contextMenu, ResolveEffectivePopupTheme());
            SyncActivity();
        }

        public void SetPopupTheme(string popupTheme)
        {
            settings.PopupTheme = PetSettings.NormalizePopupTheme(popupTheme);
            settings.Save();
            ApplyWebsiteMenuTheme(contextMenu, ResolveEffectivePopupTheme());
            lastHoverSignature = "";
            RenderHoverContent();
        }

        public void ApplyPixelSize(double px, bool save = true)
        {
            settings.SetPixelSize(px);
            if (save) settings.Save();
            RebuildMascot(ResolveCurrentEffectivePixelSize());
            SnapToTarget();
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
        }

        public void SetHideWhenInactive(bool hide)
        {
            settings.HideWhenInactive = hide;
            settings.Save();
            SyncVisibility();
        }

        public void SetHideWhenMinimized(bool hide)
        {
            settings.HideWhenMinimized = hide;
            settings.Save();
            SyncVisibility();
        }

        public void SetHideInFullscreen(bool hide)
        {
            settings.HideInFullscreen = hide;
            settings.Save();
            SyncVisibility();
        }

        public void SetShowProgressBubble(bool show)
        {
            settings.ShowProgressBubble = show;
            settings.Save();
            if (!show) CloseProgressBubble();
        }

        public void SetShowHoverCard(bool show)
        {
            settings.ShowHoverCard = show;
            settings.Save();
            if (!show) CloseHoverWindow();
        }

        public void SetStartWithWindows(bool enabled)
        {
            settings.StartWithWindows = enabled;
            PetSettings.ApplyStartup(enabled, Process.GetCurrentProcess().MainModule.FileName);
            settings.Save();
        }

        public void SetAutoUpdate(bool enabled)
        {
            settings.AutoUpdate = enabled;
            settings.Save();
            if (enabled && updater != null) updater.NotifyAutoUpdateEnabled();
        }

        static void RebuildPixelTail(StackPanel tail, Brush fill)
        {
            if (tail == null) return;
            tail.Children.Clear();
            tail.Visibility = Visibility.Collapsed;
        }

        public void SetLanguage(string lang)
        {
            settings.Language = L.NormalizeLanguage(lang);
            L.Apply(settings.Language);
            settings.Save();
            if (!contextMenuOpen) PopulateContextMenu();
            lastHoverSignature = "";
            SyncActivity();
            if (LanguageChanged != null) LanguageChanged();
        }

        public void OpenOnboardingWalkthrough()
        {
            OnboardingWindow.ShowOnce(this, settings);
        }

        void CloseProgressBubble()
        {
            isBubbleOpen = false;
            if (bubbleHideTimer != null) bubbleHideTimer.Stop();
            if (bubbleWindow != null && bubbleWindow.IsVisible)
                bubbleWindow.Hide();
        }

        void UpdateBubblePopupPosition()
        {
            if (bubbleWindow == null) return;
            Rect work = SystemParameters.WorkArea;
            double spriteW = 11.0 * ActivePixelSize;
            double spriteH = 9.0 * ActivePixelSize;
            double padX = StagePadX;
            double padY = StagePadY;
            if (mascot != null && mascot.IsLoaded)
            {
                try
                {
                    Point c = mascot.TransformToAncestor(this).Transform(new Point(mascot.Width * 0.5, 0));
                    padX = c.X - spriteW * 0.5;
                    padY = c.Y;
                }
                catch { }
            }
            bubbleCard.Measure(new Size(256, 200));
            double bw = bubbleWindow.ActualWidth > 10 ? bubbleWindow.ActualWidth : Math.Max(140.0, bubbleCard.DesiredSize.Width + 8.0);
            double bh = bubbleWindow.ActualHeight > 10 ? bubbleWindow.ActualHeight : Math.Max(48.0, bubbleCard.DesiredSize.Height + 8.0);
            double desiredX = Left + padX + spriteW * 0.5 - bw * 0.5;
            double x = Math.Max(work.Left + 4.0, Math.Min(work.Right - bw - 4.0, desiredX));
            double y = Top + padY - bh - 6.0;
            if (y < work.Top + 4.0) y = Top + padY + spriteH + 6.0;
            bubbleWindow.Left = x;
            bubbleWindow.Top = y;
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
            if (tracker.IsInFront || tracker.IsTargetVisible)
            {
                if (isBubbleOpen) CloseProgressBubble();
                return;
            }
            if (!settings.ShowProgressBubble || isHoverOpen || IsAnyMenuActive || dragging || Visibility != Visibility.Visible)
                return;

            var theme = GetTheme(ResolveEffectivePopupTheme());
            bubbleCard.Background = theme.CardBg;
            bubbleCard.BorderBrush = theme.BorderStrong;
            bubbleAccentBar.Background = theme.ProgressFill;
            bubbleProgressTrack.Visibility = snap.HasProgress ? Visibility.Visible : Visibility.Collapsed;
            bubbleAccentBar.Visibility = snap.HasProgress ? Visibility.Collapsed : Visibility.Visible;
            RebuildPixelTail(bubbleTail, theme.BorderStrong);

            string chatTitle = (snap.SessionTitle ?? "").Trim();
            if (!string.IsNullOrEmpty(chatTitle))
            {
                bubbleTitleText.Text = "▪ " + chatTitle;
                bubbleTitleText.Foreground = theme.InkPrimary;
                bubbleTitleText.Visibility = Visibility.Visible;
            }
            else
            {
                bubbleTitleText.Text = "";
                bubbleTitleText.Visibility = Visibility.Collapsed;
            }

            bubbleHeaderText.Text = hdr;
            bubbleHeaderText.Foreground = theme.Accent;
            bubbleBodyText.Text = body;
            bubbleBodyText.Foreground = theme.InkPrimary;
            bubbleProgressTrack.Background = theme.PillHover;
            bubbleProgressTrack.Width = 210;
            bubbleProgressFill.Background = theme.ProgressFill;
            bubbleProgressFill.Width = Math.Max(4.0, 210.0 * (Math.Max(0, Math.Min(100, snap.PercentDone)) / 100.0));

            isBubbleOpen = true;
            UpdateBubblePopupPosition();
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
        }

        public void SetLiveLyrics(bool enabled)
        {
            settings.LiveLyrics = enabled;
            settings.Save();
            lyricsService.Enabled = enabled;
            if (!enabled) HideLyricsOverlay();
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
        }

        public void OpenLyricsFolder()
        {
            try
            {
                lyricsService.EnsureLyricsDirectory();
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + LyricsEngine.LyricsDir + "\"") { UseShellExecute = true });
            }
            catch { }
        }

        public void ReloadLyricPacks()
        {
            lyricsService.EnsureLyricsDirectory();
            lyricsService.ReloadPacks();
        }

        public string GetLyricsStatusSummary()
        {
            return lyricsService.GetStatusSummary();
        }

        static System.Windows.Media.Effects.DropShadowEffect CreateFrozenShadow(double depth, double opacity)
        {
            var eff = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 0,
                ShadowDepth = depth,
                Direction = 315,
                Color = Color.FromRgb(0x0D, 0x0F, 0x14),
                Opacity = opacity,
            };
            if (eff.CanFreeze) eff.Freeze();
            return eff;
        }

        static Geometry FrozenGeometry(string pathData)
        {
            var g = Geometry.Parse(pathData);
            if (g != null && g.CanFreeze) g.Freeze();
            return g;
        }

        void UpdateMangaTailGeometry(bool tailOnLeftSide, double strokeThickness)
        {
            if (lyricTailFill.Data != null && lastLyricTailRight == tailOnLeftSide && Math.Abs(lastLyricTailStroke - strokeThickness) < 0.01)
                return;

            // tailOnLeftSide == true when bubble sits on viewer's right (mascot's left): tail points down-left to mouth.
            lyricTailStroke.StrokeThickness = strokeThickness;
            if (tailOnLeftSide)
            {
                lyricTailHost.HorizontalAlignment = HorizontalAlignment.Left;
                lyricTailHost.Margin = new Thickness(10, 0, 0, -9);
                lyricTailFill.Data = TailFillLeftGeo;
                lyricTailStroke.Data = TailStrokeLeftGeo;
                lyricShell.RenderTransformOrigin = new Point(0.15, 0.88);
            }
            else
            {
                lyricTailHost.HorizontalAlignment = HorizontalAlignment.Right;
                lyricTailHost.Margin = new Thickness(0, 0, 10, -9);
                lyricTailFill.Data = TailFillRightGeo;
                lyricTailStroke.Data = TailStrokeRightGeo;
                lyricShell.RenderTransformOrigin = new Point(0.85, 0.88);
            }
            lastLyricTailRight = tailOnLeftSide;
            lastLyricTailStroke = strokeThickness;
        }

        void HideLyricsOverlay()
        {
            bool changed = isLyricOpen || lastLyricCueIndex != -1;
            isLyricOpen = false;
            lastLyricCueIndex = -1;
            lastLyricFreshCueIndex = -1;
            lastLyricTrackKey = "";
            lastLyricDisplayText = "";
            lastLyricWasDrop = false;
            liveDropAnimStartUtc = DateTime.MinValue;
            lyricNeedsMeasure = true;
            lastLyricAnchorLeft = double.NaN;
            lastLyricAnchorTop = double.NaN;
            lastLyricAnchorPx = double.NaN;
            lastLyricActualW = double.NaN;
            lastLyricActualH = double.NaN;
            lastLyricWorkArea = Rect.Empty;
            if (lyricWindow != null && lyricWindow.IsVisible)
                lyricWindow.Hide();
            if (mascot != null && mascot.SuppressMusicNotes)
                mascot.SuppressMusicNotes = false;
            if (changed && mascot != null)
                mascot.RefreshVisuals();
        }

        Rect GetCurrentWorkAreaDip()
        {
            Rect work = SystemParameters.WorkArea;
            try
            {
                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    var scr = System.Windows.Forms.Screen.FromHandle(hwnd);
                    if (scr != null)
                    {
                        work = new Rect(
                            scr.WorkingArea.Left / dpiX,
                            scr.WorkingArea.Top / dpiY,
                            scr.WorkingArea.Width / dpiX,
                            scr.WorkingArea.Height / dpiY);
                    }
                }
            }
            catch { }
            return work;
        }

        void UpdateLyricWindowPosition(bool forceMeasure = false)
        {
            if (lyricWindow == null || !isLyricOpen) return;

            Rect work = GetCurrentWorkAreaDip();
            bool workAreaChanged = lastLyricWorkArea.IsEmpty ||
                                   Math.Abs(work.Left - lastLyricWorkArea.Left) > 0.5 ||
                                   Math.Abs(work.Top - lastLyricWorkArea.Top) > 0.5 ||
                                   Math.Abs(work.Width - lastLyricWorkArea.Width) > 0.5 ||
                                   Math.Abs(work.Height - lastLyricWorkArea.Height) > 0.5;

            double curPx = ActivePixelSize;
            double curW = lyricWindow.ActualWidth;
            double curH = lyricWindow.ActualHeight;
            if (!forceMeasure && !lyricNeedsMeasure && !workAreaChanged &&
                !double.IsNaN(lastLyricAnchorLeft) &&
                Math.Abs(Left - lastLyricAnchorLeft) <= 0.25 &&
                Math.Abs(Top - lastLyricAnchorTop) <= 0.25 &&
                Math.Abs(curPx - lastLyricAnchorPx) <= 0.02 &&
                settings.NewYearsCap == lastLyricAnchorCap &&
                Math.Abs(curW - lastLyricActualW) <= 0.5 &&
                Math.Abs(curH - lastLyricActualH) <= 0.5)
            {
                return;
            }
            double spriteW = 11.0 * curPx;
            double spriteH = 9.0 * curPx;
            double padX = StagePadX;
            double padY = StagePadY;
            if (mascot != null && mascot.IsLoaded)
            {
                try
                {
                    Point c = mascot.TransformToAncestor(this).Transform(new Point(mascot.Width * 0.5, 0));
                    padX = c.X - spriteW * 0.5;
                    padY = c.Y;
                }
                catch { }
            }

            if (forceMeasure || lyricNeedsMeasure || curW <= 10)
            {
                lyricShell.Measure(new Size(340, 130));
                lastLyricMeasuredW = Math.Max(90.0, lyricShell.DesiredSize.Width);
                lastLyricMeasuredH = Math.Max(52.0, lyricShell.DesiredSize.Height);
                lyricNeedsMeasure = false;
            }
            double lw = curW > 10 ? curW : lastLyricMeasuredW;
            double lh = curH > 10 ? curH : lastLyricMeasuredH;

            double mascotLeft = Left + padX;
            double mascotRight = mascotLeft + spriteW;
            double mascotBottom = Top + padY + spriteH;
            double mascotMouthY = Top + padY + spriteH * 0.42;

            // Always keep manga speech bubble locked on viewer's right (mascot's left) — zero left/right flipping.
            // If clamped against the right monitor edge or bottom-right player bar, lift cleanly above head/bar.
            lyricPlacedRight = true;
            if (!lastLyricTailRight)
                UpdateMangaTailGeometry(true, lastLyricWasDrop ? 2.8 : 2.0);

            double desiredX = mascotRight - 14.0;
            double x = Math.Max(work.Left - 8.0, Math.Min(work.Right - lw + 8.0, desiredX));
            double y = mascotMouthY - lh + 24.0;

            double headGap = settings.NewYearsCap ? 10.0 : 2.0;
            double aboveY = Top + padY - lh + 16.0 - headGap;
            bool overlapsMascot = x < (mascotRight - 16.0) && (x + lw) > (mascotLeft + 10.0);
            if (overlapsMascot)
            {
                y = aboveY >= (work.Top - 6.0) ? aboveY : (mascotBottom - 12.0);
            }

            // Bottom-right player-bar safe zone (~96px): keep YTM/Spotify repeat/expand buttons unobstructed.
            bool nearBottomRight = mascotRight >= (work.Right - 220.0) && mascotBottom >= (work.Bottom - 130.0);
            double bottomLimit = nearBottomRight ? (work.Bottom - 96.0) : work.Bottom;
            if (nearBottomRight && (y + lh) > bottomLimit)
            {
                double safeTop = bottomLimit - lh;
                y = aboveY >= (work.Top - 6.0) ? Math.Min(aboveY, safeTop) : safeTop;
            }

            double maxTop = Math.Max(work.Top - 6.0, bottomLimit - lh + (nearBottomRight ? 0.0 : 8.0));
            y = Math.Max(work.Top - 6.0, Math.Min(maxTop, y));

            if (double.IsNaN(lyricWindow.Left) || Math.Abs(lyricWindow.Left - x) > 0.2)
                lyricWindow.Left = x;
            if (double.IsNaN(lyricWindow.Top) || Math.Abs(lyricWindow.Top - y) > 0.2)
                lyricWindow.Top = y;

            lastLyricAnchorLeft = Left;
            lastLyricAnchorTop = Top;
            lastLyricAnchorPx = curPx;
            lastLyricAnchorCap = settings.NewYearsCap;
            lastLyricActualW = curW;
            lastLyricActualH = curH;
            lastLyricWorkArea = work;
        }

        void ApplyLyricStyle(bool isDrop, string displayText)
        {
            bool hasDeva = LyricsEngine.ContainsDevanagari(displayText);
            string styleKey = (isDrop ? "D" : "H") + "|" + (hasDeva ? "dv" : "lt") + "|" + (lyricPlacedRight ? "R" : "L");
            if (styleKey == lastLyricStyleKey) return;
            lastLyricStyleKey = styleKey;
            lyricNeedsMeasure = true;

            lyricText.FontFamily = (hasDeva || isDrop) ? (hasDeva ? DevanagariFont : UiFont) : UiFont;
            lyricText.Foreground = MangaInk;
            lyricCard.Background = MangaWhite;
            lyricCard.BorderBrush = MangaInk;

            double stroke = isDrop ? 2.8 : 2.0;
            lyricCard.BorderThickness = new Thickness(stroke);
            UpdateMangaTailGeometry(lyricPlacedRight, stroke);

            if (isDrop)
            {
                lyricText.FontSize = hasDeva ? 18.0 : 15.5;
                lyricText.FontWeight = FontWeights.Bold;
                lyricCard.CornerRadius = new CornerRadius(14);
                lyricCard.Padding = new Thickness(14, 6, 14, 8);
                lyricDropBurstBg.Visibility = Visibility.Visible;
                lyricDropBurst.Visibility = Visibility.Visible;
                lyricCard.Effect = DropLyricShadow;
            }
            else
            {
                lyricText.FontSize = hasDeva ? 13.5 : 12.6;
                lyricText.FontWeight = FontWeights.Bold;
                lyricCard.CornerRadius = new CornerRadius(13);
                lyricCard.Padding = new Thickness(12, 6, 12, 7);
                lyricDropBurstBg.Visibility = Visibility.Collapsed;
                lyricDropBurst.Visibility = Visibility.Collapsed;
                lyricCard.Effect = NormalLyricShadow;
            }
        }

        void UpdateLiveLyricsOverlay()
        {
            if (lyricWindow == null) return;
            if (!settings.LiveLyrics || dragging || isHoverOpen || isBubbleOpen || IsAnyMenuActive || Visibility != Visibility.Visible)
            {
                HideLyricsOverlay();
                return;
            }

            DateTime nowUtc = DateTime.UtcNow;
            LyricCue cue;
            int cueIdx;
            double cueAge;
            bool isDrop;
            bool playing;
            string sourceLabel;
            string trackKey;
            int nextCueIdx;
            double nextCueGapSec;
            bool hasActiveCues;
            if (!lyricsService.TryGetActiveCue(nowUtc, out cue, out cueIdx, out cueAge, out isDrop, out playing, out sourceLabel, out trackKey, out nextCueIdx, out nextCueGapSec, out hasActiveCues))
            {
                bool sameTrack = !string.IsNullOrEmpty(lastLyricTrackKey) && string.Equals(trackKey, lastLyricTrackKey, StringComparison.Ordinal);
                bool forwardImmediateGap = isLyricOpen && sameTrack && lastLyricCueIndex >= 0 &&
                                           nextCueIdx == lastLyricCueIndex + 1 && nextCueGapSec <= 2.2;
                if (!playing || !hasActiveCues || !forwardImmediateGap)
                {
                    HideLyricsOverlay();
                }
                else
                {
                    // Short forward inter-cue gap (<= 2.2s): keep bubble open and avoid hiding/notes flicker.
                    UpdateLyricWindowPosition(false);
                }
                return;
            }

            string displayText = cue.GetDisplayText(isDrop);
            bool wasOpen = isLyricOpen;
            bool dropJustTriggered = isDrop && !lastLyricWasDrop;
            bool isNewCue = !wasOpen || cueIdx != lastLyricCueIndex || trackKey != lastLyricTrackKey || displayText != lastLyricDisplayText;

            if (dropJustTriggered)
                liveDropAnimStartUtc = nowUtc;
            else if (!isDrop)
                liveDropAnimStartUtc = DateTime.MinValue;

            if (isNewCue)
            {
                if (!wasOpen || trackKey != lastLyricTrackKey)
                    lastLyricFreshCueIndex = cueIdx;
                else
                    lastLyricFreshCueIndex = -1;

                lastLyricCueIndex = cueIdx;
                lastLyricTrackKey = trackKey;
                lastLyricDisplayText = displayText;
                lastLyricWasDrop = isDrop;
                ApplyLyricStyle(isDrop, displayText);
                lyricText.Text = displayText;
                isLyricOpen = true;
                if (mascot != null && !mascot.SuppressMusicNotes)
                {
                    mascot.SuppressMusicNotes = true;
                    mascot.RefreshVisuals();
                }
                if (!lyricWindow.IsVisible)
                    lyricWindow.Show();
                UpdateLyricWindowPosition(true);
            }
            else
            {
                lastLyricWasDrop = isDrop;
                ApplyLyricStyle(isDrop, displayText);
                UpdateLyricWindowPosition(false);
            }

            double cueDur = Math.Max(0.25, cue.EndSec - cue.StartSec);
            double remaining = Math.Max(0.0, cueDur - cueAge);
            bool longGapAfterCue = nextCueGapSec > 2.2;
            double scale = 1.0;
            double slideY = 0.0;
            double tilt = 0.0;
            double opacity = 1.0;

            if (isDrop)
            {
                double animAge = dropJustTriggered || liveDropAnimStartUtc > DateTime.MinValue
                    ? Math.Min(cueAge, Math.Max(0.0, (nowUtc - liveDropAnimStartUtc).TotalSeconds))
                    : cueAge;
                if (animAge < 0.08)
                {
                    double p = animAge / 0.08;
                    double ease = 1.0 - (1.0 - p) * (1.0 - p);
                    scale = 0.68 + (1.24 - 0.68) * ease;
                    slideY = 6.0 - 9.0 * ease;
                    tilt = (lyricPlacedRight ? -3.0 : 3.0) * ease;
                    opacity = 1.0;
                }
                else if (animAge < 0.24)
                {
                    double p = (animAge - 0.08) / 0.16;
                    double ease = 1.0 - Math.Pow(1.0 - p, 3.0);
                    scale = 1.24 + (1.0 - 1.24) * ease;
                    slideY = -3.0 + 3.0 * ease;
                    tilt = (lyricPlacedRight ? -3.0 : 3.0) * (1.0 - ease);
                    opacity = 1.0;
                }
                if (longGapAfterCue && cueDur >= 0.45 && remaining < 0.12)
                    opacity = Math.Min(opacity, remaining / 0.12);
            }
            else
            {
                bool freshOpen = (cueIdx == lastLyricFreshCueIndex);
                if (cueAge < 0.10)
                {
                    double p = cueAge / 0.10;
                    double ease = 1.0 - Math.Pow(1.0 - p, 3.0);
                    if (freshOpen)
                    {
                        scale = 0.85 + 0.15 * ease;
                        slideY = 4.0 * (1.0 - ease);
                        opacity = ease;
                    }
                    else
                    {
                        // Swap smoothly in place during continuous flow (zero cue-to-cue fade blink).
                        scale = 0.94 + 0.06 * ease;
                        slideY = 2.5 * (1.0 - ease);
                        opacity = 1.0;
                    }
                }
                if (longGapAfterCue && cueDur >= 0.40 && remaining < 0.12)
                    opacity = Math.Min(opacity, remaining / 0.12);
            }

            lyricScale.ScaleX = scale;
            lyricScale.ScaleY = scale;
            lyricTilt.Angle = tilt;
            lyricSlide.Y = slideY;
            lyricShell.Opacity = Math.Max(0.0, Math.Min(1.0, opacity));
        }

        public void SetDarkEyes(bool enabled)
        {
            settings.DarkEyes = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
        }

        public void SetNewYearsCap(bool enabled)
        {
            settings.NewYearsCap = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
        }

        public void SetIdleSnow(bool enabled)
        {
            settings.IdleSnow = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            if (mascot != null) mascot.RefreshVisuals();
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

        Rect GetMascotMonitorBoundsPx()
        {
            if (!settings.PinAboveTaskbar && tracker.IsTargetVisible && !tracker.TargetMonitorBoundsPx.IsEmpty)
                return tracker.TargetMonitorBoundsPx;
            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            return new Rect(0, 0, SystemParameters.PrimaryScreenWidth * dpiX, SystemParameters.PrimaryScreenHeight * dpiY);
        }

        bool SyncVisibility()
        {
            Rect mascotMon = GetMascotMonitorBoundsPx();
            bool otherAppFullscreen = tracker.IsOtherAppFullscreen &&
                (tracker.FullscreenMonitorBoundsPx.IsEmpty || tracker.FullscreenMonitorBoundsPx.IntersectsWith(mascotMon));

            bool shouldHide = ShouldHideMascot(
                settings.HideWhenInactive,
                settings.HideWhenMinimized,
                tracker.IsAppOpen,
                tracker.IsAppMinimized,
                tracker.HasActiveCli,
                tracker.HasVisibleCli,
                tracker.IsCliMinimized,
                previewMode,
                contextMenuOpen || externalMenuOpen,
                settings.HideInFullscreen,
                otherAppFullscreen);

            if (shouldHide)
            {
                hoverLeaveTimer.Stop();
                CloseHoverWindow();
                CloseProgressBubble();
                HideLyricsOverlay();
                if (Visibility != Visibility.Hidden)
                    Visibility = Visibility.Hidden;
                return true;
            }

            if (Visibility != Visibility.Visible)
            {
                if (!dragging) CommitEffectiveSizeNow();
                Point desired = ComputeDesiredPositionForPx(targetEffectivePixelSize);
                Left = desired.X;
                Top = desired.Y;
                double footX = desired.X + StagePadX + 5.5 * targetEffectivePixelSize;
                double footY = desired.Y + StagePadY + 9.0 * targetEffectivePixelSize;
                targetLeft = footX;
                targetTop = footY;
                moveState.Reset(footX, footY, activeRenderPixelSize);
                if (mascot != null) { mascot.SetTransitionScale(1.0, 1.0); mascot.SetVisualScale(1.0); }
                Visibility = Visibility.Visible;
                string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);
                if ((!tracker.IsTargetVisible || settings.PinAboveTaskbar) && !settings.HasCustomFreePos &&
                    effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase) &&
                    !tracker.IsStartOrShellPopupOpen)
                {
                    EnsureTopmost();
                }
            }
            return false;
        }

        public void SetMinimizedCorner(string corner)
        {
            settings.HasCustomFreePos = false;
            settings.MinimizedCorner = PetSettings.NormalizeCorner(corner);
            settings.Save();
            bool isTaskbar = settings.MinimizedCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase);
            tracker.TrackTaskbarItems = isTaskbar;
            if (isTaskbar) tracker.RefreshTaskbarSpansNow();
            if (!tracker.IsTargetVisible || settings.PinAboveTaskbar) SnapToTarget();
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
        }

        public void SetLockPosition(bool locked)
        {
            settings.LockPosition = locked;
            settings.Save();
        }

        public void SetTransitionStyle(string style)
        {
            settings.TransitionStyle = MascotCore.NormalizeTransitionStyle(style);
            settings.Save();
        }

        public void SetAutoGeminiSkin(bool enabled)
        {
            settings.AutoGeminiSkin = enabled;
            settings.Save();
            ApplyResolvedMascotState();
            RenderHoverContent();
        }

        public void SetCliPlacement(string placement)
        {
            settings.CliPlacement = PetSettings.NormalizeCliPlacement(placement);
            settings.Save();
            tracker.TrackCliWindows = settings.CliPlacement != "off";
            tracker.CliPlacementMode = settings.CliPlacement;
            if (tracker.IsTargetVisible && tracker.IsCliInFront)
            {
                userMovedWhileInFront = false;
                SnapToTarget();
            }
        }

        public void ResetPosition()
        {
            settings.HasCustomFreePos = false;
            settings.Save();
            userMovedWhileInFront = false;
            SnapToTarget();
        }

        internal static MascotMood ResolveMood(
            bool previewMode,
            MascotMood previewMood,
            bool isInFront,
            bool pinAboveTaskbar,
            bool hasFocusedSurface,
            bool inVoiceMode,
            bool voiceAgentSpeaking,
            bool inDictation,
            bool isUserTyping,
            ActivitySnapshot focused,
            IList<ActivitySnapshot> actives,
            ActivitySnapshot latest)
        {
            if (previewMode) return previewMood;

            // Outside Antigravity, minimized, pinned to taskbar, or on an overview screen without a chatbox:
            // show Multitasking whenever 2+ sessions are running concurrently!
            int activeCount = actives != null ? actives.Count : 0;
            if (!isInFront || pinAboveTaskbar || !hasFocusedSurface)
            {
                if (activeCount >= 2)
                    return MascotMood.Multitasking;
                if (activeCount == 1)
                    return actives[0].Mood;
                if (isInFront && isUserTyping)
                    return MascotMood.Typing;
                if ((focused != null && focused.IsQuotaExhausted) || (latest != null && latest.IsQuotaExhausted))
                    return MascotMood.QuotaExhausted;
                if (latest != null && latest.Mood != MascotMood.Idle && latest.Mood != MascotMood.Sleeping)
                    return latest.Mood;
                if ((focused != null && focused.IsLowQuota) || (latest != null && latest.IsLowQuota))
                    return MascotMood.LowUsage;
                return latest != null ? latest.Mood : MascotMood.Idle;
            }

            // Inside an active Antigravity chat or agy CLI terminal: react specifically to that focused session!
            if (inVoiceMode)
                return voiceAgentSpeaking ? MascotMood.Speaking : MascotMood.Listening;
            if (inDictation)
                return MascotMood.Listening;

            if (focused != null && focused.IsBusy)
                return focused.Mood;
            if (isUserTyping)
                return MascotMood.Typing;
            if (focused != null)
                return focused.Mood;
            return latest != null ? latest.Mood : MascotMood.Idle;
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
                return Mascot.GeminiSkin;
            return Mascot.NormalizeSkin(settings.Skin);
        }

        ActivitySnapshot BuildGeminiSnapshot()
        {
            MascotMood gm = MascotMood.Idle;
            string action = "At rest · Gemini ready";
            if (tracker.InVoiceMode)
            {
                gm = tracker.VoiceAgentSpeaking ? MascotMood.Speaking : MascotMood.Listening;
                action = tracker.VoiceAgentSpeaking ? "Gemini Live · Speaking" : "Gemini Live · Listening";
            }
            else if (tracker.InDictation)
            {
                gm = MascotMood.Listening;
                action = "Listening to microphone";
            }
            else if (tracker.IsGeminiBusy)
            {
                gm = tracker.GeminiMood;
                action = !string.IsNullOrEmpty(tracker.GeminiActionLabel) ? tracker.GeminiActionLabel : "Generating response";
            }
            else if (tracker.IsUserTyping)
            {
                gm = MascotMood.Typing;
                action = "Composing in Gemini";
            }
            else if (tracker.GeminiMood == MascotMood.Done)
            {
                gm = MascotMood.Done;
                action = !string.IsNullOrEmpty(tracker.GeminiActionLabel) ? tracker.GeminiActionLabel : "Finished responding";
            }
            return new ActivitySnapshot
            {
                Mood = gm,
                SessionId = "gemini-app",
                SessionTitle = !string.IsNullOrWhiteSpace(tracker.ActiveChatTitle) ? tracker.ActiveChatTitle : "Google Gemini",
                Source = "Google Gemini",
                ActionLabel = action,
                FocusDetail = tracker.WindowBoundsPx.Height > 0 && tracker.WindowBoundsPx.Height < 280 ? "Mini Chat Bar" : "Gemini Desktop App",
                IsBusy = tracker.IsGeminiBusy,
                UpdatedAt = DateTime.Now,
            };
        }

        MascotMood ResolveCurrentMood()
        {
            if (!previewMode && tracker.IsGeminiInFront)
                return BuildGeminiSnapshot().Mood;

            bool hasSurface = tracker.IsCliInFront ? !tracker.WindowBoundsPx.IsEmpty : !tracker.ChatBoxBoundsPx.IsEmpty;
            return ResolveMood(
                previewMode,
                previewMood,
                tracker.IsTargetVisible,
                settings.PinAboveTaskbar,
                hasSurface,
                tracker.InVoiceMode,
                tracker.VoiceAgentSpeaking,
                tracker.InDictation,
                tracker.IsUserTyping,
                monitor.FocusedSession,
                monitor.ActiveSessions,
                monitor.Latest);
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
                nextMood != lastAppliedMood && !(tracker.IsInFront && tracker.IsUserTyping) &&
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
            bool insideFocusedSurface = tracker.IsInFront && !settings.PinAboveTaskbar &&
                (tracker.IsCliInFront ? !tracker.WindowBoundsPx.IsEmpty : !tracker.ChatBoxBoundsPx.IsEmpty);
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
                ApplyWebsiteMenuTheme(contextMenu, desiredSkin);
                if (contextMenuOpen) PopulateContextMenu();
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

            if (mascot != null)
            {
                var activeSnap = (tracker.IsInFront && monitor.FocusedSession != null) ? monitor.FocusedSession : monitor.Latest;
                string label = activeSnap != null && !string.IsNullOrEmpty(activeSnap.ActionLabel)
                    ? activeSnap.ActionLabel
                    : ActivityMonitor.MoodDefaultLabel(mascot.Mood);
                AutomationProperties.SetName(stage, "AgyPet: " + mascot.Mood + " — " + label);
            }

            if (isHoverOpen || !previewMode)
                RenderHoverContent();

            if (!previewMode && mascot != null)
            {
                if (tracker.IsInFront || tracker.IsTargetVisible)
                {
                    if (isBubbleOpen) CloseProgressBubble();
                }
                var bubbleSnap = (tracker.IsTargetVisible && monitor.FocusedSession != null)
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
            var theme = GetTheme(ResolveEffectivePopupTheme());
            hoverCard.Background = theme.CardBg;
            hoverCard.BorderBrush = theme.BorderStrong;
            hoverAccentBar.Background = theme.ProgressFill;
            RebuildPixelTail(hoverTail, theme.BorderStrong);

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

            string sig = BuildHoverSignature(ResolveEffectivePopupTheme(), nowPlaying, previewMode, previewMood, single, actives);
            bool anyProgressBar = !previewMode && ((single != null && single.HasProgress) ||
                (actives != null && actives.Exists(s => s != null && s.HasProgress)));
            hoverAccentBar.Visibility = anyProgressBar ? Visibility.Collapsed : Visibility.Visible;
            if (string.Equals(sig, lastHoverSignature, StringComparison.Ordinal))
                return;
            lastHoverSignature = sig;

            double savedScroll = sessionScroll.VerticalOffset;
            cardHeaderWrap.Children.Clear();
            sessionList.Children.Clear();

            if (previewMode)
            {
                sessionScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                var fake = new ActivitySnapshot
                {
                    Mood = previewMood,
                    SessionTitle = "Preview Mode",
                    ActionLabel = ActivityMonitor.MoodDefaultLabel(previewMood),
                    FocusDetail = previewMood == MascotMood.LowUsage
                        ? "Gemini (High) · 5-hour & weekly usage limits low"
                        : (previewMood == MascotMood.QuotaExhausted
                            ? "Resets in 2h 15m · Right-click → Live Mode"
                            : "Right-click → Live Mode to resume tracking"),
                    LastModelName = (previewMood == MascotMood.LowUsage || previewMood == MascotMood.QuotaExhausted) ? "Gemini (High)" : "",
                    LimitScope = (previewMood == MascotMood.LowUsage || previewMood == MascotMood.QuotaExhausted) ? QuotaLimitScope.Both : QuotaLimitScope.None,
                    IsBusy = false,
                };
                sessionList.Children.Add(BuildSessionItem(fake, theme, false, nowPlaying));
                return;
            }

            if (actives != null && actives.Count > 1)
            {
                // Multi-session header + scrollable list when > 2 active sessions!
                var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                if (!string.IsNullOrEmpty(nowPlaying))
                {
                    var npBadge = BuildNowPlayingBadge(nowPlaying, theme);
                    DockPanel.SetDock(npBadge, Dock.Right);
                    hdr.Children.Add(npBadge);
                }
                else if (actives.Count > 2)
                {
                    var scrollHint = new TextBlock
                    {
                        Text = "Scroll ↕",
                        Foreground = theme.InkMuted,
                        FontSize = 10.5,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        FontFamily = UiFont,
                    };
                    DockPanel.SetDock(scrollHint, Dock.Right);
                    hdr.Children.Add(scrollHint);
                }
                var countBadge = new TextBlock
                {
                    Text = L.F("status.sessions", actives.Count),
                    Foreground = theme.InkPrimary,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = UiFont,
                };
                hdr.Children.Add(countBadge);

                cardHeaderWrap.Children.Add(hdr);
                sessionScroll.VerticalScrollBarVisibility = actives.Count > 2 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;

                for (int i = 0; i < actives.Count; i++)
                {
                    sessionList.Children.Add(BuildSessionItem(actives[i], theme, i > 0, ""));
                }
                if (actives.Count > 2 && savedScroll > 0)
                    sessionScroll.ScrollToVerticalOffset(savedScroll);
            }
            else
            {
                sessionScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                sessionList.Children.Add(BuildSessionItem(single, theme, false, nowPlaying));
            }
        }

        Border BuildNowPlayingBadge(string track, UiTheme theme)
        {
            return new Border
            {
                Background = theme.PillHover,
                BorderBrush = theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 2.5, 8, 2.5),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "♪ " + track,
                    Foreground = theme.Accent,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = UiFont,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = CardWidth - 48,
                },
            };
        }

        UIElement BuildSessionItem(ActivitySnapshot snap, UiTheme theme, bool withTopDivider, string nowPlayingBadge)
        {
            var stack = new StackPanel();
            if (withTopDivider)
            {
                stack.Children.Add(new Border
                {
                    Height = 1,
                    Background = theme.BorderSubtle,
                    Margin = new Thickness(0, 8, 0, 8),
                });
            }

            double innerW = CardWidth - 34;
            if (!string.IsNullOrEmpty(nowPlayingBadge))
            {
                var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
                var np = BuildNowPlayingBadge(nowPlayingBadge, theme);
                DockPanel.SetDock(np, Dock.Right);
                np.HorizontalAlignment = HorizontalAlignment.Right;
                topRow.Children.Add(np);
                stack.Children.Add(topRow);
            }

            var titleGrid = new Grid();
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = DotBrushForMood(snap.Mood, ResolveEffectivePopupTheme()),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 7, 0),
            };
            Grid.SetColumn(dot, 0);
            titleGrid.Children.Add(dot);

            var titleTb = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(snap.SessionTitle) ? snap.Source : snap.SessionTitle,
                Foreground = theme.InkSecondary,
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                FontFamily = UiFont,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.None,
            };
            Grid.SetColumn(titleTb, 1);
            titleGrid.Children.Add(titleTb);
            stack.Children.Add(titleGrid);

            stack.Children.Add(new TextBlock
            {
                Text = snap.ActionLabel,
                Foreground = theme.InkPrimary,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = UiFont,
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
                    Foreground = theme.InkMuted,
                    FontSize = 11,
                    FontFamily = UiFont,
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
                        Background = theme.PillHover,
                        BorderBrush = theme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(7),
                        Padding = new Thickness(8, 2.5, 8, 2.5),
                        Margin = new Thickness(0, 5, 0, 0),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Child = new TextBlock
                        {
                            Text = badgeText,
                            Foreground = theme.Accent,
                            FontSize = 10,
                            FontWeight = FontWeights.SemiBold,
                            FontFamily = UiFont,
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
                        Background = theme.ProgressFill,
                    });
                }
                if (activeSliceW > 1)
                {
                    barRow.Children.Add(new Border
                    {
                        Height = 5,
                        Width = activeSliceW,
                        CornerRadius = doneW > 0 ? new CornerRadius(0, 2.5, 2.5, 0) : new CornerRadius(2.5),
                        Background = theme.ActiveSlice,
                    });
                }

                stack.Children.Add(new Border
                {
                    Height = 5,
                    Width = innerW,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(2.5),
                    Background = theme.PillHover,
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
                    Foreground = theme.InkSecondary,
                    FontSize = 10.8,
                    FontFamily = UiFont,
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
                    Background = theme.PillHover,
                    Child = new Border
                    {
                        Height = 4,
                        Width = innerW * 0.28,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        CornerRadius = new CornerRadius(2),
                        Background = theme.ActiveSlice,
                    },
                    Margin = new Thickness(0, 8, 0, 4),
                });
            }

            return stack;
        }

        internal static Brush DotBrushForMood(MascotMood mood, bool darkSkin)
        {
            return DotBrushForMood(mood, darkSkin ? Mascot.DarkSkin : Mascot.ClassicSkin);
        }

        internal static Brush DotBrushForMood(MascotMood mood, string skin)
        {
            string norm = Mascot.NormalizeSkin(skin);
            if (norm == Mascot.DarkSkin)
            {
                if (mood == MascotMood.Idle || mood == MascotMood.Sleeping) return BrushHex(0x71, 0x71, 0x7A);
                return BrushHex(0xF4, 0xF4, 0xF5);
            }
            if (norm == Mascot.LightSkin)
            {
                if (mood == MascotMood.Idle || mood == MascotMood.Sleeping) return BrushHex(0x94, 0xA3, 0xB8);
                if (mood == MascotMood.Done || mood == MascotMood.Background) return BrushHex(0x34, 0xA8, 0x53);
                if (mood == MascotMood.LowUsage || mood == MascotMood.Alert) return BrushHex(0xF5, 0x9E, 0x0B);
                if (mood == MascotMood.QuotaExhausted || mood == MascotMood.Error) return BrushHex(0xEF, 0x44, 0x44);
                return BrushHex(0x20, 0x21, 0x24);
            }
            switch (mood)
            {
                case MascotMood.Done: return BrushHex(0x34, 0xA8, 0x53);
                case MascotMood.QuotaExhausted:
                case MascotMood.Error: return BrushHex(0xEF, 0x44, 0x44);
                case MascotMood.Delegating: return BrushHex(0x8B, 0x5C, 0xF6);
                case MascotMood.LowUsage:
                case MascotMood.Alert: return BrushHex(0xF5, 0x9E, 0x0B);
                case MascotMood.Question: return BrushHex(0x38, 0xBD, 0xF8);
                case MascotMood.Idle:
                case MascotMood.Sleeping: return BrushHex(0x64, 0x74, 0x8B);
                default: return BrushHex(0x25, 0x75, 0xFC);
            }
        }

        // ---- Positioning & Smooth 60fps Motion ----

        void PollTarget()
        {
            if (dragging || IsAnyMenuActive) return;
            tracker.TrackCliWindows = settings.CliPlacement != "off";
            tracker.CliPlacementMode = settings.CliPlacement;
            tracker.TrackMusicAudio = settings.Headphones;
            tracker.Poll();
            int curAccountEpoch = monitor.AccountSwitchedEpoch;
            if (curAccountEpoch != lastAccountSwitchedEpoch)
            {
                lastAccountSwitchedEpoch = curAccountEpoch;
                tracker.ClearCachedQuota();
            }
            if (!previewMode && tracker.IsInFront && (tracker.IsUserTyping || tracker.InVoiceMode || tracker.InDictation) &&
                (DateTime.UtcNow - lastTypingWakeUtc).TotalSeconds >= 2.0)
            {
                lastTypingWakeUtc = DateTime.UtcNow;
                monitor.WakeUp();
            }
            monitor.PreferredChatCandidates = tracker.ActiveChatCandidates;
            monitor.PreferredChatTitle = tracker.ActiveChatTitle;
            monitor.PreferredSource = tracker.IsCliInFront ? "Antigravity CLI" : "";
            monitor.PreferAppOnly = tracker.IsTargetVisible && !tracker.IsCliInFront;
            monitor.ExternalQuotaText = tracker.VisibleQuotaText;

            if (!previewMode)
                ApplyResolvedMascotState();

            if (SyncVisibility()) return;

            bool nowInFront = tracker.IsTargetVisible;
            bool hasTargetBox = tracker.IsCliInFront ? !tracker.WindowBoundsPx.IsEmpty : !tracker.ChatBoxBoundsPx.IsEmpty;
            bool nowOnChatScreen = !settings.PinAboveTaskbar && nowInFront && !tracker.IsMinimized && hasTargetBox;

            if (tracker.IsInFront && isHoverOpen)
                CloseHoverWindow();

            // Whenever the user enters an Antigravity chat (from another app OR back from Antigravity Settings),
            // ALWAYS snap back cleanly above the chatbox!
            if (nowOnChatScreen && !wasOnChatScreen)
                userMovedWhileInFront = false;
            wasOnChatScreen = nowOnChatScreen;

            if (nowOnChatScreen && userMovedWhileInFront) return;

            // Keep AgyPet above Shell_TrayWnd when docked along the Windows taskbar itself (without fighting Start menu / Search overlays).
            string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);
            bool usingTaskbar = (!nowInFront || settings.PinAboveTaskbar) && !settings.HasCustomFreePos &&
                effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase);
            tracker.TrackTaskbarItems = effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase) && !settings.HasCustomFreePos;
            if (usingTaskbar && !tracker.IsStartOrShellPopupOpen)
                EnsureTopmost();

            if (!dragging) UpdateTargetEffectiveSize();

            if (usingTaskbar && wasUsingTaskbar && tracker.IsStartOrShellPopupOpen && !double.IsNaN(targetLeft))
            {
                UpdateMascotEyeGaze();
                return;
            }

            Point desired = ComputeDesiredPositionForPx(targetEffectivePixelSize);
            double nextLeft = desired.X + StagePadX + 5.5 * targetEffectivePixelSize;
            double nextTop = desired.Y + StagePadY + 9.0 * targetEffectivePixelSize;
            if (usingTaskbar && wasUsingTaskbar && !double.IsNaN(targetLeft) &&
                Math.Abs(nextLeft - targetLeft) < 6.0 && Math.Abs(nextTop - targetTop) < 3.0)
            {
                nextLeft = targetLeft;
                nextTop = targetTop;
            }
            wasUsingTaskbar = usingTaskbar;
            targetLeft = nextLeft;
            targetTop = nextTop;
            UpdateMascotEyeGaze();
        }

        void UpdateMascotEyeGaze()
        {
            if (mascot == null || mascot.Mood != MascotMood.Idle) return;
            POINT cur;
            if (!GetCursorPos(out cur)) return;
            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            double footX = Left + StagePadX + 5.5 * activeRenderPixelSize;
            double footY = Top + StagePadY + 9.0 * activeRenderPixelSize;
            double eyeCenterX = footX * dpiX;
            double eyeCenterY = (footY - 5.6 * ActivePixelSize) * dpiY;
            double nx, ny;
            Mascot.NormalizeLookOffset(cur.X - eyeCenterX, cur.Y - eyeCenterY, out nx, out ny);
            mascot.SetLookOffset(nx, ny);
        }

        void TickSmoothGlide()
        {
            DateTime now = DateTime.UtcNow;
            double dt = Math.Min(0.05, Math.Max(0.001, (now - lastAnimTime).TotalSeconds));
            lastAnimTime = now;

            if (dragging || IsAnyMenuActive || Visibility != Visibility.Visible || double.IsNaN(targetLeft))
            {
                HideLyricsOverlay();
                return;
            }
            double curFootX = Left + StagePadX + 5.5 * activeRenderPixelSize;
            double curFootY = Top + StagePadY + 9.0 * activeRenderPixelSize;
            if (double.IsNaN(moveState.BaseX) || double.IsNaN(moveState.BaseY))
                moveState.Reset(curFootX, curFootY, activeRenderPixelSize);

            double dispFootX, dispFootY;
            if (!MascotCore.StepPlacementTransition(
                settings.TransitionStyle,
                targetLeft,
                targetTop,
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
                    if (IsLoaded) UpdateLayout();
                }
                else if (mascot != null)
                {
                    mascot.SetVisualScale(1.0);
                }

                double finalLeft = targetLeft - StagePadX - 5.5 * activeRenderPixelSize;
                double finalTop = targetTop - StagePadY - 9.0 * activeRenderPixelSize;
                if (Math.Abs(Left - finalLeft) > 0.05 || Math.Abs(Top - finalTop) > 0.05)
                {
                    Left = finalLeft;
                    Top = finalTop;
                    if (isBubbleOpen) UpdateBubblePopupPosition();
                    if (isHoverOpen) UpdateHoverPopupPosition();
                }
                UpdateLiveLyricsOverlay();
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
            double maxFootY = Math.Max(
                SystemParameters.WorkArea.Bottom,
                Math.Max(SystemParameters.PrimaryScreenHeight, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight));
            double minFootX = SystemParameters.VirtualScreenLeft + 5.5 * activeRenderPixelSize * 0.5;
            double maxFootX = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 5.5 * activeRenderPixelSize * 0.5;
            double clampedFootX = Math.Max(minFootX, Math.Min(maxFootX, dispFootX));
            double clampedFootY = Math.Min(maxFootY, Math.Max(SystemParameters.VirtualScreenTop + 4.0, dispFootY));
            Left = clampedFootX - StagePadX - 5.5 * activeRenderPixelSize;
            Top = clampedFootY - StagePadY - 9.0 * activeRenderPixelSize;
            if (isBubbleOpen) UpdateBubblePopupPosition();
            if (isHoverOpen) UpdateHoverPopupPosition();
            UpdateLiveLyricsOverlay();
        }

        void SnapToTarget()
        {
            tracker.TrackCliWindows = settings.CliPlacement != "off";
            tracker.CliPlacementMode = settings.CliPlacement;
            string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);
            tracker.TrackTaskbarItems = effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase) && !settings.HasCustomFreePos;
            if (tracker.TrackTaskbarItems) tracker.RefreshTaskbarSpansNow();
            tracker.Poll();
            bool hasTargetBox = tracker.IsCliInFront ? !tracker.WindowBoundsPx.IsEmpty : !tracker.ChatBoxBoundsPx.IsEmpty;
            wasOnChatScreen = !settings.PinAboveTaskbar && tracker.IsTargetVisible && !tracker.IsMinimized && hasTargetBox;
            if (!dragging) CommitEffectiveSizeNow();
            Point desired = ComputeDesiredPositionForPx(targetEffectivePixelSize);
            Left = desired.X;
            Top = desired.Y;
            double footX = desired.X + StagePadX + 5.5 * targetEffectivePixelSize;
            double footY = desired.Y + StagePadY + 9.0 * targetEffectivePixelSize;
            targetLeft = footX;
            targetTop = footY;
            moveState.Reset(footX, footY, activeRenderPixelSize);
            if (mascot != null)
            {
                mascot.SetTransitionScale(1.0, 1.0);
                mascot.SetVisualScale(1.0);
            }
            SyncVisibility();
        }

        public static Point PlaceAboveChatBox(Rect chatBoxDip, double spriteW, double spriteH, double padX, double padY)
        {
            // Keep both feet clear of Antigravity's rounded top-right composer corner (even at Small size).
            double rightInset = Math.Min(28.0, Math.Max(14.0, chatBoxDip.Width * 0.12));
            double visualRight = chatBoxDip.Right - rightInset;
            double visualBottom = chatBoxDip.Top + 1.0;
            return new Point(
                visualRight - spriteW - padX,
                visualBottom - spriteH - padY);
        }

        public static Point PlaceOnCliWindow(string cliPlacement, Rect winDip, Rect workArea, double spriteW, double spriteH, double padX, double padY)
        {
            string normalized = PetSettings.NormalizeCliPlacement(cliPlacement);
            double petW = spriteW + padX * 2;
            bool isLeft = normalized.EndsWith("-left", StringComparison.Ordinal);
            bool isCenter = normalized.EndsWith("-center", StringComparison.Ordinal);
            bool isTop = normalized.StartsWith("top-", StringComparison.Ordinal);

            double left = isLeft ? (winDip.Left + 22.0 - padX)
                : isCenter ? (winDip.Left + (winDip.Width - petW) * 0.5)
                : (winDip.Right - 22.0 - spriteW - padX);

            double visualBottom = isTop
                ? Math.Max(workArea.Top + spriteH + 6.0, winDip.Top + 2.0)
                : Math.Min(workArea.Bottom, winDip.Bottom - 20.0);

            return new Point(left, visualBottom - spriteH - padY);
        }

        public static Point PlaceInCorner(string corner, Rect workArea, double spriteW, double spriteH, double padX, double padY)
        {
            return PlaceInCorner(corner, workArea, workArea, spriteW, spriteH, padX, padY);
        }

        public static Point PlaceInCorner(string corner, Rect workArea, Rect screenBounds, double spriteW, double spriteH, double padX, double padY)
        {
            string normalized = PetSettings.NormalizeCorner(corner);
            double petW = spriteW + padX * 2;
            bool isTaskbar = normalized.StartsWith("taskbar-", StringComparison.Ordinal);

            double left;
            if (normalized.EndsWith("-left", StringComparison.Ordinal))
                left = workArea.Left + 8.0;
            else if (normalized.EndsWith("-center", StringComparison.Ordinal))
                left = workArea.Left + (workArea.Width - petW) * 0.5;
            else
                left = workArea.Right - petW - 8.0;

            double top;
            if (isTaskbar)
            {
                double bottomGap = screenBounds.Bottom - workArea.Bottom;
                double topGap = workArea.Top - screenBounds.Top;
                if (bottomGap >= 16.0)
                {
                    // Center vertically inside the bottom Windows taskbar strip
                    top = workArea.Bottom + (bottomGap - spriteH) * 0.5 - padY;
                }
                else if (topGap >= 16.0)
                {
                    top = screenBounds.Top + (topGap - spriteH) * 0.5 - padY;
                }
                else
                {
                    // Auto-hide taskbar fallback: sit neatly along the bottom taskbar band
                    double barH = Math.Max(spriteH + 8.0, 44.0);
                    top = screenBounds.Bottom - barH + (barH - spriteH) * 0.5 - padY;
                }
            }
            else if (normalized.StartsWith("bottom-", StringComparison.Ordinal))
            {
                // Above-taskbar corners/middle rest the mascot's feet flush on WorkArea.Bottom
                top = workArea.Bottom - spriteH - padY;
            }
            else
            {
                top = workArea.Top + 8.0;
            }

            return new Point(left, top);
        }

        public static double ResolveTaskbarVisualLeft(
            string corner,
            Rect workArea,
            TaskbarSpan[] occupiedDip,
            double spriteW,
            out TaskbarSpan chosenGap)
        {
            const double EdgePad = 8.0;
            const double ItemMargin = 8.0;
            double minStart = workArea.Left + EdgePad;
            double maxEnd = workArea.Right - EdgePad;
            if (maxEnd <= minStart + spriteW)
            {
                chosenGap = new TaskbarSpan(workArea.Left, workArea.Right);
                return workArea.Left + Math.Max(0, (workArea.Width - spriteW) * 0.5);
            }

            var merged = new List<TaskbarSpan>();
            if (occupiedDip != null && occupiedDip.Length > 0)
            {
                var expanded = new List<TaskbarSpan>(occupiedDip.Length);
                for (int i = 0; i < occupiedDip.Length; i++)
                {
                    double s = Math.Max(workArea.Left, occupiedDip[i].Start - ItemMargin);
                    double e = Math.Min(workArea.Right, occupiedDip[i].End + ItemMargin);
                    if (e > s + 1.0) expanded.Add(new TaskbarSpan(s, e));
                }
                expanded.Sort((a, b) => a.Start.CompareTo(b.Start));
                for (int i = 0; i < expanded.Count; i++)
                {
                    var cur = expanded[i];
                    if (merged.Count == 0 || cur.Start > merged[merged.Count - 1].End)
                        merged.Add(cur);
                    else
                        merged[merged.Count - 1] = new TaskbarSpan(
                            merged[merged.Count - 1].Start,
                            Math.Max(merged[merged.Count - 1].End, cur.End));
                }
            }

            var freeGaps = new List<TaskbarSpan>();
            double cursor = minStart;
            for (int i = 0; i < merged.Count; i++)
            {
                var occ = merged[i];
                if (occ.Start > cursor)
                {
                    double ge = Math.Min(occ.Start, maxEnd);
                    if (ge > cursor) freeGaps.Add(new TaskbarSpan(cursor, ge));
                }
                if (occ.End > cursor) cursor = occ.End;
                if (cursor >= maxEnd) break;
            }
            if (cursor < maxEnd)
                freeGaps.Add(new TaskbarSpan(cursor, maxEnd));

            var qualifying = new List<TaskbarSpan>();
            for (int i = 0; i < freeGaps.Count; i++)
            {
                if (freeGaps[i].End - freeGaps[i].Start >= spriteW)
                    qualifying.Add(freeGaps[i]);
            }

            string normalized = PetSettings.NormalizeCorner(corner);
            if (qualifying.Count == 0)
            {
                if (freeGaps.Count > 0)
                {
                    TaskbarSpan widest = freeGaps[0];
                    for (int i = 1; i < freeGaps.Count; i++)
                        if (freeGaps[i].End - freeGaps[i].Start > widest.End - widest.Start)
                            widest = freeGaps[i];
                    chosenGap = widest;
                    return widest.Start + Math.Max(0, (widest.End - widest.Start - spriteW) * 0.5);
                }
                chosenGap = new TaskbarSpan(minStart, maxEnd);
                if (normalized.EndsWith("-left", StringComparison.Ordinal)) return minStart;
                if (normalized.EndsWith("-right", StringComparison.Ordinal)) return maxEnd - spriteW;
                return workArea.Left + (workArea.Width - spriteW) * 0.5;
            }

            if (normalized.EndsWith("-left", StringComparison.Ordinal))
            {
                chosenGap = qualifying[0];
                return chosenGap.Start;
            }
            if (normalized.EndsWith("-right", StringComparison.Ordinal))
            {
                chosenGap = qualifying[qualifying.Count - 1];
                return chosenGap.End - spriteW;
            }

            double idealLeft = workArea.Left + (workArea.Width - spriteW) * 0.5;
            double bestLeft = qualifying[0].Start;
            TaskbarSpan bestGap = qualifying[0];
            double bestDist = double.MaxValue;
            for (int i = 0; i < qualifying.Count; i++)
            {
                var g = qualifying[i];
                double clamped = Math.Max(g.Start, Math.Min(g.End - spriteW, idealLeft));
                double dist = Math.Abs(clamped - idealLeft);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestLeft = clamped;
                    bestGap = g;
                }
            }
            chosenGap = bestGap;
            return bestLeft;
        }

        public static Point PlaceInTaskbar(
            string corner,
            Rect workArea,
            Rect screenBounds,
            TaskbarSpan[] occupiedDip,
            double spriteW,
            double spriteH,
            double padX,
            double padY,
            out TaskbarSpan chosenGap)
        {
            double visualLeft = ResolveTaskbarVisualLeft(corner, workArea, occupiedDip, spriteW, out chosenGap);
            Point vertical = PlaceInCorner(corner, workArea, screenBounds, spriteW, spriteH, padX, padY);
            return new Point(visualLeft - padX, vertical.Y);
        }

        public static Point ComputePopupScreenPos(
            double winLeft,
            double winTop,
            double padX,
            double padY,
            double spriteW,
            double spriteH,
            double popupW,
            double popupH,
            Rect workArea,
            bool centerHorizontal,
            bool dockTopEdge)
        {
            if (centerHorizontal)
            {
                double desiredX = winLeft + padX + spriteW * 0.5 - popupW * 0.5;
                double clampedX = Math.Max(workArea.Left + 4.0, Math.Min(workArea.Right - popupW - 4.0, desiredX));
                double posY = dockTopEdge
                    ? (winTop + padY + spriteH)
                    : (winTop + padY - popupH);
                if (posY < workArea.Top + 4.0 && !dockTopEdge)
                    posY = winTop + padY + spriteH;
                return new Point(clampedX, posY);
            }

            bool openOnRight = winLeft < workArea.Left + popupW + 24.0;
            double sideX = openOnRight
                ? (winLeft + padX + spriteW + 4.0)
                : Math.Max(workArea.Left + 4.0, winLeft + padX - popupW - 4.0);
            double sideY = Math.Max(workArea.Top + 4.0, Math.Min(workArea.Bottom - popupH - 4.0, winTop + padY * 0.35));
            return new Point(sideX, sideY);
        }

        public static Point ComputePinnedAwayPosition(
            string corner,
            bool pinAboveTaskbar,
            bool hasCustomFreePos,
            double freeX,
            double freeY,
            Rect workArea,
            Rect screenBounds,
            double spriteW,
            double spriteH,
            double padX,
            double padY)
        {
            if (hasCustomFreePos)
                return new Point(freeX, freeY);

            string effectiveCorner = PetSettings.ResolvePinnedCorner(corner, pinAboveTaskbar);
            return PlaceInCorner(effectiveCorner, workArea, screenBounds, spriteW, spriteH, padX, padY);
        }

        Point ComputeDesiredPosition()
        {
            return ComputeDesiredPositionForPx(targetEffectivePixelSize);
        }

        Point ComputeDesiredPositionForPx(double usePx)
        {
            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            Rect work = SystemParameters.WorkArea;
            Rect screen = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
            Rect targetScreen = !tracker.TargetMonitorBoundsPx.IsEmpty
                ? new Rect(
                    tracker.TargetMonitorBoundsPx.Left / dpiX,
                    tracker.TargetMonitorBoundsPx.Top / dpiY,
                    tracker.TargetMonitorBoundsPx.Width / dpiX,
                    tracker.TargetMonitorBoundsPx.Height / dpiY)
                : screen;
            bool targetFullscreen = !settings.PinAboveTaskbar && tracker.IsTargetVisible && !tracker.IsMinimized && tracker.IsTargetFullscreen;
            Rect activeBounds = targetFullscreen ? targetScreen : work;

            double spriteW = 11.0 * usePx;
            double spriteH = 9.0 * usePx;
            double petW = spriteW + StagePadX * 2;

            double petLeft, petTop;
            string effectiveCorner = PetSettings.ResolvePinnedCorner(settings.MinimizedCorner, settings.PinAboveTaskbar);

            // Perch above Antigravity chatbox OR on active agy CLI terminal window when visible (unless pinned above taskbar)
            if (!settings.PinAboveTaskbar && tracker.IsTargetVisible && !tracker.IsMinimized && tracker.IsCliInFront &&
                settings.CliPlacement != "off" && !tracker.WindowBoundsPx.IsEmpty)
            {
                Rect winDip = new Rect(
                    tracker.WindowBoundsPx.Left / dpiX,
                    tracker.WindowBoundsPx.Top / dpiY,
                    tracker.WindowBoundsPx.Width / dpiX,
                    tracker.WindowBoundsPx.Height / dpiY);
                Point p = PlaceOnCliWindow(settings.CliPlacement, winDip, activeBounds, spriteW, spriteH, StagePadX, StagePadY);
                petLeft = p.X;
                petTop = p.Y;
            }
            else if (!settings.PinAboveTaskbar && tracker.IsTargetVisible && !tracker.IsMinimized && !tracker.IsCliInFront && !tracker.ChatBoxBoundsPx.IsEmpty)
            {
                Rect boxDip = new Rect(
                    tracker.ChatBoxBoundsPx.Left / dpiX,
                    tracker.ChatBoxBoundsPx.Top / dpiY,
                    tracker.ChatBoxBoundsPx.Width / dpiX,
                    tracker.ChatBoxBoundsPx.Height / dpiY);
                Point p = PlaceAboveChatBox(boxDip, spriteW, spriteH, StagePadX, StagePadY);
                petLeft = p.X;
                petTop = p.Y;
            }
            else
            {
                if (!settings.HasCustomFreePos && effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase))
                {
                    double primaryDpiX, primaryDpiY;
                    GetPrimaryDpiScale(out primaryDpiX, out primaryDpiY);
                    TaskbarSpan gap;
                    Point tbPt = PlaceInTaskbar(
                        effectiveCorner,
                        work,
                        screen,
                        tracker.GetTaskbarOccupiedSpansDip(primaryDpiX),
                        spriteW,
                        spriteH,
                        StagePadX,
                        StagePadY,
                        out gap);
                    petLeft = tbPt.X;
                    petTop = tbPt.Y;
                }
                else
                {
                    Point awayPt = ComputePinnedAwayPosition(
                        settings.MinimizedCorner,
                        settings.PinAboveTaskbar,
                        settings.HasCustomFreePos,
                        settings.FreeX,
                        settings.FreeY,
                        work,
                        screen,
                        spriteW,
                        spriteH,
                        StagePadX,
                        StagePadY);
                    petLeft = awayPt.X;
                    petTop = awayPt.Y;
                }
            }

            bool pinnedAway = !tracker.IsTargetVisible || settings.PinAboveTaskbar;
            bool allowTaskbarBand = pinnedAway && (settings.HasCustomFreePos ||
                effectiveCorner.StartsWith("taskbar-", StringComparison.OrdinalIgnoreCase));
            Rect clampArea = targetFullscreen ? targetScreen : work;
            double maxBottom = targetFullscreen ? targetScreen.Bottom : (allowTaskbarBand ? Math.Max(work.Bottom, screen.Bottom) : work.Bottom);
            double minTop = targetFullscreen ? targetScreen.Top : (allowTaskbarBand ? Math.Min(work.Top, screen.Top) : work.Top);

            double minLeftBound = allowTaskbarBand && !settings.HasCustomFreePos ? (clampArea.Left - StagePadX) : (clampArea.Left - StagePadX * 0.5);
            double maxLeftBound = allowTaskbarBand && !settings.HasCustomFreePos ? (clampArea.Right - spriteW - StagePadX) : (clampArea.Right - petW + StagePadX * 0.5);
            petLeft = Math.Max(minLeftBound, Math.Min(maxLeftBound, petLeft));
            petTop = Math.Max(minTop - StagePadY * 0.4, Math.Min(maxBottom - spriteH - StagePadY, petTop));
            return new Point(petLeft, petTop);
        }

        // ---- Hover Card Window (active outside Antigravity; exact screen coordinates centered above mascot) ----

        void CloseHoverWindow()
        {
            isHoverOpen = false;
            if (hoverWindow != null && hoverWindow.IsVisible)
                hoverWindow.Hide();
        }

        void UpdateHoverPopupPosition()
        {
            Rect work = SystemParameters.WorkArea;
            double spriteW = 11.0 * ActivePixelSize;
            double spriteH = 9.0 * ActivePixelSize;
            double padX = StagePadX;
            double padY = StagePadY;
            if (mascot != null && mascot.IsLoaded)
            {
                try
                {
                    Point mascotCenterInWin = mascot.TransformToAncestor(this).Transform(new Point(mascot.Width * 0.5, 0));
                    padX = mascotCenterInWin.X - spriteW * 0.5;
                    padY = mascotCenterInWin.Y;
                }
                catch { }
            }

            hoverCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double popupW = hoverWindow.ActualWidth > 10
                ? hoverWindow.ActualWidth
                : Math.Max(CardWidth + 12.0, hoverCard.DesiredSize.Width);
            double popupH = hoverWindow.ActualHeight > 10
                ? hoverWindow.ActualHeight
                : Math.Max(70.0, hoverCard.DesiredSize.Height);

            double barTop, barHeight;
            bool inTaskbar = IsInTaskbarMode(out barTop, out barHeight);
            bool nearBottom = (Top + padY + spriteH) > (work.Bottom - 70.0);
            bool dockTopEdge = inTaskbar && barTop < work.Top;

            Point pt = ComputePopupScreenPos(
                Left, Top, padX, padY, spriteW, spriteH, popupW, popupH,
                work, inTaskbar || nearBottom, dockTopEdge);
            hoverWindow.Left = pt.X;
            hoverWindow.Top = pt.Y;
        }

        void ShowCard()
        {
            hoverLeaveTimer.Stop();
            CloseProgressBubble();
            HideLyricsOverlay();
            if (!settings.ShowHoverCard || dragging || IsAnyMenuActive || tracker.IsInFront || Visibility != Visibility.Visible) return;
            RenderHoverContent();

            if (!isHoverOpen)
            {
                hoverCard.Opacity = 0;
                cardScale.ScaleX = 0.96;
                cardScale.ScaleY = 0.96;
                cardSlide.Y = 4.0;
                isHoverOpen = true;
                UpdateHoverPopupPosition();
                hoverWindow.Show();
                hoverWindow.Topmost = false;
                hoverWindow.Topmost = true;
            }
            UpdateHoverPopupPosition();

            var quartOut = new QuarticEase { EasingMode = EasingMode.EaseOut };
            hoverCard.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(160)) { EasingFunction = quartOut });
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = quartOut });
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = quartOut });
            cardSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = quartOut });
        }

        void ScheduleHideCard()
        {
            hoverLeaveTimer.Stop();
            hoverLeaveTimer.Start();
        }

        void HideCard()
        {
            if (!isHoverOpen) return;
            var easeIn = new QuadraticEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(130)) { EasingFunction = easeIn };
            fade.Completed += (s, e) =>
            {
                if (!stage.IsMouseOver && !hoverCard.IsMouseOver)
                    CloseHoverWindow();
            };
            hoverCard.BeginAnimation(OpacityProperty, fade);
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(130)) { EasingFunction = easeIn });
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(130)) { EasingFunction = easeIn });
            cardSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(4.0, TimeSpan.FromMilliseconds(130)) { EasingFunction = easeIn });
        }

        // ---- Poke Easter Egg + Free Dragging ----

        void OnPetMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;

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
            GetCursorPos(out dragStartCursor);
            dragStartLeft = Left;
            dragStartTop = Top;

            stage.CaptureMouse();
            e.Handled = true;
        }

        void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (!mouseDown || settings.LockPosition) return;
            POINT cur;
            GetCursorPos(out cur);
            double dxPx = cur.X - dragStartCursor.X;
            double dyPx = cur.Y - dragStartCursor.Y;

            if (!dragging)
            {
                if (Math.Abs(dxPx) < DragThresholdPx && Math.Abs(dyPx) < DragThresholdPx) return;
                dragging = true;
                if (mascot != null) mascot.CancelHurt();
                CloseHoverWindow();
            }

            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            Left = dragStartLeft + dxPx / dpiX;
            Top = dragStartTop + dyPx / dpiY;
            double fx = Left + StagePadX + 5.5 * activeRenderPixelSize;
            double fy = Top + StagePadY + 9.0 * activeRenderPixelSize;
            targetLeft = fx;
            targetTop = fy;
            moveState.Reset(fx, fy, ActivePixelSize);
            if (mascot != null) mascot.SetTransitionScale(1.0, 1.0);
        }

        void OnPetMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!mouseDown) return;
            mouseDown = false;
            stage.ReleaseMouseCapture();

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
            double fx = Left + StagePadX + 5.5 * activeRenderPixelSize;
            double fy = Top + StagePadY + 9.0 * activeRenderPixelSize;
            targetLeft = fx;
            targetTop = fy;
            if (mascot != null) mascot.SetTransitionScale(1.0, 1.0);

            if (tracker.IsTargetVisible && !settings.PinAboveTaskbar)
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
                    Left = fx - StagePadX - 5.5 * activeRenderPixelSize;
                    Top = fy - StagePadY - 9.0 * activeRenderPixelSize;
                }
                else if (mascot != null)
                {
                    mascot.SetVisualScale(1.0);
                }
                moveState.Reset(fx, fy, activeRenderPixelSize);
                settings.FreeX = Left;
                settings.FreeY = Top;
                settings.Save();
            }
        }

        // ---- Right-Click Context Menu ----

        static readonly Dictionary<string, BitmapSource> CachedSkinThumbs =
            new Dictionary<string, BitmapSource>(StringComparer.Ordinal);
        static string lastThemedMenuSkin;

        static BitmapSource GetCachedSkinThumb(string skin)
        {
            string norm = Mascot.NormalizeSkin(skin);
            BitmapSource cached;
            if (CachedSkinThumbs.TryGetValue(norm, out cached)) return cached;

            int w, h;
            byte[] px = MascotCore.RenderSkinThumbnailBgra(norm, out w, out h);
            var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
            wb.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
            wb.Freeze();
            CachedSkinThumbs[norm] = wb;
            return wb;
        }

        MenuItem BuildQuickSkinSwitcherItem(string activeSkin, string activeTheme)
        {
            var theme = GetTheme(activeTheme);
            bool isLightTheme = activeTheme == Mascot.LightSkin;

            var cardPanel = new StackPanel();
            var headerDock = new DockPanel { Margin = new Thickness(2, 0, 2, 8) };
            var moodPill = new Border
            {
                Background = theme.PillHover,
                BorderBrush = theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(7, 2.5, 8, 2.5),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var pillRow = new StackPanel { Orientation = Orientation.Horizontal };
            pillRow.Children.Add(new Ellipse
            {
                Width = 5.5,
                Height = 5.5,
                Fill = DotBrushForMood(lastAppliedMood, activeSkin),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            pillRow.Children.Add(new TextBlock
            {
                Text = L.MoodName(lastAppliedMood),
                Foreground = theme.InkSecondary,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                FontFamily = UiFont,
                VerticalAlignment = VerticalAlignment.Center,
            });
            moodPill.Child = pillRow;
            DockPanel.SetDock(moodPill, Dock.Right);
            headerDock.Children.Add(moodPill);

            headerDock.Children.Add(new TextBlock
            {
                Text = "AgyPet",
                Foreground = theme.InkPrimary,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                FontFamily = UiFont,
                VerticalAlignment = VerticalAlignment.Center,
            });
            cardPanel.Children.Add(headerDock);

            var skinGrid = new UniformGrid { Columns = 4 };
            var skins = new[]
            {
                new { Id = Mascot.ClassicSkin, Label = "Classic" },
                new { Id = Mascot.DarkSkin, Label = "Dark" },
                new { Id = Mascot.LightSkin, Label = "Light" },
                new { Id = Mascot.GeminiSkin, Label = "Gemini" },
            };

            foreach (var sk in skins)
            {
                string skinId = sk.Id;
                bool isSelected = activeSkin == skinId;
                Brush normalBg = isLightTheme
                    ? FrozenArgb(0x10, 0x20, 0x21, 0x24)
                    : FrozenRgb(0x13, 0x16, 0x1F);
                Brush hoverBg = isLightTheme
                    ? FrozenArgb(0x1C, 0x20, 0x21, 0x24)
                    : FrozenRgb(0x1D, 0x22, 0x30);
                Brush selectedBg = isSelected
                    ? FrozenArgb(0x28, 0x31, 0x86, 0xFF)
                    : normalBg;
                Brush idleBorder = isSelected
                    ? FrozenRgb(0x31, 0x86, 0xFF)
                    : theme.BorderSubtle;

                var previewImg = new Image
                {
                    Source = GetCachedSkinThumb(skinId),
                    Width = 24,
                    Height = 22,
                    Stretch = Stretch.Uniform,
                    SnapsToDevicePixels = true,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                RenderOptions.SetBitmapScalingMode(previewImg, BitmapScalingMode.NearestNeighbor);

                var plateBg = skinId == Mascot.LightSkin
                    ? FrozenRgb(0x18, 0x1C, 0x26)
                    : Brushes.Transparent;
                var previewWrap = new Border
                {
                    Width = 30,
                    Height = 26,
                    CornerRadius = new CornerRadius(7),
                    Background = plateBg,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 1, 0, 3),
                    Child = previewImg,
                };

                var labelTb = new TextBlock
                {
                    Text = sk.Label,
                    Foreground = isSelected ? theme.InkPrimary : theme.InkSecondary,
                    FontSize = 9.8,
                    FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold,
                    FontFamily = UiFont,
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
                    Cursor = Cursors.Hand,
                    SnapsToDevicePixels = true,
                    Child = tileStack,
                };
                AutomationProperties.SetName(tile, sk.Label + " skin");
                tile.MouseEnter += (s, e) =>
                {
                    if (!isSelected)
                    {
                        tile.Background = hoverBg;
                        tile.BorderBrush = theme.BorderStrong;
                    }
                };
                tile.MouseLeave += (s, e) =>
                {
                    if (!isSelected)
                    {
                        tile.Background = normalBg;
                        tile.BorderBrush = idleBorder;
                    }
                };
                tile.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    ApplySkin(skinId);
                    ApplyWebsiteMenuTheme(contextMenu, ResolveEffectivePopupTheme());
                    PopulateContextMenu();
                };
                skinGrid.Children.Add(tile);
            }
            cardPanel.Children.Add(skinGrid);

            var headerCard = new Border
            {
                MinWidth = 236,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = isLightTheme ? FrozenArgb(0x0A, 0x20, 0x21, 0x24) : FrozenRgb(0x0D, 0x0F, 0x16),
                BorderBrush = theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(7, 8, 7, 8),
                Margin = new Thickness(0, 2, 0, 2),
                Child = cardPanel,
            };

            var tpl = new ControlTemplate(typeof(MenuItem));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            tpl.VisualTree = presenter;

            return new MenuItem
            {
                Header = headerCard,
                StaysOpenOnClick = true,
                Template = tpl,
                Focusable = false,
            };
        }

        void PopulateContextMenu()
        {
            contextMenu.Items.Clear();

            string activeSkin = ResolveEffectiveSkin();
            string activeTheme = ResolveEffectivePopupTheme();

            // Quick mini-website header card with live mood badge + 4 square skin buttons
            contextMenu.Items.Add(BuildQuickSkinSwitcherItem(activeSkin, activeTheme));
            contextMenu.Items.Add(new Separator());

            // 1. Appearance (Menu/Popup Theme, Auto-Gemini, Size, Headphones)
            var appearanceMenu = new MenuItem { Header = L.T("menu.group.appearance") };
            var popupThemeMenu = new MenuItem { Header = L.T("menu.popup_theme") };
            string curPopupTheme = PetSettings.NormalizePopupTheme(settings.PopupTheme);
            bool addedThemeSep = false;
            foreach (var opt in PetSettings.PopupThemeOptions)
            {
                if (!addedThemeSep && opt.Id != "auto")
                {
                    popupThemeMenu.Items.Add(new Separator());
                    addedThemeSep = true;
                }
                string id = opt.Id;
                popupThemeMenu.Items.Add(RadioItem(popupThemeMenu, L.PopupThemeLabel(id), curPopupTheme == id, () => SetPopupTheme(id)));
            }
            appearanceMenu.Items.Add(popupThemeMenu);
            appearanceMenu.Items.Add(CheckItem(L.T("menu.auto_gemini"), settings.AutoGeminiSkin, () => SetAutoGeminiSkin(!settings.AutoGeminiSkin)));
            appearanceMenu.Items.Add(new Separator());
            appearanceMenu.Items.Add(BuildSizeSliderItem(appearanceMenu));
            appearanceMenu.Items.Add(ActionItem(L.T("menu.size.reset"), () => ApplyPixelSize(PetSettings.DefaultPixelSize, true)));
            appearanceMenu.Items.Add(new Separator());
            appearanceMenu.Items.Add(CheckItem(L.T("menu.headphones"), settings.Headphones, () => SetHeadphones(!settings.Headphones)));
            appearanceMenu.Items.Add(CheckItem(L.T("menu.live_lyrics"), settings.LiveLyrics, () => SetLiveLyrics(!settings.LiveLyrics)));
            appearanceMenu.Items.Add(new MenuItem { Header = GetLyricsStatusSummary(), IsEnabled = false });
            appearanceMenu.Items.Add(ActionItem(L.T("menu.lyrics_folder"), OpenLyricsFolder));
            appearanceMenu.Items.Add(ActionItem(L.T("menu.lyrics_reload"), ReloadLyricPacks));
            appearanceMenu.Items.Add(CheckItem(L.T("menu.new_years_cap"), settings.NewYearsCap, () => SetNewYearsCap(!settings.NewYearsCap)));
            appearanceMenu.Items.Add(CheckItem(L.T("menu.idle_snow"), settings.IdleSnow, () => SetIdleSnow(!settings.IdleSnow)));
            appearanceMenu.Items.Add(CheckItem(L.T("menu.dark_eyes"), settings.DarkEyes, () => SetDarkEyes(!settings.DarkEyes)));
            contextMenu.Items.Add(appearanceMenu);

            // 2. Placement & Motion
            var placementMenu = new MenuItem { Header = L.T("menu.group.placement") };
            var cornerMenu = new MenuItem { Header = L.T("menu.location") };
            bool insertedSep = false;
            foreach (var opt in PetSettings.AwayLocations)
            {
                if (!insertedSep && opt.Id.StartsWith("taskbar-", StringComparison.Ordinal))
                {
                    cornerMenu.Items.Add(new Separator());
                    insertedSep = true;
                }
                string value = opt.Id;
                cornerMenu.Items.Add(RadioItem(cornerMenu, L.AwayLocationLabel(value, false), !settings.HasCustomFreePos && settings.MinimizedCorner == value, () => SetMinimizedCorner(value)));
            }
            placementMenu.Items.Add(cornerMenu);

            var cliMenu = new MenuItem { Header = L.T("menu.cli_location") };
            foreach (var opt in PetSettings.CliLocations)
            {
                string value = opt.Id;
                cliMenu.Items.Add(RadioItem(cliMenu, L.CliLocationLabel(value, false), settings.CliPlacement == value, () => SetCliPlacement(value)));
            }
            placementMenu.Items.Add(cliMenu);

            var transMenu = new MenuItem { Header = L.T("menu.transition") };
            foreach (var opt in PetSettings.TransitionOptions)
            {
                string val = opt.Id;
                transMenu.Items.Add(RadioItem(transMenu, L.TransitionLabel(val), settings.TransitionStyle == val, () => SetTransitionStyle(val)));
            }
            placementMenu.Items.Add(transMenu);
            placementMenu.Items.Add(new Separator());
            placementMenu.Items.Add(CheckItem(L.T("menu.pin_taskbar"), settings.PinAboveTaskbar, () => SetPinAboveTaskbar(!settings.PinAboveTaskbar)));
            placementMenu.Items.Add(CheckItem(L.T("menu.lock_pos"), settings.LockPosition, () => SetLockPosition(!settings.LockPosition)));
            placementMenu.Items.Add(ActionItem(settings.PinAboveTaskbar ? L.T("menu.reset_pinned") : L.T("menu.snap_chatbox"), ResetPosition));
            contextMenu.Items.Add(placementMenu);

            // 3. Behavior & Display
            var behaviorMenu = new MenuItem { Header = L.T("menu.group.behavior") };
            var autoHideMenu = new MenuItem { Header = L.T("menu.autohide") };
            autoHideMenu.Items.Add(CheckItem(L.T("menu.autohide.inactive"), settings.HideWhenInactive, () => SetHideWhenInactive(!settings.HideWhenInactive)));
            autoHideMenu.Items.Add(CheckItem(L.T("menu.autohide.minimized"), settings.HideWhenMinimized, () => SetHideWhenMinimized(!settings.HideWhenMinimized)));
            autoHideMenu.Items.Add(CheckItem(L.T("menu.autohide.fullscreen"), settings.HideInFullscreen, () => SetHideInFullscreen(!settings.HideInFullscreen)));
            behaviorMenu.Items.Add(autoHideMenu);
            behaviorMenu.Items.Add(new Separator());
            behaviorMenu.Items.Add(CheckItem(L.T("menu.hover_card"), settings.ShowHoverCard, () =>
            {
                settings.ShowHoverCard = !settings.ShowHoverCard;
                settings.Save();
                if (!settings.ShowHoverCard) CloseHoverWindow();
            }));
            behaviorMenu.Items.Add(CheckItem(L.T("menu.progress_bubble"), settings.ShowProgressBubble, () => SetShowProgressBubble(!settings.ShowProgressBubble)));
            contextMenu.Items.Add(behaviorMenu);

            // 4. Preview Mood
            var previewSub = new MenuItem { Header = L.T("menu.preview") };
            previewSub.Items.Add(RadioItem(previewSub, L.T("menu.preview.live"), !previewMode, () => SetPreviewMood(null)));
            previewSub.Items.Add(new Separator());
            foreach (MascotMood m in Enum.GetValues(typeof(MascotMood)))
            {
                var captured = m;
                previewSub.Items.Add(RadioItem(previewSub, L.MoodName(captured), previewMode && previewMood == captured, () => SetPreviewMood(captured)));
            }
            contextMenu.Items.Add(previewSub);

            // 5. Preferences & Updates
            var systemMenu = new MenuItem { Header = L.T("menu.group.system") };
            var langMenu = new MenuItem { Header = L.T("menu.language") };
            foreach (var opt in L.LanguageOptions)
            {
                string code = opt.Id;
                langMenu.Items.Add(RadioItem(langMenu, L.LanguageOptionLabel(code), settings.Language == code, () => SetLanguage(code)));
            }
            systemMenu.Items.Add(langMenu);
            systemMenu.Items.Add(new Separator());
            systemMenu.Items.Add(CheckItem(L.T("menu.startup.win"), settings.StartWithWindows, () =>
            {
                settings.StartWithWindows = !settings.StartWithWindows;
                settings.Save();
                PetSettings.ApplyStartup(settings.StartWithWindows, Process.GetCurrentProcess().MainModule.FileName);
            }));
            systemMenu.Items.Add(CheckItem(L.T("menu.autoupdate"), settings.AutoUpdate, () =>
            {
                SetAutoUpdate(!settings.AutoUpdate);
            }));
            if (updater != null)
            {
                string updLabel = updater.UpdateReady
                    ? L.F("menu.install_update", updater.ReadyTag)
                    : L.F("menu.check_updates.status", updater.Status);
                systemMenu.Items.Add(ActionItem(updLabel, () => updater.CheckNow()));
            }
            contextMenu.Items.Add(systemMenu);

            contextMenu.Items.Add(new Separator());
            contextMenu.Items.Add(ActionItem(L.T("menu.walkthrough"), OpenOnboardingWalkthrough));
            contextMenu.Items.Add(ActionItem(L.T("menu.feedback"), () => FeedbackWindow.ShowDialogOnce(ResolveEffectivePopupTheme(), settings.Size)));

            var creditsMenu = new MenuItem { Header = L.T("menu.credits") };
            creditsMenu.Items.Add(ActionItem(L.T("menu.credits.author"), () => OpenUrl("https://yassinr.me")));
            creditsMenu.Items.Add(ActionItem(L.T("menu.credits.github"), () => OpenUrl("https://github.com/yvs1n/agypet")));
            creditsMenu.Items.Add(ActionItem(L.T("menu.credits.agy"), () => OpenUrl("https://antigravity.google")));
            contextMenu.Items.Add(creditsMenu);

            contextMenu.Items.Add(new Separator());
            contextMenu.Items.Add(ActionItem(L.T("menu.restart"), Program.RestartApplication));
            contextMenu.Items.Add(ActionItem(L.T("menu.quit"), () => Application.Current.Shutdown()));
        }

        public static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        static Brush FrozenRgb(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        static Brush FrozenArgb(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        static void ApplyWebsiteMenuTheme(ContextMenu menu, string skin = MascotCore.ClassicSkin)
        {
            string normSkin = Mascot.NormalizeSkin(skin);
            if (string.Equals(lastThemedMenuSkin, normSkin, StringComparison.Ordinal) && menu.Style != null)
                return;
            lastThemedMenuSkin = normSkin;

            var theme = GetTheme(normSkin);

            var cmTpl = new ControlTemplate(typeof(ContextMenu));
            var cmBorder = new FrameworkElementFactory(typeof(Border));
            cmBorder.SetValue(Border.BackgroundProperty, theme.PopoverBg);
            cmBorder.SetValue(Border.BorderBrushProperty, theme.BorderStrong);
            cmBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cmBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
            cmBorder.SetValue(Border.PaddingProperty, new Thickness(6, 0, 6, 6));
            cmBorder.SetValue(Border.SnapsToDevicePixelsProperty, true);
            var cmStack = new FrameworkElementFactory(typeof(StackPanel));
            var cmStripe = new FrameworkElementFactory(typeof(Border));
            cmStripe.SetValue(FrameworkElement.HeightProperty, 3.0);
            cmStripe.SetValue(Border.BackgroundProperty, theme.ProgressFill);
            cmStripe.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5));
            cmStripe.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 8, 6, 6));
            var cmItems = new FrameworkElementFactory(typeof(ItemsPresenter));
            cmItems.SetValue(KeyboardNavigation.DirectionalNavigationProperty, KeyboardNavigationMode.Cycle);
            cmStack.AppendChild(cmStripe);
            cmStack.AppendChild(cmItems);
            cmBorder.AppendChild(cmStack);
            cmTpl.VisualTree = cmBorder;

            var cmStyle = new Style(typeof(ContextMenu));
            cmStyle.Setters.Add(new Setter(Control.TemplateProperty, cmTpl));
            cmStyle.Setters.Add(new Setter(ContextMenu.HasDropShadowProperty, false));
            cmStyle.Setters.Add(new Setter(Control.ForegroundProperty, theme.InkPrimary));
            cmStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFont));
            cmStyle.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            menu.Style = cmStyle;

            var miTpl = new ControlTemplate(typeof(MenuItem));
            var root = new FrameworkElementFactory(typeof(Grid));

            var pill = new FrameworkElementFactory(typeof(Border), "RowBg");
            pill.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            pill.SetValue(Border.PaddingProperty, new Thickness(9, 6, 10, 6));
            pill.SetValue(Border.MarginProperty, new Thickness(0, 1, 0, 1));
            pill.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            pill.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            pill.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            pill.SetValue(Border.SnapsToDevicePixelsProperty, true);

            var rowGrid = new FrameworkElementFactory(typeof(Grid));
            var col0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col0.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col1.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            rowGrid.AppendChild(col0);
            rowGrid.AppendChild(col1);

            var header = new FrameworkElementFactory(typeof(ContentPresenter));
            header.SetValue(Grid.ColumnProperty, 0);
            header.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            header.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            header.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var toggleTrack = new FrameworkElementFactory(typeof(Border), "ToggleTrack");
            toggleTrack.SetValue(Grid.ColumnProperty, 1);
            toggleTrack.SetValue(FrameworkElement.WidthProperty, 28.0);
            toggleTrack.SetValue(FrameworkElement.HeightProperty, 16.0);
            toggleTrack.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            toggleTrack.SetValue(Border.BackgroundProperty, theme.PillHover);
            toggleTrack.SetValue(Border.BorderBrushProperty, theme.BorderStrong);
            toggleTrack.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            toggleTrack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            toggleTrack.SetValue(FrameworkElement.MarginProperty, new Thickness(14, 0, 0, 0));
            toggleTrack.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

            var toggleKnob = new FrameworkElementFactory(typeof(Border), "ToggleKnob");
            toggleKnob.SetValue(FrameworkElement.WidthProperty, 10.0);
            toggleKnob.SetValue(FrameworkElement.HeightProperty, 10.0);
            toggleKnob.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            toggleKnob.SetValue(Border.BackgroundProperty, theme.InkMuted);
            toggleKnob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            toggleKnob.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            toggleKnob.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0, 2, 0));
            toggleTrack.AppendChild(toggleKnob);

            var arrow = new FrameworkElementFactory(typeof(TextBlock), "SubArrow");
            arrow.SetValue(Grid.ColumnProperty, 1);
            arrow.SetValue(TextBlock.TextProperty, "›");
            arrow.SetValue(TextBlock.FontSizeProperty, 14.0);
            arrow.SetValue(TextBlock.ForegroundProperty, theme.InkMuted);
            arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(FrameworkElement.MarginProperty, new Thickness(12, -1, 0, 0));
            arrow.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

            rowGrid.AppendChild(header);
            rowGrid.AppendChild(toggleTrack);
            rowGrid.AppendChild(arrow);
            pill.AppendChild(rowGrid);
            root.AppendChild(pill);

            var subPopup = new FrameworkElementFactory(typeof(Popup), "PART_Popup");
            subPopup.SetValue(Popup.AllowsTransparencyProperty, true);
            subPopup.SetValue(Popup.PlacementProperty, PlacementMode.Right);
            subPopup.SetValue(Popup.HorizontalOffsetProperty, 2.0);
            subPopup.SetValue(Popup.VerticalOffsetProperty, -5.0);
            subPopup.SetValue(Popup.FocusableProperty, false);
            subPopup.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Fade);
            subPopup.SetBinding(Popup.IsOpenProperty, new System.Windows.Data.Binding("IsSubmenuOpen")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });

            var subBorder = new FrameworkElementFactory(typeof(Border));
            subBorder.SetValue(Border.BackgroundProperty, theme.PopoverBg);
            subBorder.SetValue(Border.BorderBrushProperty, theme.BorderStrong);
            subBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            subBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
            subBorder.SetValue(Border.PaddingProperty, new Thickness(6));
            subBorder.SetValue(Border.SnapsToDevicePixelsProperty, true);

            var subScroll = new FrameworkElementFactory(typeof(ScrollViewer));
            subScroll.SetValue(FrameworkElement.MaxHeightProperty, 420.0);
            subScroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            subScroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            var subItems = new FrameworkElementFactory(typeof(ItemsPresenter));
            subItems.SetValue(KeyboardNavigation.DirectionalNavigationProperty, KeyboardNavigationMode.Cycle);
            subScroll.AppendChild(subItems);
            subBorder.AppendChild(subScroll);
            subPopup.AppendChild(subBorder);
            root.AppendChild(subPopup);

            miTpl.VisualTree = root;

            var trHi = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            trHi.Setters.Add(new Setter(Border.BackgroundProperty, theme.PillHover, "RowBg"));
            trHi.Setters.Add(new Setter(Border.BorderBrushProperty, theme.BorderSubtle, "RowBg"));
            miTpl.Triggers.Add(trHi);

            var trChkable = new Trigger { Property = MenuItem.IsCheckableProperty, Value = true };
            trChkable.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "ToggleTrack"));
            miTpl.Triggers.Add(trChkable);

            var trChk = new Trigger { Property = MenuItem.IsCheckedProperty, Value = true };
            trChk.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "ToggleTrack"));
            trChk.Setters.Add(new Setter(Border.BackgroundProperty, FrozenRgb(0x31, 0x86, 0xFF), "ToggleTrack"));
            trChk.Setters.Add(new Setter(Border.BorderBrushProperty, FrozenRgb(0x31, 0x86, 0xFF), "ToggleTrack"));
            trChk.Setters.Add(new Setter(Border.BackgroundProperty, FrozenRgb(0xFF, 0xFF, 0xFF), "ToggleKnob"));
            trChk.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "ToggleKnob"));
            miTpl.Triggers.Add(trChk);

            var trSub = new Trigger { Property = MenuItem.HasItemsProperty, Value = true };
            trSub.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "SubArrow"));
            miTpl.Triggers.Add(trSub);

            var miStyle = new Style(typeof(MenuItem));
            miStyle.Setters.Add(new Setter(Control.TemplateProperty, miTpl));
            miStyle.Setters.Add(new Setter(Control.ForegroundProperty, theme.InkPrimary));
            miStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFont));
            miStyle.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            miStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Medium));

            var sepTpl = new ControlTemplate(typeof(Separator));
            var sepLine = new FrameworkElementFactory(typeof(Border));
            sepLine.SetValue(FrameworkElement.HeightProperty, 1.0);
            sepLine.SetValue(Border.BackgroundProperty, theme.BorderSubtle);
            sepLine.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 5, 4, 5));
            sepTpl.VisualTree = sepLine;
            var sepStyle = new Style(typeof(Separator));
            sepStyle.Setters.Add(new Setter(Control.TemplateProperty, sepTpl));

            menu.Resources[typeof(MenuItem)] = miStyle;
            menu.Resources[typeof(Separator)] = sepStyle;
            menu.Resources[MenuItem.SeparatorStyleKey] = sepStyle;
        }

        MenuItem BuildSizeSliderItem(MenuItem parentMenu)
        {
            string activeSkin = ResolveEffectivePopupTheme();
            var theme = GetTheme(activeSkin);
            var valueText = new TextBlock
            {
                Text = PetSettings.FormatSizeLabel(settings.PixelSize),
                Foreground = theme.Accent,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = UiFont,
                HorizontalAlignment = HorizontalAlignment.Right,
            };

            var labelText = new TextBlock
            {
                Text = "Size",
                Foreground = theme.InkSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = UiFont,
            };

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            DockPanel.SetDock(valueText, Dock.Right);
            hdr.Children.Add(valueText);
            hdr.Children.Add(labelText);

            var slider = new Slider
            {
                Minimum = PetSettings.MinPixelSize,
                Maximum = PetSettings.MaxPixelSize,
                Value = settings.PixelSize,
                TickFrequency = 0.1,
                SmallChange = 0.1,
                LargeChange = 0.4,
                IsSnapToTickEnabled = true,
                IsMoveToPointEnabled = true,
                Width = 186,
                FocusVisualStyle = null,
                Template = CreateWebsiteSliderTemplate(activeSkin),
            };

            slider.ValueChanged += (s, e) =>
            {
                double next = PetSettings.ClampPixelSize(e.NewValue);
                valueText.Text = PetSettings.FormatSizeLabel(next);
                ApplyPixelSize(next, save: false);
            };
            slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, e) => settings.Save()));
            slider.PreviewMouseLeftButtonUp += (s, e) => settings.Save();
            slider.PreviewKeyUp += (s, e) => settings.Save();

            var panel = new StackPanel
            {
                Margin = new Thickness(8, 6, 8, 6),
                Width = 186,
            };
            panel.Children.Add(hdr);
            panel.Children.Add(slider);

            var tpl = new ControlTemplate(typeof(MenuItem));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            tpl.VisualTree = presenter;

            var hostItem = new MenuItem
            {
                Header = panel,
                StaysOpenOnClick = true,
                Template = tpl,
                Focusable = false,
            };
            return hostItem;
        }

        internal static ControlTemplate CreateWebsiteSliderTemplate(string skin = MascotCore.ClassicSkin)
        {
            var theme = GetTheme(skin);
            string track = theme.SliderTrackColor.ToString();
            string fill = theme.SliderFillColor.ToString();
            string thumbFill = theme.SliderThumbFill.ToString();
            string thumbStroke = theme.SliderThumbStroke.ToString();
            string xaml = string.Format(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='{{x:Type Slider}}'>
  <Grid Height='20' SnapsToDevicePixels='True'>
    <Border Height='4' CornerRadius='2' VerticalAlignment='Center' Background='{0}'/>
    <Track x:Name='PART_Track' VerticalAlignment='Center'>
      <Track.DecreaseRepeatButton>
        <RepeatButton Command='{{x:Static Slider.DecreaseLarge}}' Focusable='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='{{x:Type RepeatButton}}'>
              <Border Height='4' CornerRadius='2' Background='{1}'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton>
        <RepeatButton Command='{{x:Static Slider.IncreaseLarge}}' Focusable='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='{{x:Type RepeatButton}}'>
              <Border Height='14' Background='Transparent'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.IncreaseRepeatButton>
      <Track.Thumb>
        <Thumb Focusable='False' Cursor='Hand'>
          <Thumb.Template>
            <ControlTemplate TargetType='{{x:Type Thumb}}'>
              <Ellipse Width='14' Height='14' Fill='{2}' Stroke='{3}' StrokeThickness='2'/>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
    </Track>
  </Grid>
</ControlTemplate>", track, fill, thumbFill, thumbStroke);
            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        static MenuItem CheckItem(string text, bool isChecked, Action onClick)
        {
            var item = new MenuItem { Header = text, IsCheckable = true, IsChecked = isChecked, StaysOpenOnClick = true };
            item.Click += (s, e) => onClick();
            return item;
        }

        static MenuItem RadioItem(MenuItem parent, string text, bool isChecked, Action onClick)
        {
            var item = new MenuItem { Header = text, IsCheckable = true, IsChecked = isChecked, StaysOpenOnClick = true };
            item.Click += (s, e) =>
            {
                if (parent != null)
                {
                    foreach (object obj in parent.Items)
                    {
                        var sib = obj as MenuItem;
                        if (sib != null && sib != item && sib.IsCheckable) sib.IsChecked = false;
                    }
                }
                item.IsChecked = true;
                onClick();
            };
            return item;
        }

        static MenuItem ActionItem(string text, Action onClick)
        {
            var item = new MenuItem { Header = text };
            item.Click += (s, e) => onClick();
            return item;
        }

        void GetDpiScale(out double dpiX, out double dpiY)
        {
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                dpiX = src.CompositionTarget.TransformToDevice.M11;
                dpiY = src.CompositionTarget.TransformToDevice.M22;
                return;
            }
            dpiX = dpiY = 1.0;
        }

        void GetPrimaryDpiScale(out double dpiX, out double dpiY)
        {
            try
            {
                var prim = System.Windows.Forms.Screen.PrimaryScreen;
                double sw = SystemParameters.PrimaryScreenWidth;
                double sh = SystemParameters.PrimaryScreenHeight;
                if (prim != null && sw > 100 && sh > 100)
                {
                    dpiX = prim.Bounds.Width / sw;
                    dpiY = prim.Bounds.Height / sh;
                    if (dpiX > 0.5 && dpiX < 5.0 && dpiY > 0.5 && dpiY < 5.0)
                        return;
                }
            }
            catch { }
            GetDpiScale(out dpiX, out dpiY);
        }

        static Brush BrushHex(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        void EnsureTopmost()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                    SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            catch { }
        }

        static int CurrentMouseMask()
        {
            int mask = 0;
            if ((GetAsyncKeyState(0x01) & 0x8000) != 0) mask |= 1; // VK_LBUTTON
            if ((GetAsyncKeyState(0x02) & 0x8000) != 0) mask |= 2; // VK_RBUTTON
            if ((GetAsyncKeyState(0x04) & 0x8000) != 0) mask |= 4; // VK_MBUTTON
            return mask;
        }

        void CheckMenuOutsideClick(object sender, EventArgs e)
        {
            if (!contextMenu.IsOpen)
            {
                menuDismissTimer.Stop();
                return;
            }

            if ((DateTime.UtcNow - menuOpenedAtUtc).TotalMilliseconds < 120)
            {
                prevMenuMouseMask = CurrentMouseMask();
                return;
            }

            if ((GetAsyncKeyState(0x1B) & 0x8000) != 0) // VK_ESCAPE
            {
                contextMenu.IsOpen = false;
                return;
            }

            int mask = CurrentMouseMask();
            int newlyPressed = mask & ~prevMenuMouseMask;
            prevMenuMouseMask = mask;
            if (newlyPressed == 0) return;

            POINT pt;
            if (!GetCursorPos(out pt)) return;
            if (!IsCursorInsideAnyMenuPopup(pt.X, pt.Y))
                contextMenu.IsOpen = false;
        }

        bool IsCursorInsideAnyMenuPopup(int x, int y)
        {
            IntPtr selfHwnd = new WindowInteropHelper(this).Handle;
            IntPtr hoverHwnd = IntPtr.Zero;
            var hoverSrc = PresentationSource.FromVisual(hoverCard) as HwndSource;
            if (hoverSrc != null) hoverHwnd = hoverSrc.Handle;

            bool inside = false;
            EnumThreadWindows(GetCurrentThreadId(), (h, l) =>
            {
                if (h == selfHwnd || h == hoverHwnd || !IsWindowVisible(h)) return true;
                if (HwndSource.FromHwnd(h) == null) return true;
                RECT r;
                if (GetWindowRect(h, out r) && (r.Right - r.Left) > 4 && (r.Bottom - r.Top) > 4 &&
                    x >= r.Left && x <= r.Right && y >= r.Top && y <= r.Bottom)
                {
                    inside = true;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return inside;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        const uint SWP_NOSIZE = 0x0001;
        const uint SWP_NOMOVE = 0x0002;
        const uint SWP_NOACTIVATE = 0x0010;
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_TRANSPARENT = 0x00000020;
        delegate bool EnumThreadWndProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint dwThreadId, EnumThreadWndProc lpfn, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    }
}
