using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AgyPet
{
    // Pixel-art Antigravity companion supporting two official skins:
    //  1) "classic" — refined CLI pixel-art arch in official Antigravity logo colors
    //                 (yellow-green upper-left, fiery orange-red upper-right, vivid blue core & legs, violet right shoulder)
    //  2) "dark"    — sleek new monochrome obsidian/graphite Antigravity remake with luminous white eyes
    public class Mascot : Canvas
    {
        public const string ClassicSkin = MascotCore.ClassicSkin;
        public const string DarkSkin = MascotCore.DarkSkin;
        public const string LightSkin = MascotCore.LightSkin;
        public const string GeminiSkin = MascotCore.GeminiSkin;

        static readonly object BrushCacheLock = new object();
        static readonly Dictionary<uint, Brush> FrozenBrushCache = new Dictionary<uint, Brush>();

        // Shared neutral & eye brushes
        static readonly Brush EyeDark = Frozen(Color.FromRgb(0x0B, 0x12, 0x20));
        static readonly Brush EyeCharcoal = Frozen(Color.FromRgb(0x20, 0x21, 0x24));
        static readonly Brush EyeWhite = Frozen(Color.FromRgb(0xF8, 0xFA, 0xFC));
        static readonly Brush EyeSoftSilver = Frozen(Color.FromRgb(0xCB, 0xD5, 0xE1));
        static readonly Brush SlateLight = Frozen(Color.FromRgb(0x64, 0x74, 0x8B));
        static readonly Brush LightPaper = Frozen(Color.FromRgb(0xE2, 0xE8, 0xF0));
        static readonly Brush Cloud = Frozen(Color.FromRgb(0xE2, 0xE8, 0xF0));
        static readonly Brush CloudDim = Frozen(Color.FromRgb(0x64, 0x74, 0x8B));
        static readonly Brush Steel = Frozen(Color.FromRgb(0x94, 0xA3, 0xB8));
        static readonly Brush SteelDark = Frozen(Color.FromRgb(0x3F, 0x4A, 0x5C));
        static readonly Brush DarkCase = Frozen(Color.FromRgb(0x27, 0x27, 0x2A));
        static readonly Brush DarkScreen = Frozen(Color.FromRgb(0x18, 0x18, 0x1B));
        static readonly Brush ScreenGlow = Frozen(Color.FromRgb(0xE2, 0xE8, 0xF0));
        static readonly Brush GlassLit = Frozen(Color.FromRgb(0x38, 0xBD, 0xF8));
        static readonly Brush Spark = Frozen(Color.FromRgb(0xFF, 0xD2, 0x4A));
        static readonly Brush SparkHot = Frozen(Color.FromRgb(0xFF, 0xF6, 0xD6));
        static readonly Brush Amber = Frozen(Color.FromRgb(0xF5, 0x9E, 0x0B));
        static readonly Brush Blue = Frozen(Color.FromRgb(0x38, 0xBD, 0xF8));
        static readonly Brush Paper = Frozen(Color.FromRgb(0x0F, 0x17, 0x2A));
        static readonly Brush MonoPaper = Frozen(Color.FromRgb(0x18, 0x18, 0x1B));

        // Official Antigravity Logo colors (sampled directly from the main Antigravity logo)
        static readonly Color AgyBlueCore = Color.FromRgb(0x1E, 0x78, 0xFF);
        static readonly Color AgyBlueLeg = Color.FromRgb(0x2C, 0x86, 0xFF);
        static readonly Color AgyGold = Color.FromRgb(0xF8, 0xC6, 0x18);
        static readonly Color AgyLime = Color.FromRgb(0x4E, 0xC4, 0x46);
        static readonly Color AgyTeal = Color.FromRgb(0x1F, 0xA8, 0xD8);
        static readonly Color AgyOrange = Color.FromRgb(0xFA, 0x74, 0x20);
        static readonly Color AgyCoral = Color.FromRgb(0xEF, 0x44, 0x3A);
        static readonly Color AgyViolet = Color.FromRgb(0x7B, 0x61, 0xEC);

        static readonly Brush AgyBlueBrush = Frozen(AgyBlueCore);
        static readonly Brush AgySkyBrush = Frozen(AgyBlueLeg);
        static readonly Brush AgyTealBrush = Frozen(AgyTeal);
        static readonly Brush AgyGoldBrush = Frozen(AgyGold);
        static readonly Brush AgyCoralBrush = Frozen(AgyCoral);
        static readonly Brush AgyEmeraldBrush = Frozen(AgyLime);
        static readonly Brush AgyVioletBrush = Frozen(AgyViolet);
        static readonly Brush AgyOrbitDim = Frozen(Color.FromRgb(0x94, 0xA3, 0xB8));
        static readonly Brush AgyShadowBrush = Frozen(Color.FromArgb(0x88, 0x07, 0x07, 0x09));
        static readonly Brush LightShadowBrush = Frozen(Color.FromArgb(0x66, 0xF4, 0xF4, 0xF5));
        static readonly Brush ErrorRedBrush = Frozen(Color.FromRgb(0xEF, 0x44, 0x44));
        static readonly Brush NewYearRedBrush = Frozen(Color.FromRgb(0xDC, 0x26, 0x26));
        static readonly Brush NewYearShadeBrush = Frozen(Color.FromRgb(0x99, 0x1B, 0x1B));
        static readonly Brush SnowBrightBrush = Frozen(Color.FromRgb(0xF8, 0xFA, 0xFC));
        static readonly Brush SnowIceBrush = Frozen(Color.FromRgb(0xBA, 0xE6, 0xFD));
        static readonly Brush SnowSlateBrush = Frozen(Color.FromRgb(0x94, 0xA3, 0xB8));

        // Dark Monochrome Remake palette + exact luminance-inverted Light Remake palette
        static readonly Brush MonoBright = Frozen(Color.FromRgb(0xF4, 0xF4, 0xF5));
        static readonly Brush MonoMid = Frozen(Color.FromRgb(0xA1, 0xA1, 0xAA));
        static readonly Brush MonoDim = Frozen(Color.FromRgb(0x52, 0x52, 0x5B));
        static readonly Brush LightMonoBright = Frozen(Color.FromRgb(0x0B, 0x0B, 0x0A));
        static readonly Brush LightMonoMid = Frozen(Color.FromRgb(0x5E, 0x5E, 0x55));
        static readonly Brush LightMonoDim = Frozen(Color.FromRgb(0xAD, 0xAD, 0xA4));
        static readonly Brush LightCase = Frozen(Color.FromRgb(0xD8, 0xD8, 0xD5));
        static readonly Brush LightScreen = Frozen(Color.FromRgb(0xE7, 0xE7, 0xE4));

        Brush Pick(Brush classic, Brush dark, Brush light) { return IsDark ? dark : (IsLight ? light : classic); }
        Brush InkBright { get { return IsLight ? LightMonoBright : MonoBright; } }
        Brush InkMid { get { return IsLight ? LightMonoMid : MonoMid; } }
        Brush InkDim { get { return IsLight ? LightMonoDim : MonoDim; } }
        Brush MonoCaseBrush { get { return IsLight ? LightCase : DarkCase; } }
        Brush MonoScreenBrush { get { return IsLight ? LightScreen : DarkScreen; } }
        bool IsMono { get { return IsDark || IsLight; } }

        sealed class RectSlot
        {
            public readonly Rectangle Rect;
            public Brush Fill;
            public double X, Y, W, H, Opacity;

            public RectSlot(Rectangle rect, Brush fill, double x, double y, double w, double h, double opacity)
            {
                Rect = rect;
                Fill = fill;
                X = x;
                Y = y;
                W = w;
                H = h;
                Opacity = opacity;
            }
        }

        readonly List<RectSlot> behindSlots = new List<RectSlot>();
        readonly List<RectSlot> gearSlots = new List<RectSlot>();
        readonly List<RectSlot> airSlots = new List<RectSlot>();
        int behindCursor, gearCursor, airCursor;
        bool isStepping;
        bool animationPaused;
        int idleSubframeCounter;
        double lastSpriteX = double.NaN, lastSpriteY = double.NaN;

        readonly double px;
        readonly Canvas behind = new Canvas();
        readonly Canvas sprite = new Canvas();
        readonly Canvas archNormalLayer = new Canvas();
        readonly Canvas archDanceLeftLayer = new Canvas();
        readonly Canvas archDanceRightLayer = new Canvas();
        readonly Canvas archCompactLayer = new Canvas();
        readonly Canvas gear = new Canvas();
        readonly Canvas air = new Canvas();
        readonly DispatcherTimer timer;
        readonly Random rnd = new Random();

        readonly ScaleTransform visualScaleTransform = new ScaleTransform(1.0, 1.0);
        readonly ScaleTransform recoilTransform = new ScaleTransform(1.0, 1.0);
        int tick, blinkAt, blinkLeft, glanceAt, glance;
        int hurtTicks;
        int pressTicks;
        int danceTicks;
        int clickStreak;
        DateTime lastClickUtc = DateTime.MinValue;
        MascotMood lastClickMood = MascotMood.Idle;
        double lookX, lookY, lookTargetX, lookTargetY;
        double animTimeSec, animTickAccum;
        double transitionScaleX = 1.0, transitionScaleY = 1.0;
        double lastMoodSx = 1.0, lastMoodSy = 1.0;
        int activeSessionCount = 3;
        bool showHeadphones;
        bool isPlayingMusic;

        public MascotMood Mood { get; set; }
        public QuotaLimitScope LimitScope { get; set; }
        public bool IsLowUsage { get; set; }
        public bool DarkEyes { get; set; }
        public bool ShowNewYearsCap { get; set; }
        public bool ShowIdleSnow { get; set; }
        public int ActiveSessionCount
        {
            get { return activeSessionCount; }
            set { activeSessionCount = value; }
        }
        public bool ShowHeadphones
        {
            get { return showHeadphones; }
            set { showHeadphones = value; }
        }
        public bool IsPlayingMusic
        {
            get { return isPlayingMusic; }
            set { isPlayingMusic = value; }
        }
        public string SkinName { get; private set; }
        public bool IsHurt { get { return hurtTicks > 0; } }
        public bool IsPressed { get { return pressTicks > 0; } }
        public bool IsDancing { get { return danceTicks > 0; } }
        internal Canvas BehindLayer { get { return behind; } }
        internal Canvas GearLayer { get { return gear; } }
        internal Canvas AirLayer { get { return air; } }
        internal Canvas SpriteLayer { get { return sprite; } }
        internal ScaleTransform RecoilTransform { get { return recoilTransform; } }

        public Mascot(double pixelSize, string skin = ClassicSkin)
        {
            px = pixelSize;
            SkinName = NormalizeSkin(skin);
            ClipToBounds = false;
            RenderTransformOrigin = new Point(0.0, 0.0);
            RenderTransform = visualScaleTransform;
            sprite.RenderTransformOrigin = new Point(0.0, 0.0);
            sprite.RenderTransform = recoilTransform;
            behind.IsHitTestVisible = false;
            air.IsHitTestVisible = false;
            Children.Add(behind);
            Children.Add(sprite);
            Children.Add(air);

            BuildSprite();

            blinkAt = rnd.Next(25, 60);
            glanceAt = rnd.Next(40, 90);
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (s, e) => OnFrameTick();
            timer.Start();
            Loaded += (s, e) => { Step(false, true); if (!animationPaused) timer.Start(); };
            Unloaded += (s, e) => timer.Stop();
            Step();
        }

        public void SetAnimationPaused(bool paused)
        {
            if (animationPaused == paused) return;
            animationPaused = paused;
            if (paused)
                timer.Stop();
            else if (IsLoaded && !timer.IsEnabled)
                timer.Start();
        }

        bool NeedsContinuousSubframe()
        {
            if (IsDancing || IsPressed || IsHurt || ShowIdleSnow || (showHeadphones && isPlayingMusic))
                return true;
            if (Math.Abs(lookTargetX - lookX) > 0.004 || Math.Abs(lookTargetY - lookY) > 0.004)
                return true;

            var mood = Mood;
            if (mood == MascotMood.Sleeping)
            {
                // Smooth breathing sine wave runs at 25 FPS (half the redraws, visually identical)
                return (idleSubframeCounter & 1) == 0;
            }
            if (mood == MascotMood.Idle)
            {
                if (tick < 35) return false;
                int idlePhase = ((tick - 35) / 55) % 4;
                int idleLocal = (tick - 35) % 55;
                // Only phases with smooth continuous drift need 50 FPS subframes
                return idlePhase == 1 || idlePhase == 2 || (idlePhase == 0 && idleLocal >= 36);
            }
            if (mood == MascotMood.QuotaExhausted || mood == MascotMood.LowUsage)
                return (idleSubframeCounter & 1) == 0;
            return true;
        }

        void OnFrameTick()
        {
            if (animationPaused || !IsVisible) return;
            const double dt = 0.020;
            animTimeSec += dt;
            animTickAccum += dt;
            idleSubframeCounter++;
            bool advanceDiscrete = false;
            if (animTickAccum >= 0.079)
            {
                animTickAccum -= 0.080;
                if (animTickAccum < 0) animTickAccum = 0;
                advanceDiscrete = true;
            }
            if (!advanceDiscrete && !NeedsContinuousSubframe())
                return;
            Step(advanceDiscrete, true);
        }

        public static string NormalizeSkin(string skin)
        {
            return MascotCore.NormalizeSkin(skin);
        }

        public void SetSkin(string skin)
        {
            string next = NormalizeSkin(skin);
            if (next == SkinName) return;
            SkinName = next;
            BuildSprite();
            Step();
        }

        public void Snap(int atTick)
        {
            tick = atTick;
            animTimeSec = atTick * 0.080;
            animTickAccum = 0;
            blinkLeft = 0;
            glance = 0;
            blinkAt = 40;
            glanceAt = 55;
            Step();
        }

        // Subtle tactile press wince (waking from sleep or rapid continuous multi-press while working): "> <" eyes + damped recoil.
        public void Poke()
        {
            if (Mood == MascotMood.Sleeping) return;
            pressTicks = 0;
            danceTicks = 0;
            hurtTicks = 8;
            Step(false);
        }

        // Crisp normal single-press elastic squish without hearts or sudden snaps.
        public void Press()
        {
            if (Mood == MascotMood.Sleeping) return;
            hurtTicks = 0;
            pressTicks = 6;
            Step(false);
        }

        public void CancelHurt()
        {
            hurtTicks = 0;
            pressTicks = 0;
            recoilTransform.ScaleX = transitionScaleX;
            recoilTransform.ScaleY = transitionScaleY;
        }

        public void SetVisualScale(double scale)
        {
            double s = Math.Max(0.35, Math.Min(3.0, scale));
            if (Math.Abs(visualScaleTransform.ScaleX - s) < 0.001) return;
            visualScaleTransform.ScaleX = s;
            visualScaleTransform.ScaleY = s;
        }

        void ApplyCombinedScale()
        {
            double sx = lastMoodSx * transitionScaleX;
            double sy = lastMoodSy * transitionScaleY;
            if (Math.Abs(recoilTransform.ScaleX - sx) > 0.0005 || Math.Abs(recoilTransform.ScaleY - sy) > 0.0005)
            {
                recoilTransform.ScaleX = sx;
                recoilTransform.ScaleY = sy;
            }
        }

        public void SetTransitionScale(double sx, double sy)
        {
            if (Math.Abs(transitionScaleX - sx) < 0.0005 && Math.Abs(transitionScaleY - sy) < 0.0005) return;
            transitionScaleX = sx;
            transitionScaleY = sy;
            ApplyCombinedScale();
        }

        internal void CopyAnimationStateFrom(Mascot other)
        {
            if (other == null) return;
            tick = other.tick;
            blinkAt = other.blinkAt;
            blinkLeft = other.blinkLeft;
            glanceAt = other.glanceAt;
            glance = other.glance;
            hurtTicks = other.hurtTicks;
            pressTicks = other.pressTicks;
            danceTicks = other.danceTicks;
            clickStreak = other.clickStreak;
            lastClickUtc = other.lastClickUtc;
            lastClickMood = other.lastClickMood;
            lookX = other.lookX;
            lookY = other.lookY;
            lookTargetX = other.lookTargetX;
            lookTargetY = other.lookTargetY;
            animTimeSec = other.animTimeSec;
            animTickAccum = other.animTickAccum;
            transitionScaleX = other.transitionScaleX;
            transitionScaleY = other.transitionScaleY;
            lastMoodSx = other.lastMoodSx;
            lastMoodSy = other.lastMoodSy;
            ApplyCombinedScale();
        }

        // Single press -> crisp tactile Press() squish;
        // Continuous rapid multi-press (3+ within ~1.1s per gap) -> Dance in Idle, Annoyed Poke() while working,
        // and resets streak immediately so the next single click afterward performs a normal Press().
        public void RegisterClick()
        {
            RegisterClickAt(DateTime.UtcNow);
        }

        internal void RegisterClickAt(DateTime nowUtc)
        {
            if (Mood == MascotMood.Sleeping)
            {
                clickStreak = 0;
                pressTicks = 0;
                hurtTicks = 0;
                danceTicks = 0;
                return;
            }

            if (lastClickUtc == DateTime.MinValue || (nowUtc - lastClickUtc).TotalSeconds > 1.1 || lastClickMood != Mood)
                clickStreak = 0;

            clickStreak++;
            lastClickUtc = nowUtc;
            lastClickMood = Mood;

            if (clickStreak >= 3)
            {
                clickStreak = 0;
                if (Mood == MascotMood.Idle)
                    Dance();
                else
                    Poke();
            }
            else
            {
                Press();
            }
        }

        // Playful alternating leg-hop dance on click (Idle only)
        public void Dance()
        {
            if (Mood != MascotMood.Idle || hurtTicks > 0) return;
            pressTicks = 0;
            danceTicks = 24;
            Step(false);
        }

        public static void NormalizeLookOffset(double dx, double dy, out double nx, out double ny)
        {
            nx = Math.Max(-1.0, Math.Min(1.0, Math.Tanh(dx / 220.0)));
            ny = Math.Max(-1.0, Math.Min(1.0, Math.Tanh(dy / 160.0)));
        }

        public void SetLookOffset(double nx, double ny)
        {
            lookTargetX = Math.Max(-1.0, Math.Min(1.0, nx));
            lookTargetY = Math.Max(-1.0, Math.Min(1.0, ny));
        }

        internal void StepFrame()
        {
            Step();
        }

        public void RefreshVisuals()
        {
            Step(false);
        }

        bool IsDark { get { return SkinName == DarkSkin; } }
        bool IsLight { get { return SkinName == LightSkin; } }
        bool IsGemini { get { return SkinName == GeminiSkin; } }

        void BuildSprite()
        {
            Width = 11.0 * px;
            Height = 9.0 * px;
            visualScaleTransform.CenterX = 5.5 * px;
            visualScaleTransform.CenterY = 9.0 * px;
            sprite.Width = Width;
            sprite.Height = Height;
            recoilTransform.CenterX = 5.5 * px;
            recoilTransform.CenterY = 9.0 * px;

            behind.Children.Clear();
            behindSlots.Clear();
            sprite.Children.Clear();
            archNormalLayer.Children.Clear();
            archDanceLeftLayer.Children.Clear();
            archDanceRightLayer.Children.Clear();
            archCompactLayer.Children.Clear();
            gear.Children.Clear();
            gearSlots.Clear();
            air.Children.Clear();
            airSlots.Clear();
            lastSpriteX = double.NaN;
            lastSpriteY = double.NaN;

            archNormalLayer.IsHitTestVisible = false;
            archDanceLeftLayer.IsHitTestVisible = false;
            archDanceRightLayer.IsHitTestVisible = false;
            archCompactLayer.IsHitTestVisible = false;
            gear.IsHitTestVisible = false;

            RenderPixelMask(archNormalLayer, IsGemini ? MascotCore.GeminiSparkleMask : MascotCore.AgyArchMask, false);
            RenderPixelMask(archDanceLeftLayer, IsGemini ? MascotCore.GeminiDanceLeftMask : MascotCore.AgyDanceLeftMask, false);
            RenderPixelMask(archDanceRightLayer, IsGemini ? MascotCore.GeminiDanceRightMask : MascotCore.AgyDanceRightMask, false);
            RenderPixelMask(archCompactLayer, IsGemini ? MascotCore.GeminiCompactMask : MascotCore.AgyCompactMask, true);
            archDanceLeftLayer.Visibility = Visibility.Collapsed;
            archDanceRightLayer.Visibility = Visibility.Collapsed;
            archCompactLayer.Visibility = Visibility.Collapsed;
            sprite.Children.Add(archNormalLayer);
            sprite.Children.Add(archDanceLeftLayer);
            sprite.Children.Add(archDanceRightLayer);
            sprite.Children.Add(archCompactLayer);
            sprite.Children.Add(gear);
        }

        void RenderPixelMask(Canvas layer, string[] mask, bool compact)
        {
            int rows = mask.Length;
            int cols = mask[0].Length;
            double originX = IsGemini ? 1.0 : 0.5;
            double cellW = (IsGemini ? 9.0 : 10.0) / cols;
            double cellH = 9.0 / rows;
            for (int r = 0; r < rows; r++)
            {
                string row = mask[r];
                for (int c = 0; c < cols; c++)
                {
                    if (row[c] != '#') continue;
                    double x = originX + c * cellW;
                    double y = r * cellH;
                    bool hasLeft = c > 0 && row[c - 1] == '#';
                    bool hasRight = c + 1 < cols && row[c + 1] == '#';
                    bool hasTop = r > 0 && mask[r - 1][c] == '#';
                    bool hasBottom = r + 1 < rows && mask[r + 1][c] == '#';

                    double u = cols > 1 ? c / (double)(cols - 1) : 0.5;
                    double v = rows > 1 ? r / (double)(rows - 1) : 0.5;
                    Color col = IsDark
                        ? DarkArchPixelColor(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
                        : IsLight
                            ? LightArchPixelColor(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
                            : IsGemini
                                ? GeminiPixelColor(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
                                : OfficialArchPixelColor(u, v, compact, !hasTop, !hasBottom && v >= 0.44 && v <= 0.72 && u >= 0.30 && u <= 0.70);

                    double bleedX = hasRight ? Math.Min(0.03, cellW * 0.08) : 0.0;
                    double bleedY = hasBottom ? Math.Min(0.03, cellH * 0.08) : 0.0;
                    Dot(layer, Frozen(col), x, y, cellW + bleedX, cellH + bleedY);
                }
            }
        }

        public static Color GeminiPixelColor(double u, double v, bool compact, bool topEdge, bool sideEdge, bool bottomEdge)
        {
            var r = MascotCore.GeminiPixel(u, v, compact, topEdge, sideEdge, bottomEdge);
            return Color.FromRgb(r.R, r.G, r.B);
        }

        public static Color OfficialArchPixelColor(double u, double v, bool compact, bool topEdge, bool innerArch)
        {
            var r = MascotCore.OfficialArchPixel(u, v, compact, topEdge, innerArch);
            return Color.FromRgb(r.R, r.G, r.B);
        }

        public static Color DarkArchPixelColor(double u, double v, bool compact, bool topEdge, bool sideEdge, bool bottomEdge)
        {
            var r = MascotCore.DarkArchPixel(u, v, compact, topEdge, sideEdge, bottomEdge);
            return Color.FromRgb(r.R, r.G, r.B);
        }

        public static Color LightArchPixelColor(double u, double v, bool compact, bool topEdge, bool sideEdge, bool bottomEdge)
        {
            var r = MascotCore.LightArchPixel(u, v, compact, topEdge, sideEdge, bottomEdge);
            return Color.FromRgb(r.R, r.G, r.B);
        }

        void DotSlot(Canvas layer, List<RectSlot> slots, ref int cursor, Brush fill, double rx, double ry, double rw, double rh, double op)
        {
            int idx = cursor++;
            if (idx < slots.Count && idx < layer.Children.Count && ReferenceEquals(layer.Children[idx], slots[idx].Rect))
            {
                RectSlot slot = slots[idx];
                Rectangle r = slot.Rect;
                if (!ReferenceEquals(slot.Fill, fill)) { r.Fill = fill; slot.Fill = fill; }
                if (Math.Abs(slot.W - rw) > 1e-4) { r.Width = rw; slot.W = rw; }
                if (Math.Abs(slot.H - rh) > 1e-4) { r.Height = rh; slot.H = rh; }
                if (Math.Abs(slot.Opacity - op) > 1e-4) { r.Opacity = op; slot.Opacity = op; }
                if (Math.Abs(slot.X - rx) > 1e-4) { SetLeft(r, rx); slot.X = rx; }
                if (Math.Abs(slot.Y - ry) > 1e-4) { SetTop(r, ry); slot.Y = ry; }
                return;
            }

            if (idx < slots.Count)
            {
                // Layer was modified externally; resync tail cleanly
                slots.RemoveRange(idx, slots.Count - idx);
                if (layer.Children.Count > idx)
                    layer.Children.RemoveRange(idx, layer.Children.Count - idx);
            }

            var rect = new Rectangle { Fill = fill, Width = rw, Height = rh };
            if (op < 0.999) rect.Opacity = op;
            SetLeft(rect, rx);
            SetTop(rect, ry);
            layer.Children.Add(rect);
            slots.Add(new RectSlot(rect, fill, rx, ry, rw, rh, op));
        }

        static void TrimLayer(Canvas layer, List<RectSlot> slots, int used)
        {
            if (slots.Count > used)
                slots.RemoveRange(used, slots.Count - used);
            if (layer.Children.Count > used)
                layer.Children.RemoveRange(used, layer.Children.Count - used);
        }

        void Dot(Canvas layer, Brush fill, double x, double y, double w = 1, double h = 1, double opacity = 1.0)
        {
            double rx = x * px, ry = y * px, rw = w * px, rh = h * px;
            double op = opacity < 0.999 ? opacity : 1.0;
            if (isStepping)
            {
                if (ReferenceEquals(layer, gear)) { DotSlot(gear, gearSlots, ref gearCursor, fill, rx, ry, rw, rh, op); return; }
                if (ReferenceEquals(layer, air)) { DotSlot(air, airSlots, ref airCursor, fill, rx, ry, rw, rh, op); return; }
                if (ReferenceEquals(layer, behind)) { DotSlot(behind, behindSlots, ref behindCursor, fill, rx, ry, rw, rh, op); return; }
            }

            var r = new Rectangle { Fill = fill, Width = rw, Height = rh };
            if (op < 0.999) r.Opacity = op;
            SetLeft(r, rx);
            SetTop(r, ry);
            layer.Children.Add(r);
        }

        void Shape(Canvas layer, Brush fill, double x, double y, params string[] rows)
        {
            for (int row = 0; row < rows.Length; row++)
                for (int col = 0; col < rows[row].Length; col++)
                    if (rows[row][col] == '#') Dot(layer, fill, x + col, y + row);
        }

        void Step(bool advanceTick = true, bool continuous = false)
        {
            if (advanceTick) tick++;
            behindCursor = 0;
            gearCursor = 0;
            airCursor = 0;
            isStepping = true;
            try
            {
                StepCore(advanceTick, continuous);
            }
            finally
            {
                isStepping = false;
                TrimLayer(behind, behindSlots, behindCursor);
                TrimLayer(gear, gearSlots, gearCursor);
                TrimLayer(air, airSlots, airCursor);
            }
        }

        void StepCore(bool advanceTick, bool continuous)
        {
            var mood = Mood;
            if (mood != MascotMood.Idle)
                danceTicks = 0;
            if (mood == MascotMood.Sleeping)
            {
                pressTicks = 0;
                hurtTicks = 0;
                clickStreak = 0;
            }
            bool hurt = mood != MascotMood.Sleeping && hurtTicks > 0;
            if (advanceTick && hurtTicks > 0) hurtTicks--;
            bool pressed = mood != MascotMood.Sleeping && pressTicks > 0 && !hurt;
            if (advanceTick && pressTicks > 0) pressTicks--;
            bool dancing = mood == MascotMood.Idle && danceTicks > 0 && !hurt;
            if (advanceTick && danceTicks > 0) danceTicks--;

            double tSec = continuous ? animTimeSec : tick * 0.080;
            int hopStep = (tick / 3) % 4; // 0: left foot planted, 1: hop peak, 2: right foot planted, 3: hop peak
            double danceBob = dancing ? (continuous ? -Math.Abs(Math.Sin(tSec * 10.5)) * 0.48 * px : ((hopStep == 1 || hopStep == 3) ? -0.48 * px : -0.1 * px)) : 0;
            double doneHop = mood == MascotMood.Done
                ? (continuous ? -Math.Abs(Math.Sin(tSec * 5.6)) * 1.1 * px : -Math.Round(Math.Abs(Math.Sin(tick * 0.45)) * 1.1) * px)
                : 0;
            double lowDip = mood == MascotMood.LowUsage ? (continuous ? Math.Max(0.0, Math.Sin(tSec * 4.9)) * 0.16 * px : ((tick % 16 >= 8) ? 0.14 * px : 0)) : 0;
            double baseBob = dancing ? danceBob : (doneHop != 0 ? doneHop : lowDip);
            bool wiggles = mood == MascotMood.Alert || mood == MascotMood.Question || mood == MascotMood.Error;

            double y = baseBob;
            if (double.IsNaN(lastSpriteY) || Math.Abs(lastSpriteY - y) > 1e-4)
            {
                lastSpriteY = y;
                SetTop(sprite, y);
            }

            bool typing = mood == MascotMood.Working && tick % 90 < 72;
            double danceShift = dancing ? (continuous ? -Math.Sin(tSec * 5.25) * 0.22 * px : (hopStep == 0 ? -0.18 * px : hopStep == 2 ? 0.18 * px : 0)) : 0;
            double errorShake = mood == MascotMood.Error && tick % 6 < 2 ? (continuous ? Math.Sin(tSec * 46.0) * 0.36 * px : (tick % 2 == 0 ? -0.4 : 0.4) * px) : 0;
            double x = hurt && hurtTicks >= 5 ? ((hurtTicks % 2 == 0 ? -0.26 : 0.26) * px)
                : mood == MascotMood.Error ? errorShake
                : (wiggles && tick % 12 < 4 ? (continuous ? Math.Sin(tSec * 32.0) * 0.32 * px : (tick % 2 == 0 ? -px * 0.4 : px * 0.4)) : danceShift);
            if (double.IsNaN(lastSpriteX) || Math.Abs(lastSpriteX - x) > 1e-4)
            {
                lastSpriteX = x;
                SetLeft(sprite, x);
            }

            // Smooth multi-frame elastic squish & rebound on tap/poke, gentle breathing, calm slump on QuotaExhausted,
            // multiplied cleanly by any active placement transition scale (e.g. Hop crouch-charge / land).
            double moodSx = 1.0, moodSy = 1.0;
            if (hurt)
            {
                if (hurtTicks >= 6) { moodSx = 1.07; moodSy = 0.90; }
                else if (hurtTicks >= 4) { moodSx = 0.98; moodSy = 1.03; }
                else if (hurtTicks >= 2) { moodSx = 1.02; moodSy = 0.98; }
            }
            else if (pressed)
            {
                if (pressTicks >= 5) { moodSx = 1.07; moodSy = 0.89; }
                else if (pressTicks == 4) { moodSx = 0.97; moodSy = 1.05; }
                else if (pressTicks >= 2) { moodSx = 1.02; moodSy = 0.98; }
            }
            else if (mood == MascotMood.QuotaExhausted)
            {
                moodSx = 1.04;
                moodSy = 0.90;
            }
            else if (continuous && mood == MascotMood.Sleeping)
            {
                double breath = Math.Sin(tSec * 1.9);
                moodSx = 1.0 + breath * 0.020;
                moodSy = 1.0 - breath * 0.018;
            }
            else if (continuous && dancing)
            {
                double groove = Math.Abs(Math.Cos(tSec * 10.5));
                moodSx = 1.0 + groove * 0.045;
                moodSy = 1.0 - groove * 0.045;
            }
            lastMoodSx = moodSx;
            lastMoodSy = moodSy;
            ApplyCombinedScale();

            if (advanceTick)
            {
                if (--blinkAt <= 0) { blinkLeft = 2; blinkAt = rnd.Next(30, 70); }
                if (--glanceAt <= 0)
                {
                    glance = glance == 0 ? (rnd.Next(2) == 0 ? -1 : 1) : 0;
                    glanceAt = glance == 0 ? rnd.Next(40, 100) : rnd.Next(12, 25);
                }
            }
            bool closed = blinkLeft > 0;
            if (advanceTick && blinkLeft > 0) blinkLeft--;

            double gazeLerp = continuous ? 0.16 : 0.35;
            lookX += (lookTargetX - lookX) * gazeLerp;
            lookY += (lookTargetY - lookY) * gazeLerp;

            bool compact = mood == MascotMood.Sleeping;
            bool leftHop = !compact && dancing && hopStep == 0;
            bool rightHop = !compact && dancing && hopStep == 2;
            archCompactLayer.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            archDanceLeftLayer.Visibility = leftHop ? Visibility.Visible : Visibility.Collapsed;
            archDanceRightLayer.Visibility = rightHop ? Visibility.Visible : Visibility.Collapsed;
            archNormalLayer.Visibility = (!compact && !leftHop && !rightHop) ? Visibility.Visible : Visibility.Collapsed;

            if (mood == MascotMood.Idle)
            {
                if (dancing) DrawDanceArms(hopStep);
            }
            else if (mood == MascotMood.Listening || mood == MascotMood.Speaking ||
                     mood == MascotMood.Searching || mood == MascotMood.Browsing || mood == MascotMood.Background)
            {
                DrawRestingArms();
            }

            double gx = Math.Max(-1.0, Math.Min(1.0, lookX + glance * 0.22));
            double gy = Math.Max(-1.0, Math.Min(1.0, lookY));
            bool allowLowUsageOverlay =
                mood == MascotMood.Idle || mood == MascotMood.Listening || mood == MascotMood.Thinking ||
                mood == MascotMood.Speaking || mood == MascotMood.Typing || mood == MascotMood.Searching ||
                mood == MascotMood.Reading || mood == MascotMood.Working || mood == MascotMood.Terminal ||
                mood == MascotMood.Browsing || mood == MascotMood.Delegating || mood == MascotMood.Multitasking;
            bool lowUsageFace = !hurt && IsLowUsage && allowLowUsageOverlay;
            bool face = !hurt && !lowUsageFace;

            // Autonomous creative Idle micro-shows after initial warmup (keeps tick < 35 unit tests 100% untouched)
            bool idleShowActive = mood == MascotMood.Idle && !dancing && !pressed && !hurt && face && tick >= 35;
            int idlePhase = idleShowActive ? ((tick - 35) / 55) % 4 : 0;
            int idleLocal = idleShowActive ? (tick - 35) % 55 : 0;

            // 1. Always render the active status's props & arms so the current status stays calm and intact
            switch (mood)
            {
                case MascotMood.Idle:
                    if (face)
                    {
                        if (idlePhase == 1 && idleLocal >= 10 && idleLocal < 24)
                            DrawPlayfulWinkEyes(gx, gy);
                        else
                            DrawEyes(3.9, 3.2, 6.3, 3.2, closed, gx, gy);
                    }
                    if (dancing) DrawDanceNotes(tSec);
                    else DrawIdleCreativeShow(tSec, idlePhase, idleLocal);
                    break;
                case MascotMood.Sleeping:
                    if (face) DrawShutEyes(4.0, 4.3, 6.2, 4.3);
                    DrawZzz(tSec);
                    break;
                case MascotMood.Listening:
                    if (face) DrawEyes(3.9, 3.1, 6.3, 3.1, false, lookX * 0.65, lookY * 0.55);
                    DrawWaves(tSec);
                    break;
                case MascotMood.Thinking:
                    if (face) DrawThinkingEyes(Math.Sin(tSec * 1.05) * 0.78, -0.72);
                    DrawThinkingArms();
                    DrawThoughtCloud(tSec);
                    break;
                case MascotMood.Speaking:
                    if (face) { DrawEyes(3.9, 3.1, 6.3, 3.1, closed, Math.Sin(tSec * 1.75) * 0.5, -0.18 * Math.Abs(Math.Sin(tSec * 1.15))); DrawMouth(tSec); }
                    else if (lowUsageFace) { DrawMouth(tSec); }
                    else DrawSpeechDotsOnly(tSec);
                    break;
                case MascotMood.Typing:
                    if (face) DrawEyes(3.9, 3.3, 6.3, 3.3, closed, Math.Sin(tSec * 1.9) * 0.55, 0.35);
                    DrawTypingScene(tSec);
                    break;
                case MascotMood.Searching:
                    if (face) DrawEyes(3.9, 3.2, 6.3, 3.2, false, Math.Sin(tSec * 1.75) * 0.9, -0.35);
                    DrawMagnifier(tSec);
                    break;
                case MascotMood.Reading:
                    double readSweep = -0.85 + (0.5 - 0.5 * Math.Cos(tSec * 3.1)) * 1.7;
                    if (face) DrawEyes(3.9, 3.1, 6.3, 3.1, false, readSweep, 0.65, shortEyes: true);
                    DrawBook(tSec);
                    break;
                case MascotMood.Working:
                    if (face) DrawWorkingFace(-0.72 + Math.Sin(tSec * 2.8) * 0.28, Math.Sin(tSec * 1.4) * 0.45);
                    DrawLaptop(typing, tSec);
                    break;
                case MascotMood.Terminal:
                    if (face) DrawWorkingFace(-0.72 + Math.Sin(tSec * 2.8) * 0.28, Math.Sin(tSec * 1.4) * 0.45);
                    DrawTerminal(tSec);
                    break;
                case MascotMood.Browsing:
                    if (face) DrawEyes(3.9, 3.1, 6.3, 3.1, false, 0.25 + Math.Sin(tSec * 2.0) * 0.65, -0.3 + Math.Cos(tSec * 2.8) * 0.3);
                    DrawBrowserGlobe(tSec);
                    break;
                case MascotMood.Delegating:
                    if (face) DrawEyes(3.9, 3.1, 6.3, 3.1, false, 0.75 + Math.Sin(tSec * 2.5) * 0.25, Math.Sin(tSec * 1.9) * 0.25);
                    DrawDelegatingDispatch(tSec);
                    break;
                case MascotMood.Multitasking:
                    if (face) DrawEyes(3.9, 3.1, 6.3, 3.1, false, Math.Sin(tSec * 4.0), -0.75 + Math.Cos(tSec * 4.0) * 0.25);
                    DrawMultitaskingJuggle(tSec);
                    break;
                case MascotMood.Background:
                    if (face) DrawHappyEyes();
                    DrawBackgroundServer(tSec);
                    break;
                case MascotMood.Alert:
                    if (face) DrawStartledEyes(Math.Sin(tSec * 8.1), Math.Cos(tSec * 5.6) * 0.65);
                    DrawArmsUp();
                    DrawBang(tSec);
                    break;
                case MascotMood.Question:
                    if (face) DrawConfusedEyes(Math.Sin(tSec * 1.5) * 0.7, -0.45 + Math.Cos(tSec * 1.5) * 0.35);
                    DrawConfusedArms();
                    DrawQuestion(tSec);
                    break;
                case MascotMood.Done:
                    if (face) DrawHappyEyes();
                    DrawArmsUp();
                    Dot(air, IsLight ? LightShadowBrush : AgyShadowBrush, 2.5, 8.7, 6.0, 0.4);
                    DrawCelebrationConfetti(tSec);
                    break;
                case MascotMood.LowUsage:
                    DrawLowUsageScene(!hurt, gx, gy, closed);
                    break;
                case MascotMood.QuotaExhausted:
                    DrawQuotaExhaustedScene(!hurt);
                    break;
                case MascotMood.Error:
                    if (face) DrawErrorGlitchFace();
                    DrawArmsUp();
                    DrawErrorLightning(tSec);
                    break;
            }

            if (lowUsageFace)
            {
                double luGx = gx, luGy = gy;
                bool luClosed = false;
                switch (mood)
                {
                    case MascotMood.Idle: luClosed = closed; break;
                    case MascotMood.Listening: luGx = lookX * 0.65; luGy = lookY * 0.55; break;
                    case MascotMood.Thinking: luGx = Math.Sin(tSec * 1.05) * 0.78; luGy = -0.72; break;
                    case MascotMood.Speaking: luGx = Math.Sin(tSec * 1.75) * 0.5; luGy = -0.18 * Math.Abs(Math.Sin(tSec * 1.15)); luClosed = closed; break;
                    case MascotMood.Typing: luGx = Math.Sin(tSec * 1.9) * 0.55; luGy = 0.35; luClosed = closed; break;
                    case MascotMood.Searching: luGx = Math.Sin(tSec * 1.75) * 0.9; luGy = -0.35; break;
                    case MascotMood.Reading: luGx = -0.85 + (0.5 - 0.5 * Math.Cos(tSec * 3.1)) * 1.7; luGy = 0.65; break;
                    case MascotMood.Working:
                    case MascotMood.Terminal: luGx = -0.72 + Math.Sin(tSec * 2.8) * 0.28; luGy = Math.Sin(tSec * 1.4) * 0.45; break;
                    case MascotMood.Browsing: luGx = 0.25 + Math.Sin(tSec * 2.0) * 0.65; luGy = -0.3 + Math.Cos(tSec * 2.8) * 0.3; break;
                    case MascotMood.Delegating: luGx = 0.75 + Math.Sin(tSec * 2.5) * 0.25; luGy = Math.Sin(tSec * 1.9) * 0.25; break;
                    case MascotMood.Multitasking: luGx = Math.Sin(tSec * 4.0); luGy = -0.75 + Math.Cos(tSec * 4.0) * 0.25; break;
                    case MascotMood.Sleeping: luClosed = true; break;
                }
                DrawLowUsageFaceAndSweat(compact, mood == MascotMood.Working || mood == MascotMood.Terminal, mood != MascotMood.Speaking, luGx, luGy, luClosed);
            }

            // Headphones overlay ALWAYS renders when playing music; floating notes ONLY in Idle (not dancing) or Sleeping
            if (showHeadphones && isPlayingMusic)
            {
                DrawHeadphones(compact);
                if (MascotCore.ShouldShowMusicNotes(mood, dancing))
                    DrawMusicNotes(compact, tSec);
            }

            if (ShowNewYearsCap)
                DrawNewYearsCap(compact, leftHop, rightHop, dancing || mood == MascotMood.Done, tSec);

            if (ShowIdleSnow)
                DrawIdleSnow(tSec, mood != MascotMood.Idle && mood != MascotMood.Sleeping && mood != MascotMood.Done);

            // Subtle "> <" wince eyes on rapid clicks; joyful mini sparkle burst when gently petted
            if (hurt)
                DrawHurtOverlay(compact);
            else if (pressed)
                DrawPressSparkle();
        }

        // Samples the exact pixel color of the Idle arch body at (x, y) so arms and moving limbs match seamlessly.
        public Color BodyColorAt(double x, double y)
        {
            var r = MascotCore.BodyRgbAt(SkinName, x, y);
            return Color.FromRgb(r.R, r.G, r.B);
        }

        Brush BodyBrushAt(double x, double y)
        {
            return Frozen(BodyColorAt(x, y));
        }

        Brush EyePrimary { get { return (IsLight || DarkEyes) ? EyeDark : EyeWhite; } }
        Brush EyePupil { get { return (IsLight || DarkEyes) ? EyeWhite : EyeDark; } }
        Brush EyeGlint { get { return EyePupil; } }
        Brush ArmLeftUpper { get { return BodyBrushAt(2.0, 4.8); } }
        Brush ArmLeftLower { get { return BodyBrushAt(2.0, 5.4); } }
        Brush ArmRightUpper { get { return BodyBrushAt(9.0, 4.8); } }
        Brush ArmRightLower { get { return BodyBrushAt(9.0, 5.4); } }

        void DrawRestingArms()
        {
            Dot(gear, ArmLeftUpper, 1.5, 4.8, 0.5, 1.0);
            Dot(gear, ArmLeftLower, 1.1, 5.4, 0.5, 0.5);
            Dot(gear, ArmRightUpper, 9.0, 4.8, 0.5, 1.0);
            Dot(gear, ArmRightLower, 9.4, 5.4, 0.5, 0.5);
        }

        void DrawDanceArms(int hopStep)
        {
            bool leftHigh = hopStep == 0 || hopStep == 3;
            Dot(gear, ArmLeftUpper, 1.4, leftHigh ? 4.2 : 4.9, 0.5, 1.0);
            Dot(gear, ArmLeftLower, 1.0, leftHigh ? 4.0 : 5.5, 0.5, 0.5);
            Dot(gear, ArmRightUpper, 9.1, !leftHigh ? 4.2 : 4.9, 0.5, 1.0);
            Dot(gear, ArmRightLower, 9.5, !leftHigh ? 4.0 : 5.5, 0.5, 0.5);
        }

        void DrawArmsUp()
        {
            Dot(gear, BodyBrushAt(2.0, 3.8), 1.1, 3.7, 0.5, 1.0);
            Dot(gear, BodyBrushAt(2.0, 4.4), 1.6, 4.4, 0.5, 0.7);
            Dot(gear, BodyBrushAt(9.0, 3.8), 9.4, 3.7, 0.5, 1.0);
            Dot(gear, BodyBrushAt(9.0, 4.4), 8.9, 4.4, 0.5, 0.7);
        }

        static double ClampUnit(double v) { return Math.Max(-1.0, Math.Min(1.0, v)); }

        void DrawPupilDot(double ex, double ey, double ew, double eh, double gx, double gy, double pSize, double padX, double padY, Brush pupilBrush)
        {
            double tx = Math.Max(0.0, (ew - pSize) * 0.5 - padX);
            double ty = Math.Max(0.0, (eh - pSize) * 0.5 - padY);
            double pxOff = (ew - pSize) * 0.5 + ClampUnit(gx) * tx;
            double pyOff = (eh - pSize) * 0.5 + ClampUnit(gy) * ty;
            Dot(gear, pupilBrush, ex + pxOff, ey + pyOff, pSize, pSize);
        }

        double GeminiEyeShiftY { get { return IsGemini ? 0.55 : 0.0; } }

        void DrawEyes(double lx, double ly, double rx, double ry, bool closed, double gx = 0, double gy = 0, bool shortEyes = false)
        {
            if (closed) { DrawShutEyes(lx, ly + 0.36, rx, ry + 0.36); return; }
            ly += GeminiEyeShiftY;
            ry += GeminiEyeShiftY;
            const double ew = 0.80;
            double eh = shortEyes ? 0.49 : 0.82;
            double pSize = shortEyes ? 0.25 : 0.32;
            double padY = shortEyes ? 0.04 : 0.05;

            Dot(gear, EyePrimary, lx, ly, ew, eh);
            Dot(gear, EyePrimary, rx, ry, ew, eh);
            DrawPupilDot(lx, ly, ew, eh, gx, gy, pSize, 0.05, padY, EyePupil);
            DrawPupilDot(rx, ry, ew, eh, gx, gy, pSize, 0.05, padY, EyePupil);
        }

        void DrawShutEyes(double lx, double ly, double rx, double ry)
        {
            ly += GeminiEyeShiftY;
            ry += GeminiEyeShiftY;
            Dot(gear, EyePrimary, lx, ly, 0.80, 0.32);
            Dot(gear, EyePrimary, rx, ry, 0.80, 0.32);
        }

        void DrawHappyEyes()
        {
            double dy = GeminiEyeShiftY;
            Dot(gear, EyePrimary, 3.75, 3.4 + dy, 0.36, 0.36); Dot(gear, EyePrimary, 4.10, 3.04 + dy, 0.45, 0.36); Dot(gear, EyePrimary, 4.55, 3.4 + dy, 0.36, 0.36);
            Dot(gear, EyePrimary, 6.05, 3.4 + dy, 0.36, 0.36); Dot(gear, EyePrimary, 6.40, 3.04 + dy, 0.45, 0.36); Dot(gear, EyePrimary, 6.85, 3.4 + dy, 0.36, 0.36);
        }

        void DrawWorkingFace(double gx, double gy)
        {
            DrawEyes(3.65, 3.45, 5.95, 3.45, false, gx, gy, shortEyes: true);
        }

        void DrawThinkingEyes(double gx, double gy)
        {
            // Pondering upward gaze with slightly raised brow and drifting pupils inside fixed sockets
            double dy = GeminiEyeShiftY;
            Dot(gear, EyePrimary, 3.95, 2.80 + dy, 0.78, 0.54);
            Dot(gear, EyePrimary, 6.25, 2.80 + dy, 0.78, 0.76);
            DrawPupilDot(3.95, 2.80 + dy, 0.78, 0.54, gx, gy, 0.27, 0.05, 0.04, EyePupil);
            DrawPupilDot(6.25, 2.80 + dy, 0.78, 0.76, gx, gy, 0.30, 0.05, 0.05, EyePupil);
        }

        void DrawThinkingArms()
        {
            Dot(gear, ArmLeftUpper, 1.5, 4.8, 0.5, 1.0);
            Dot(gear, ArmLeftLower, 1.1, 5.4, 0.5, 0.5);
            Dot(gear, BodyBrushAt(8.5, 4.6), 8.6, 4.6, 0.55, 0.85);
            Dot(gear, BodyBrushAt(8.5, 4.2), 7.6, 4.2, 1.05, 0.5);
        }

        void DrawStartledEyes(double gx, double gy)
        {
            Dot(gear, EyePrimary, 3.65, 2.95, 1.12, 1.12);
            Dot(gear, EyePrimary, 6.12, 2.95, 1.12, 1.12);
            DrawPupilDot(3.65, 2.95, 1.12, 1.12, gx, gy, 0.48, 0.07, 0.07, EyePupil);
            DrawPupilDot(6.12, 2.95, 1.12, 1.12, gx, gy, 0.48, 0.07, 0.07, EyePupil);
        }

        void DrawConfusedEyes(double gx, double gy)
        {
            Dot(gear, EyePrimary, 3.75, 3.22, 0.78, 0.78);
            DrawPupilDot(3.75, 3.22, 0.78, 0.78, gx, gy, 0.30, 0.05, 0.05, EyePupil);
            Dot(gear, EyePrimary, 6.02, 2.86, 1.24, 1.24);
            DrawPupilDot(6.02, 2.86, 1.24, 1.24, gx, gy, 0.48, 0.09, 0.09, EyePupil);
        }

        void DrawConfusedArms()
        {
            Dot(gear, ArmLeftLower, 1.5, 4.8, 0.5, 0.5);
            Dot(gear, ArmLeftUpper, 1.1, 5.3, 0.5, 0.5);
            Dot(gear, ArmLeftLower, 1.5, 5.8, 0.5, 0.5);
            Dot(gear, BodyBrushAt(9.0, 4.7), 9.0, 4.7, 0.5, 0.6);
            Dot(gear, BodyBrushAt(9.0, 3.7), 9.5, 3.7, 0.5, 1.1);
            Dot(gear, BodyBrushAt(9.0, 3.3), 8.8, 3.3, 0.7, 0.5);
        }

        void DrawPlayfulWinkEyes(double gx, double gy)
        {
            double dy = GeminiEyeShiftY;
            const double ew = 0.80;
            const double eh = 0.82;
            // Right eye remains open tracking cursor; left eye winks playfully "^"
            Dot(gear, EyePrimary, 3.9, 3.45 + dy, ew, 0.28);
            Dot(gear, EyePrimary, 6.3, 3.2 + dy, ew, eh);
            DrawPupilDot(6.3, 3.2 + dy, ew, eh, gx, gy, 0.32, 0.05, 0.05, EyePupil);
        }

        // ---- Scenes & Props ------------------------------------------------

        void DrawIdleCreativeShow(double tSec, int idlePhase, int idleLocal)
        {
            if (tick < 35)
            {
                DrawIdleSparkle();
                return;
            }
            if (idlePhase == 1)
            {
                // Playful sparkle spinner on shoulder during wink
                double lift = Math.Sin(tSec * 4.5) * 0.22;
                double sx = 9.0, sy = 1.15 + lift;
                Brush starCore = IsMono ? InkBright : SparkHot;
                Brush starRay = IsMono ? InkMid : AgyGoldBrush;
                Dot(air, starCore, sx, sy, 0.5, 0.5);
                if (idleLocal % 8 < 4)
                {
                    Dot(air, starRay, sx - 0.5, sy, 0.5, 0.5);
                    Dot(air, starRay, sx + 0.5, sy, 0.5, 0.5);
                    Dot(air, starRay, sx, sy - 0.5, 0.5, 0.5);
                    Dot(air, starRay, sx, sy + 0.5, 0.5, 0.5);
                }
                else
                {
                    Dot(air, starRay, sx - 0.42, sy - 0.42, 0.42, 0.42);
                    Dot(air, starRay, sx + 0.50, sy - 0.42, 0.42, 0.42);
                    Dot(air, starRay, sx - 0.42, sy + 0.50, 0.42, 0.42);
                    Dot(air, starRay, sx + 0.50, sy + 0.50, 0.42, 0.42);
                }
                return;
            }
            if (idlePhase == 2)
            {
                // Little rising pixel epiphany spark drifting smoothly overhead
                double p = (idleLocal % 28) / 27.0;
                if (p < 0.85)
                {
                    double fx = 8.4 + Math.Sin(tSec * 3.8) * 0.65;
                    double fy = 0.6 - p * 2.1;
                    Dot(air, IsMono ? InkBright : AgyGoldBrush, fx, fy, 0.55, 0.55);
                    Dot(air, IsMono ? InkMid : GlassLit, fx + 0.55, fy - 0.45, 0.36, 0.36);
                }
                return;
            }
            if (idlePhase == 3 && idleLocal >= 12 && idleLocal < 38)
            {
                // Cozy tiny yawn circle + relaxed breath bubble
                Dot(gear, EyePrimary, 5.18, 4.30 + GeminiEyeShiftY, 0.68, 0.52);
                double by = 0.8 - ((idleLocal - 12) / 26.0) * 1.4;
                Dot(air, IsMono ? InkMid : CloudDim, 8.9, by, 0.48, 0.48);
                return;
            }
            DrawIdleSparkle();
            if (idlePhase == 0 && idleLocal >= 36 && idleLocal < 55)
            {
                double frac = (idleLocal - 36) / 18.0;
                double cx = 0.5 + frac * 8.4;
                double cy = -1.2 + frac * 2.5 - Math.Sin(frac * Math.PI) * 1.5;
                Dot(air, IsMono ? InkBright : AgyGoldBrush, cx, cy, 0.52, 0.52);
                Dot(air, IsMono ? InkMid : GlassLit, cx - 0.55, cy + 0.14, 0.36, 0.36);
            }
        }

        void DrawIdleSparkle()
        {
            int phase = tick % 24;
            if (phase >= 18) return;
            double sx = 8.9, sy = 1.3;
            Brush core = IsMono ? InkBright : (phase < 8 ? SparkHot : EyeWhite);
            Brush rays = IsMono ? InkMid : Cloud;
            Dot(air, core, sx, sy, 0.5, 0.5);
            if (phase < 12)
            {
                Dot(air, rays, sx - 0.5, sy, 0.5, 0.5);
                Dot(air, rays, sx + 0.5, sy, 0.5, 0.5);
                Dot(air, rays, sx, sy - 0.5, 0.5, 0.5);
                Dot(air, rays, sx, sy + 0.5, 0.5, 0.5);
            }
        }

        // Thinking: clean trailing thought bubbles + drifting cloud with soft pulsing thoughts
        void DrawThoughtCloud(double tSec)
        {
            int pulse = (int)(tSec * 4.2) % 3;
            double drift = Math.Sin(tSec * 2.8) * 0.14;
            Brush cloudBg = IsMono ? MonoCaseBrush : Paper;
            Brush cloudRim = IsMono ? InkMid : AgyBlueBrush;
            Dot(air, cloudRim, 8.4, 0.6 + drift * 0.4, 0.5, 0.5);
            Dot(air, cloudRim, 9.1, -0.2 + drift * 0.7, 0.75, 0.75);
            Dot(air, cloudRim, 8.7, -2.6 + drift, 4.8, 2.2);
            Dot(air, cloudBg, 9.1, -2.25 + drift, 4.0, 1.5);

            Brush[] sparks = IsMono
                ? new[] { InkBright, InkMid, InkBright }
                : new[] { AgyGoldBrush, AgyEmeraldBrush, GlassLit };
            for (int d = 0; d < 3; d++)
            {
                double wave = Math.Max(0.0, Math.Sin(tSec * 4.5 - d * 0.9)) * 0.24;
                bool lit = d == pulse;
                Dot(air, lit ? sparks[d] : (IsMono ? InkDim : CloudDim), 9.6 + d * 1.15, -1.65 + drift - wave, 0.7, 0.7);
            }
        }

        void DrawCelebrationConfetti(double tSec)
        {
            double liftA = Math.Sin(tSec * 5.2) * 0.25;
            double liftB = -liftA;
            Brush c1 = IsMono ? InkBright : AgyCoralBrush;
            Brush c2 = IsMono ? InkMid : AgyEmeraldBrush;
            Brush c3 = IsMono ? InkBright : AgyGoldBrush;
            Brush c4 = IsMono ? InkMid : GlassLit;
            Brush c5 = IsMono ? InkDim : AgyBlueBrush;

            Dot(air, c1, 0.2, 1.2 + liftA, 0.45, 0.85);
            Dot(air, c1, 0.65, 1.6 + liftA, 0.45, 0.45);
            Dot(air, c2, 1.3, -0.7 + liftB, 1.0, 0.36);
            Dot(air, c2, 1.6, -1.0 + liftB, 0.36, 1.0);
            Dot(air, c3, 3.1, -1.4 + liftA, 0.45, 0.45);
            Dot(air, c3, 3.55, -1.0 + liftA, 0.45, 0.45);
            Dot(air, c4, 5.4, -1.6 + liftB, 0.55, 0.55);
            Dot(air, c5, 7.2, -1.1 + liftB, 0.45, 0.45);
            Dot(air, c5, 7.65, -1.5 + liftB, 0.45, 0.45);
            Dot(air, c3, 8.7, -0.6 + liftA, 0.9, 0.36);
            Dot(air, c3, 9.0, -0.9 + liftA, 0.36, 0.9);
            Dot(air, c1, 9.9, 0.8 + liftB, 0.45, 0.8);
            Dot(air, c1, 10.3, 1.2 + liftB, 0.45, 0.45);
        }

        void DrawLaptop(bool typing, double tSec)
        {
            double ox = -4.2;
            Dot(air, IsMono ? InkMid : Steel, ox, 1.8, 5.2, 6.2);
            Dot(air, IsMono ? MonoScreenBrush : ScreenGlow, ox + 0.85, 2.5, 3.5, 4.5);
            Dot(air, IsMono ? MonoCaseBrush : SteelDark, ox, 8.0, 6.4, 0.9);

            int written = tick / 5;
            Brush[] colors = IsMono
                ? new[] { InkBright, InkMid, InkDim, InkBright }
                : new[] { AgyBlueBrush, AgyCoralBrush, AgyEmeraldBrush, AgyGoldBrush };
            for (int row = 0; row < 4; row++)
            {
                int line = written - 3 + row;
                if (line < 0) continue;
                int seed = line * 7 + 3;
                int indent = seed % 3 == 0 ? 1 : 0;
                double width = Math.Min(1 + seed % 3.5, 3.5 - indent);
                if (row == 3 && typing) width = Math.Min(width, 1 + (tSec * 8.0) % Math.Max(1.0, width));
                Dot(air, colors[seed % colors.Length], ox + 1.0 + indent * 0.8, 2.8 + row * 0.95, width, 0.45);
            }
            if (typing && Math.Sin(tSec * 9.5) >= 0) Dot(air, IsMono ? InkBright : GlassLit, ox + 1.2, 6.3, 0.45, 0.45);
            if (typing)
            {
                double spark = (tSec * 1.8) % 1.0;
                Dot(air, IsMono ? InkBright : AgyEmeraldBrush, ox + 2.2 + Math.Sin(tSec * 5.0) * 0.35, 1.4 - spark * 1.4, 0.38, 0.38);
            }

            bool tapL = Math.Sin(tSec * 18.0) >= 0;
            Dot(air, ArmLeftUpper, 0.4, 5.0, 2.0, 0.9);
            Dot(air, ArmLeftLower, 0.4, 5.9, 0.9, typing && tapL ? 1.8 : 0.9);
            Dot(air, ArmLeftLower, 1.4, 5.9, 0.9, typing && !tapL ? 1.8 : 0.9);
        }

        void DrawMagnifier(double tSec)
        {
            double gx = 3.5 + Math.Sin(tSec * 1.75) * 2.8;
            double gy = -2.4 + Math.Sin(tSec * 3.5) * 0.22;
            Brush rim = IsMono ? InkBright : GlassLit;
            Brush handle = IsMono ? InkMid : AgyBlueBrush;
            Brush glint = IsMono ? InkMid : EyeWhite;
            Shape(air, rim, gx, gy,
                ".###.",
                "#...#",
                "#...#",
                ".###.");
            Dot(air, handle, gx + 4, gy + 3.8);
            Dot(air, handle, gx + 5, gy + 4.7);
            if (Math.Sin(tSec * 7.5) >= 0) Dot(air, glint, gx + 2, gy + 1.5, 1, 1);
        }

        // Reading: unmistakable open hardcover book with angled cream pages, dark center spine, bookmark ribbon,
        // dark printed ink lines, gripping paws on outer covers, and smooth flipping page corner
        void DrawBook(double tSec)
        {
            double bx = 0.25, by = 4.25;
            Brush cover = IsMono ? InkDim : SteelDark;
            Brush page = IsMono ? MonoScreenBrush : Paper;
            Brush pageShade = IsMono ? MonoCaseBrush : Cloud;
            Brush spine = IsMono ? InkBright : AgyBlueBrush;
            Brush ink = IsMono ? InkMid : Steel;
            Brush activeInk = IsMono ? InkBright : AgyBlueBrush;
            Brush ribbon = IsMono ? InkBright : AgyCoralBrush;

            // Open hardcover binding (angled stepped silhouette wider at covers, notched center spine)
            Dot(gear, cover, bx, by + 0.15, 5.15, 3.35);
            Dot(gear, cover, bx + 5.35, by + 0.15, 5.15, 3.35);
            Dot(gear, cover, bx + 4.75, by + 0.35, 1.0, 3.25);

            // Crisp cream left & right open pages with slight inner gutter shadow + top page lift
            Dot(gear, pageShade, bx + 0.45, by + 0.05, 4.45, 0.28);
            Dot(gear, pageShade, bx + 5.60, by + 0.05, 4.45, 0.28);
            Dot(gear, page, bx + 0.45, by + 0.25, 4.35, 2.95);
            Dot(gear, page, bx + 5.70, by + 0.25, 4.35, 2.95);

            // Deep central spine crease & dangling bookmark ribbon at bottom center
            Dot(gear, spine, bx + 4.95, by + 0.20, 0.60, 3.10);
            Dot(gear, ribbon, bx + 5.05, by + 3.30, 0.42, 0.78 + Math.Sin(tSec * 2.4) * 0.08);

            // Readable horizontal ink lines on both pages (highlights active row smoothly)
            int activeLine = (int)(tSec * 2.2) % 6;
            for (int r = 0; r < 3; r++)
            {
                double ly = by + 0.75 + r * 0.75;
                Dot(gear, activeLine == r ? activeInk : ink, bx + 0.95, ly, r == 2 ? 2.4 : 3.2, 0.30);
                Dot(gear, activeLine == r + 3 ? activeInk : ink, bx + 6.20, ly, r == 2 ? 2.5 : 3.2, 0.30);
            }

            // Gripping little paws holding the outer left & right covers
            double holdBob = Math.Sin(tSec * 3.0) * 0.08;
            Dot(gear, ArmLeftUpper, bx - 0.15, by + 1.05 + holdBob, 0.68, 1.25);
            Dot(gear, ArmRightUpper, bx + 9.97, by + 1.05 + holdBob, 0.68, 1.25);

            // Smooth flipping page leaf arcing right -> left across center spine
            double flipCycle = (tSec * 0.45) % 1.0;
            if (flipCycle < 0.38)
            {
                double p = flipCycle / 0.38;
                double leafX = bx + 8.3 - p * 6.2;
                double leafLift = Math.Sin(p * Math.PI) * 1.05;
                Dot(gear, IsMono ? InkBright : EyeWhite, leafX, by + 0.15 - leafLift, 0.85, 2.85);
                Dot(gear, ink, leafX + 0.2, by + 0.95 - leafLift, 0.45, 0.28);
            }
        }

        void DrawWaves(double tSec)
        {
            double beat = (tSec * 4.0) % 3.0;
            int active = (int)beat;
            Brush hot = IsMono ? InkBright : GlassLit;
            Brush cool = IsMono ? InkMid : AgyBlueBrush;
            for (int i = 0; i <= active; i++)
            {
                double sway = Math.Sin(tSec * 6.0 - i * 0.9) * 0.25;
                double h = 3.6 - i * 0.85 + sway;
                double top = 4.5 - h / 2;
                Dot(air, i == active ? hot : cool, -0.4 - i * 0.95, top, 0.75, h);
                Dot(air, i == active ? hot : cool, 10.6 + i * 0.95, top, 0.75, h);
            }
        }

        void DrawMouth(double tSec)
        {
            bool wide = Math.Sin(tSec * 16.0) >= 0;
            Dot(gear, EyePrimary, wide ? 5.12 : 5.19, wide ? 4.24 : 4.34, wide ? 0.86 : 0.72, wide ? 0.42 : 0.24);
            DrawSpeechDotsOnly(tSec);
        }

        void DrawSpeechDotsOnly(double tSec)
        {
            int t = tick / 3 % 4;
            double b0 = Math.Sin(tSec * 6.0) * 0.16;
            double b1 = Math.Sin(tSec * 6.0 - 1.0) * 0.16;
            double b2 = Math.Sin(tSec * 6.0 - 2.0) * 0.16;
            if (t >= 1) Dot(air, IsMono ? InkBright : EyeWhite, 10.3, 3.8 + b0);
            if (t >= 2) Dot(air, IsMono ? InkMid : GlassLit, 11.4, 2.9 + b1);
            if (t >= 3) Dot(air, IsMono ? InkDim : Blue, 12.5, 2.0 + b2);
        }

        void DrawHurtOverlay(bool compact)
        {
            double ey = (compact ? 3.85 : 3.05) + GeminiEyeShiftY;
            // Subtle "> <" wince eyes (no exclamation mark)
            Dot(gear, EyePrimary, 3.65, ey, 0.4, 0.35);
            Dot(gear, EyePrimary, 4.05, ey + 0.32, 0.45, 0.35);
            Dot(gear, EyePrimary, 3.65, ey + 0.64, 0.4, 0.35);

            Dot(gear, EyePrimary, 6.75, ey, 0.4, 0.35);
            Dot(gear, EyePrimary, 6.3, ey + 0.32, 0.45, 0.35);
            Dot(gear, EyePrimary, 6.75, ey + 0.64, 0.4, 0.35);
        }

        // ---- 5 New Antigravity-Native Reaction Scenes ----

        // Typing: animated mini keyboard under paws + bouncing "..." speech bubble
        void DrawTypingScene(double tSec)
        {
            Brush board = IsMono ? MonoCaseBrush : SteelDark;
            Brush key = IsMono ? InkMid : Cloud;
            Brush activeKey = IsMono ? InkBright : GlassLit;
            Dot(gear, board, 1.4, 6.2, 8.2, 1.4);
            int tap = (int)(tSec * 6.0) % 4;
            for (int i = 0; i < 4; i++)
            {
                bool down = i == tap;
                Dot(gear, down ? activeKey : key, 2.1 + i * 1.8, down ? 6.65 : 6.45, 1.1, 0.55);
            }
            // Little paws tapping smoothly alternately
            double pawSwing = Math.Sin(tSec * 19.0) * 0.26;
            Dot(gear, ArmLeftUpper, 1.6, 5.05 + pawSwing, 0.65, 0.9);
            Dot(gear, ArmRightUpper, 8.7, 5.05 - pawSwing, 0.65, 0.9);

            // Smooth bouncing typing dots bubble snug on top-right
            double bx = 8.7, by = -0.9;
            Dot(air, IsMono ? MonoCaseBrush : Paper, bx, by, 4.2, 2.0);
            for (int d = 0; d < 3; d++)
            {
                double lift = Math.Max(0.0, Math.Sin(tSec * 5.2 - d * 0.95)) * 0.34;
                Brush dotCol = d == 0 ? (IsMono ? InkBright : AgyGoldBrush)
                    : d == 1 ? (IsMono ? InkMid : AgyEmeraldBrush)
                    : (IsMono ? InkBright : GlassLit);
                Dot(air, dotCol, bx + 0.65 + d * 1.15, by + 0.72 - lift, 0.62, 0.62);
            }
        }

        // Terminal: dark shell window with ">_" prompt, scrolling streaming output lines (like Working), cursor, and rising spark
        void DrawTerminal(double tSec)
        {
            double tx = -4.3;
            Dot(air, IsMono ? InkMid : SteelDark, tx, 1.7, 5.4, 6.4);
            Dot(air, IsMono ? MonoScreenBrush : DarkScreen, tx + 0.45, 2.2, 4.5, 5.4);
            // Tiny coral / gold / emerald window header dots
            Dot(air, IsMono ? InkBright : AgyCoralBrush, tx + 0.75, 2.45, 0.45, 0.45);
            Dot(air, IsMono ? InkMid : AgyGoldBrush, tx + 1.4, 2.45, 0.45, 0.45);
            Dot(air, IsMono ? InkDim : AgyEmeraldBrush, tx + 2.05, 2.45, 0.45, 0.45);

            // Scrolling shell command & log rows matching DrawLaptop's streaming code feel
            int written = (int)(tSec * 2.5);
            Brush prompt = IsMono ? InkBright : AgyEmeraldBrush;
            Brush[] colors = IsMono
                ? new[] { InkBright, InkMid, InkDim, InkBright }
                : new[] { AgyEmeraldBrush, Cloud, AgySkyBrush, AgyGoldBrush };
            for (int row = 0; row < 4; row++)
            {
                int line = written - 3 + row;
                if (line < 0) continue;
                int seed = line * 5 + 7;
                bool isCmd = seed % 3 == 0;
                double ry = 3.25 + row * 0.95;
                if (isCmd) Dot(air, prompt, tx + 0.75, ry + 0.05, 0.36, 0.36);
                double startX = isCmd ? (tx + 1.35) : (tx + 0.85);
                double maxW = isCmd ? 2.9 : 3.4;
                double width = Math.Min(1.0 + (seed % 4) * 0.65, maxW);
                if (row == 3)
                {
                    double frac = (tSec * 2.5) % 1.0;
                    width = Math.Max(0.45, width * Math.Min(1.0, frac * 1.4));
                }
                Dot(air, colors[seed % colors.Length], startX, ry, width, 0.42);
            }
            if (Math.Sin(tSec * 10.5) >= 0) Dot(air, prompt, tx + 3.9, 6.25, 0.52, 0.52);

            double spark = (tSec * 1.8) % 1.0;
            Dot(air, IsMono ? InkBright : AgyEmeraldBrush, tx + 2.3 + Math.Sin(tSec * 5.0) * 0.35, 1.3 - spark * 1.3, 0.38, 0.38);

            bool tapL = Math.Sin(tSec * 18.0) >= 0;
            Dot(air, ArmLeftUpper, 0.5, 5.0, 1.8, 0.85);
            Dot(air, ArmLeftLower, 0.5, 5.85, 0.8, tapL ? 1.55 : 0.85);
            Dot(air, ArmLeftLower, 1.45, 5.85, 0.8, !tapL ? 1.55 : 0.85);
        }

        // Browsing: floating pixel globe with smooth sweep + orbiting satellite beacon
        void DrawBrowserGlobe(double tSec)
        {
            double gx = 8.6, gy = -1.0 + Math.Sin(tSec * 2.2) * 0.12;
            Brush ring = IsMono ? InkBright : GlassLit;
            Brush lat = IsMono ? InkMid : AgyBlueBrush;
            Shape(air, ring, gx, gy,
                ".###.",
                "#...#",
                "#...#",
                ".###.");
            Dot(air, lat, gx + 1, gy + 1.5, 3, 0.45);
            double sweep = 1.6 + Math.Sin(tSec * 3.0) * 0.95;
            Dot(air, IsMono ? InkBright : AgyGoldBrush, gx + sweep, gy + 0.5, 0.65, 3.0);
            double satA = tSec * 2.5;
            Dot(air, IsMono ? InkBright : AgyEmeraldBrush, gx + 2.2 + Math.Cos(satA) * 2.6, gy + 1.8 + Math.Sin(satA) * 1.4, 0.44, 0.44);
        }

        public static int ResolveOrbCount(int activeSessions)
        {
            if (activeSessions <= 0) return 3;
            return Math.Min(8, activeSessions);
        }

        // Multitasking: 3D depth-sorted task orbs orbiting smoothly behind and in front of Agy
        void DrawMultitaskingJuggle(double tSec)
        {
            double sway = Math.Sin(tSec * 12.0) * 0.35;
            Dot(gear, ArmLeftUpper, 1.0, 3.85 - sway, 0.55, 1.0);
            Dot(gear, ArmLeftLower, 1.5, 4.4, 0.5, 0.6);
            Dot(gear, ArmRightLower, 9.45, 3.85 + sway, 0.55, 1.0);
            Dot(gear, ArmRightUpper, 8.95, 4.4, 0.5, 0.6);

            int count = Math.Max(2, ResolveOrbCount(activeSessionCount));
            double orbSize = count >= 6 ? 0.9 : 1.05;
            Brush[] orbColors = IsMono
                ? new[] { InkBright, InkMid }
                : new[] { AgyGoldBrush, AgyEmeraldBrush, GlassLit, AgyVioletBrush, AgyCoralBrush, AgyBlueBrush, AgyTealBrush, EyeWhite };

            for (int i = 0; i < count; i++)
            {
                double a = tSec * 2.9 + i * (Math.PI * 2.0 / count);
                double depth = Math.Sin(a);
                Canvas layer = depth >= 0 ? air : behind;
                double scale = depth >= 0 ? 1.06 : 0.78;
                double sz = orbSize * scale;
                double ox = 5.1 + Math.Cos(a) * 4.05;
                double oy = -0.35 + depth * 1.55;
                Dot(layer, orbColors[i % orbColors.Length], ox, oy, sz, sz);
                double pa = a - 0.32;
                double pDepth = Math.Sin(pa);
                Dot(pDepth >= 0 ? air : behind, IsMono ? InkDim : AgyOrbitDim, 5.2 + Math.Cos(pa) * 4.05, -0.28 + pDepth * 1.55, 0.42 * scale, 0.42 * scale);
            }
        }

        // Background: chat finished, live server / daemon still humming calmly beside mascot
        void DrawBackgroundServer(double tSec)
        {
            double sx = 9.0, sy = 0.6;
            Dot(air, IsMono ? MonoCaseBrush : Paper, sx, sy, 3.8, 4.6);
            Dot(air, IsMono ? InkMid : SteelDark, sx + 0.35, sy + 0.4, 3.1, 1.5);
            Dot(air, IsMono ? InkMid : SteelDark, sx + 0.35, sy + 2.5, 3.1, 1.5);
            bool beat = Math.Sin(tSec * 4.0) >= 0;
            Dot(air, beat ? (IsMono ? InkBright : AgyEmeraldBrush) : (IsMono ? InkDim : AgyTealBrush), sx + 0.8, sy + 0.85, 0.65, 0.65);
            Dot(air, !beat ? (IsMono ? InkBright : GlassLit) : (IsMono ? InkDim : AgyBlueBrush), sx + 0.8, sy + 2.95, 0.65, 0.65);
            double bw = 1.0 + 0.35 * (0.5 + 0.5 * Math.Sin(tSec * 3.0));
            Dot(air, IsMono ? InkBright : Cloud, sx + 1.9, sy + 1.0, bw, 0.35);
            Dot(air, IsMono ? InkMid : Cloud, sx + 1.9, sy + 3.1, 1.35 - 0.25 * (bw - 1.0), 0.35);
        }

        // Delegating: synchronized alternating packet throws into twin subagent worker cards (seamless continuous loop)
        void DrawDelegatingDispatch(double tSec)
        {
            double cycle = (tSec * 1.45) % 2.0;
            bool upper = cycle < 1.0;
            double frac = cycle - Math.Floor(cycle);
            double eased = 0.5 - 0.5 * Math.Cos(Math.PI * frac);
            double throwWave = Math.Sin(frac * Math.PI);

            Dot(gear, ArmLeftUpper, 1.5, 4.8, 0.5, 1.0);
            Dot(gear, ArmLeftLower, 1.1, 5.4, 0.5, 0.5);
            Dot(gear, ArmRightUpper, 8.7, 4.2 - throwWave * 0.35, 1.1, 0.65);

            double nx = 9.5;
            Brush frame = IsMono ? MonoCaseBrush : Paper;
            Brush slot = IsMono ? InkMid : SteelDark;
            for (int row = 0; row < 2; row++)
            {
                double ny = row == 0 ? 0.1 : 3.4;
                Dot(air, slot, nx, ny, 4.1, 2.6);
                Dot(air, frame, nx + 0.35, ny + 0.35, 3.4, 1.9);
                bool receiving = (row == 0) == upper && frac > 0.68;
                bool active = (row == 0) == upper;
                Brush badge = row == 0
                    ? (IsMono ? InkBright : AgyGoldBrush)
                    : (IsMono ? InkMid : AgyVioletBrush);
                Dot(air, badge, nx + 0.7, ny + 0.7, 0.65, 0.65);
                Dot(air, receiving ? (IsMono ? InkBright : AgyEmeraldBrush) : (active ? (IsMono ? InkBright : GlassLit) : (IsMono ? InkDim : CloudDim)), nx + 1.6, ny + 0.8, 1.5, 0.45);
                Dot(air, IsMono ? InkDim : AgyEmeraldBrush, nx + 0.7, ny + 1.55, 2.1, 0.38);
            }

            if (frac < 0.88)
            {
                double u = frac / 0.88;
                double eu = 0.5 - 0.5 * Math.Cos(Math.PI * u);
                double arc = Math.Sin(u * Math.PI) * 0.95;
                double pxP = 8.9 + eu * 1.45;
                double pyP = 4.2 + (upper ? -2.85 : 0.25) * eu - arc;
                Dot(air, IsMono ? InkBright : AgyGoldBrush, pxP, pyP, 0.62, 0.62);
                if (u > 0.12)
                    Dot(air, IsMono ? InkMid : GlassLit, pxP - 0.36, pyP + 0.12, 0.34, 0.34);
            }
        }

        // Error: glitch squint eyes + pulsing Coral Red exclamation mark (clean, no bolts)
        void DrawErrorGlitchFace()
        {
            Brush col = IsMono ? InkBright : EyeWhite;
            double dy = GeminiEyeShiftY;
            Dot(gear, col, 3.55, 2.95 + dy, 0.45, 0.35);
            Dot(gear, col, 4.0, 3.3 + dy, 0.45, 0.35);
            Dot(gear, col, 3.55, 3.65 + dy, 0.45, 0.35);

            Dot(gear, col, 6.85, 2.95 + dy, 0.45, 0.35);
            Dot(gear, col, 6.4, 3.3 + dy, 0.45, 0.35);
            Dot(gear, col, 6.85, 3.65 + dy, 0.45, 0.35);
        }

        void DrawErrorLightning(double tSec)
        {
            if (Math.Sin(tSec * 9.0) < -0.35) return;
            Brush mark = IsMono ? InkBright : ErrorRedBrush;
            double mx = ShowNewYearsCap ? 8.8 : 5.0;
            double my = ShowNewYearsCap ? -2.2 : -3.4;
            Dot(air, mark, mx, my, 1.0, 2.2);
            Dot(air, mark, mx, my + 2.6, 1.0, 0.85);
        }

        void DrawPressSparkle()
        {
            double dy = (6 - Math.Min(6, pressTicks)) * 0.14;
            Brush leftStar = IsMono ? InkBright : Spark;
            Brush rightStar = IsMono ? InkMid : GlassLit;
            double lx = ShowNewYearsCap ? 0.55 : 1.55;
            // Left kinetic 4-point pixel star
            Dot(air, leftStar, lx, -0.75 - dy, 0.38, 1.08);
            Dot(air, leftStar, lx - 0.35, -0.40 - dy, 1.08, 0.38);
            // Right kinetic 4-point pixel star (snug to shoulders/head, clear of headphones)
            Dot(air, rightStar, 9.05, -0.85 - dy, 0.38, 1.08);
            Dot(air, rightStar, 8.70, -0.50 - dy, 1.08, 0.38);
            if (pressTicks >= 4)
            {
                Dot(air, IsMono ? InkMid : AgyGoldBrush, lx + 0.80, 0.15 - dy * 0.5, 0.35, 0.35);
                Dot(air, IsMono ? InkBright : SparkHot, 8.15, 0.05 - dy * 0.5, 0.35, 0.35);
            }
        }

        void DrawEighthNote(Canvas layer, Brush fill, double x, double y)
        {
            Dot(layer, fill, x, y, 0.38, 1.25);
            Dot(layer, fill, x + 0.38, y, 0.55, 0.4);
            Dot(layer, fill, x - 0.32, y + 1.0, 0.72, 0.46);
        }

        void DrawDanceNotes(double tSec)
        {
            double liftA = (0.5 + 0.5 * Math.Sin(tSec * 4.5)) * 0.84;
            double liftB = (0.5 + 0.5 * Math.Sin(tSec * 4.5 + Math.PI)) * 0.84;
            Brush leftCol = IsMono ? InkBright : AgyGoldBrush;
            Brush rightCol = IsMono ? InkMid : GlassLit;
            DrawEighthNote(air, leftCol, 0.65, 0.9 - liftA);
            DrawEighthNote(air, rightCol, 9.25, 0.5 - liftB);
        }

        void DrawHeadphones(bool compact)
        {
            double yBase = compact ? 1.4 : (IsGemini ? 1.25 : -0.45);
            Brush frameCol = IsMono ? InkMid : Steel;
            Brush cushionCol = IsMono ? MonoScreenBrush : Paper;
            Brush accentCol = IsMono ? InkBright : GlassLit;

            var mask = MascotCore.HeadphonesMask;
            for (int r = 0; r < mask.Length; r++)
            {
                string row = mask[r];
                for (int c = 0; c < row.Length; c++)
                {
                    char ch = row[c];
                    if (ch == '.') continue;
                    Brush fill = ch == 'A' ? accentCol : (ch == 'C' ? cushionCol : frameCol);
                    bool hasRight = c + 1 < row.Length && row[c + 1] == ch;
                    bool hasBottom = r + 1 < mask.Length && mask[r + 1][c] == ch;
                    Dot(gear, fill, c * 0.5, yBase + r * 0.5, 0.5 + (hasRight ? 0.03 : 0.0), 0.5 + (hasBottom ? 0.03 : 0.0));
                }
            }
        }

        void DrawMusicNotes(bool compact, double tSec)
        {
            double lift1 = (0.5 + 0.5 * Math.Sin(tSec * 4.2)) * 0.82;
            double lift2 = (0.5 + 0.5 * Math.Sin(tSec * 4.2 + Math.PI)) * 0.82;

            Brush c1 = IsMono ? InkBright : GlassLit;
            Brush c2 = IsMono ? InkMid : AgyGoldBrush;

            // Left beamed double-note (♫) — tight to headphones (steps clear when wearing New Year's cap)
            double lx = (compact ? -0.25 : 0.25) - (ShowNewYearsCap && !compact ? 0.55 : 0.0);
            double ly = (compact ? 0.95 : -0.05) - lift1;
            Dot(air, c1, lx, ly, 1.75, 0.38);
            Dot(air, c1, lx, ly + 0.38, 0.38, 0.95);
            Dot(air, c1, lx + 1.37, ly + 0.38, 0.38, 0.95);
            Dot(air, c1, lx - 0.32, ly + 1.1, 0.72, 0.46);
            Dot(air, c1, lx + 1.05, ly + 1.1, 0.72, 0.46);

            // When Sleeping (compact), skip the right note so floating Zzz on the right never overlaps
            if (!compact)
                DrawEighthNote(air, c2, 9.15, -0.25 - lift2);
        }

        void DrawZzz(double tSec)
        {
            int t = tick / 10 % 4;
            double drift1 = Math.Sin(tSec * 2.2) * 0.22;
            double drift2 = Math.Cos(tSec * 2.2) * 0.28;
            if (t >= 1) Shape(air, IsMono ? InkDim : CloudDim, 8.6, -1.1 - drift1, "###", "..#", ".#.", "###");
            if (t >= 2) Shape(air, IsMono ? InkBright : GlassLit, 11.4, -2.5 - drift2, "####", "..#.", ".#..", "####");
        }

        void DrawBang(double tSec)
        {
            if (Math.Sin(tSec * 7.8) < -0.45) return;
            double pop = Math.Sin(tSec * 12.0) * 0.14;
            Brush b = IsMono ? InkBright : Amber;
            double bx = ShowNewYearsCap ? 8.6 : 5.0;
            double by = ShowNewYearsCap ? -2.0 : -2.3;
            Dot(air, b, bx, by + pop, 1, 2.2);
            Dot(air, b, bx, by + 2.6 + pop, 1, 0.85);
        }

        void DrawQuestion(double tSec)
        {
            if (Math.Sin(tSec * 5.0) < -0.55) return;
            double bob = Math.Sin(tSec * 3.8) * 0.18;
            Brush b = IsMono ? InkBright : GlassLit;
            double qx = ShowNewYearsCap ? 7.8 : 4.0;
            double qy = ShowNewYearsCap ? -2.2 : -2.3;
            Shape(air, b, qx, qy + bob,
                ".##.",
                "...#",
                "..#.");
            Dot(air, b, qx + 2.0, qy + 2.8 + bob);
        }

        void DrawNewYearsCap(bool compact, bool leftHop, bool rightHop, bool lively, double tSec)
        {
            double xBase = leftHop ? -0.18 : (rightHop ? 0.18 : 0.0);
            double yBase = MascotCore.GetNewYearsCapY(SkinName, compact);
            double swayAmp = lively ? 0.16 : 0.06;
            double tipDx = Math.Sin(tSec * (lively ? 6.0 : 2.1)) * swayAmp;
            double pomDy = lively ? -Math.Abs(Math.Sin(tSec * 5.5)) * 0.20 : Math.Cos(tSec * 2.1) * 0.05;

            Brush redCol = IsMono ? InkMid : NewYearRedBrush;
            Brush shadeCol = IsMono ? InkDim : NewYearShadeBrush;
            Brush brimTopCol = IsMono ? InkBright : EyeWhite;
            Brush brimBotCol = IsMono ? InkMid : EyeSoftSilver;
            Brush pomCol = IsMono ? InkBright : EyeWhite;
            Brush goldCol = IsMono ? InkBright : AgyGoldBrush;

            var mask = IsGemini ? MascotCore.GeminiNewYearsCapMask : MascotCore.NewYearsCapMask;
            for (int r = 0; r < mask.Length; r++)
            {
                string row = mask[r];
                for (int c = 0; c < row.Length; c++)
                {
                    char ch = row[c];
                    if (ch == '.') continue;
                    Brush fill = ch == 'R' ? redCol
                        : ch == 'S' ? shadeCol
                        : ch == 'W' ? brimTopCol
                        : ch == 'F' ? brimBotCol
                        : ch == 'G' ? goldCol
                        : pomCol;

                    double ox = ch == 'P' ? tipDx * 1.35 : (r <= 1 ? tipDx * (1.0 - r * 0.4) : 0.0);
                    double oy = ch == 'P' ? pomDy : (r == 0 ? pomDy * 0.35 : 0.0);
                    bool hasRight = c + 1 < row.Length && row[c + 1] == ch;
                    bool hasBottom = r + 1 < mask.Length && mask[r + 1][c] == ch;
                    Dot(gear, fill, xBase + c * 0.5 + ox, yBase + r * 0.5 + oy, 0.5 + (hasRight ? 0.03 : 0.0), 0.5 + (hasBottom ? 0.03 : 0.0));
                }
            }
        }

        void DrawIdleSnow(double tSec, bool softenForeground)
        {
            for (int i = 0; i < MascotCore.IdleSnowFlakeCount; i++)
            {
                var f = MascotCore.SampleIdleSnowFlake(i, tSec);
                if (f.Alpha <= 0.02) continue;
                Canvas layer = f.Background ? behind : air;
                double alpha = (!f.Background && softenForeground) ? f.Alpha * 0.72 : f.Alpha;
                Brush col = IsLight
                    ? (f.Background ? SnowSlateBrush : EyeSoftSilver)
                    : (IsDark
                        ? (f.Background ? InkDim : (f.Star ? InkBright : InkMid))
                        : (f.Background ? SnowSlateBrush : (f.Star ? SnowBrightBrush : SnowIceBrush)));
                if (f.Star)
                {
                    Dot(layer, col, f.X - f.Size * 0.55, f.Y, f.Size * 1.75, f.Size * 0.55, alpha);
                    Dot(layer, col, f.X + f.Size * 0.05, f.Y - f.Size * 0.55, f.Size * 0.55, f.Size * 1.75, alpha);
                }
                else
                {
                    Dot(layer, col, f.X, f.Y, f.Size, f.Size, alpha);
                }
            }
        }

        void DrawLowUsageFaceAndSweat(bool compact, bool shiftedLeft, bool drawMouth, double gx, double gy, bool closed)
        {
            double eyeShiftX = shiftedLeft ? -0.25 : 0.0;
            double dyGem = GeminiEyeShiftY;
            double eyeY = (compact ? 4.15 : 3.45) + dyGem;
            double mouthY = (compact ? 5.05 : 4.45) + dyGem;
            if (closed)
            {
                DrawShutEyes(3.90 + eyeShiftX, (compact ? 4.15 : 3.45) + 0.22, 6.22 + eyeShiftX, (compact ? 4.15 : 3.45) + 0.22);
            }
            else
            {
                Dot(gear, EyePrimary, 3.90 + eyeShiftX, eyeY, 0.82, 0.52);
                Dot(gear, EyePrimary, 6.22 + eyeShiftX, eyeY, 0.82, 0.52);
                DrawPupilDot(3.90 + eyeShiftX, eyeY, 0.82, 0.52, gx, gy, 0.27, 0.05, 0.04, EyePupil);
                DrawPupilDot(6.22 + eyeShiftX, eyeY, 0.82, 0.52, gx, gy, 0.27, 0.05, 0.04, EyePupil);
            }
            if (drawMouth && !compact)
                Dot(gear, EyePrimary, 5.15 + eyeShiftX, mouthY, 0.72, 0.25);

            // Falling pixel sweat drop on right temple (clear of body, headphones ear cups, and battery)
            int drop = tick % 12;
            if (drop < 9)
            {
                double dy = drop * 0.14;
                double sy = (compact ? 3.25 : 2.15 + dyGem) + dy;
                Dot(air, IsMono ? InkBright : GlassLit, 7.45 + eyeShiftX, sy, 0.36, 0.52);
                Dot(air, IsMono ? InkMid : LightPaper, 7.45 + eyeShiftX, sy - 0.16, 0.36, 0.22);
            }
        }

        void DrawLowUsageScene(bool drawFace, double gx, double gy, bool closed)
        {
            Dot(gear, ArmLeftUpper, 1.5, 5.0, 0.5, 1.0);
            Dot(gear, ArmLeftLower, 1.1, 5.6, 0.5, 0.5);
            Dot(gear, ArmRightUpper, 9.0, 5.0, 0.5, 1.0);
            Dot(gear, ArmRightLower, 9.4, 5.6, 0.5, 0.5);

            if (drawFace)
                DrawLowUsageFaceAndSweat(false, false, true, gx, gy, closed);

            // Floating 1-bar blinking battery [■□□] + 5H / WK / 5+W indicator clearly outside body & headphones
            double bx = 9.8, by = -0.1;
            Brush shellCol = IsMono ? InkMid : Steel;
            Brush bgCol = IsMono ? MonoScreenBrush : Paper;
            Brush warnCol = IsMono ? InkBright : Amber;
            Dot(air, shellCol, bx, by, 4.0, 2.1);
            Dot(air, shellCol, bx + 4.0, by + 0.5, 0.42, 1.1);
            Dot(air, bgCol, bx + 0.36, by + 0.36, 3.28, 1.38);
            if (tick % 8 < 5)
                Dot(air, warnCol, bx + 0.58, by + 0.56, 0.84, 0.98);
            Dot(air, IsMono ? InkDim : SteelDark, bx + 1.62, by + 0.56, 0.76, 0.98);
            Dot(air, IsMono ? InkDim : SteelDark, bx + 2.58, by + 0.56, 0.76, 0.98);

            DrawQuotaScopeBadge(bx + 0.15, by - 2.05, LimitScope);
        }

        void DrawQuotaExhaustedScene(bool drawFace)
        {
            Dot(gear, ArmLeftUpper, 1.6, 5.4, 0.5, 0.9);
            Dot(gear, ArmLeftLower, 1.2, 6.0, 0.5, 0.45);
            Dot(gear, ArmRightUpper, 8.9, 5.4, 0.5, 0.9);
            Dot(gear, ArmRightLower, 9.3, 6.0, 0.5, 0.45);

            if (drawFace)
            {
                double dyGem = GeminiEyeShiftY;
                if (tick % 14 < 12)
                {
                    Dot(gear, EyePrimary, 3.90, 3.72 + dyGem, 0.82, 0.28);
                    Dot(gear, EyePrimary, 6.22, 3.72 + dyGem, 0.82, 0.28);
                }
                Dot(gear, EyePrimary, 5.2, 4.55 + dyGem, 0.62, 0.24);
            }

            Dot(air, IsLight ? LightShadowBrush : AgyShadowBrush, 2.4, 8.75, 6.2, 0.4);

            // Empty blinking battery [□□□] with inner 'X' clearly outside slumped body & headphones
            double bx = 9.8, by = 0.2;
            bool pulseOn = tick % 8 < 5;
            Brush rimCol = pulseOn ? (IsMono ? InkBright : ErrorRedBrush) : (IsMono ? InkDim : SteelDark);
            Brush bgCol = IsMono ? MonoScreenBrush : Paper;
            Dot(air, rimCol, bx, by, 4.0, 2.1);
            Dot(air, rimCol, bx + 4.0, by + 0.5, 0.42, 1.1);
            Dot(air, bgCol, bx + 0.36, by + 0.36, 3.28, 1.38);
            if (pulseOn)
            {
                Dot(air, rimCol, bx + 1.50, by + 0.66, 0.36, 0.36);
                Dot(air, rimCol, bx + 2.10, by + 0.66, 0.36, 0.36);
                Dot(air, rimCol, bx + 1.80, by + 0.92, 0.36, 0.36);
                Dot(air, rimCol, bx + 1.50, by + 1.16, 0.36, 0.36);
                Dot(air, rimCol, bx + 2.10, by + 1.16, 0.36, 0.36);
            }
            DrawQuotaScopeBadge(bx + 0.15, by - 2.05, LimitScope);

            // Flipping pixel hourglass (waiting for quota reset) clearly left of body & headphones
            double hx = -2.5, hy = 0.8;
            Brush hCol = IsMono ? InkMid : Steel;
            Brush sandCol = IsMono ? InkBright : AgyGoldBrush;
            Dot(air, hCol, hx, hy, 2.0, 0.34);
            Dot(air, hCol, hx + 0.32, hy + 0.34, 1.36, 0.55);
            Dot(air, hCol, hx + 0.68, hy + 0.89, 0.64, 0.38);
            Dot(air, hCol, hx + 0.32, hy + 1.27, 1.36, 0.55);
            Dot(air, hCol, hx, hy + 1.82, 2.0, 0.34);
            if (tick % 6 < 3) Dot(air, sandCol, hx + 0.65, hy + 0.42, 0.7, 0.38);
            else Dot(air, sandCol, hx + 0.65, hy + 1.40, 0.7, 0.38);
        }

        void DrawQuotaScopeBadge(double ox, double oy, QuotaLimitScope scope)
        {
            QuotaLimitScope eff = scope == QuotaLimitScope.None ? ((tick / 16) % 2 == 0 ? QuotaLimitScope.FiveHour : QuotaLimitScope.Weekly) : scope;
            Brush col;
            string[] glyphs;
            if (eff == QuotaLimitScope.Weekly)
            {
                col = IsMono ? InkBright : AgyGoldBrush;
                glyphs = new[] { "W", "K" };
            }
            else if (eff == QuotaLimitScope.Both)
            {
                col = IsMono ? InkBright : AgyCoralBrush;
                glyphs = new[] { "5", "+", "W" };
            }
            else
            {
                col = IsMono ? InkBright : GlassLit;
                glyphs = new[] { "5", "H" };
            }

            const double s = 0.32;
            double x = ox;
            for (int g = 0; g < glyphs.Length; g++)
            {
                string[] rows = MiniGlyphRows(glyphs[g]);
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        if (rows[r][c] == '#')
                            Dot(air, col, x + c * s, oy + r * s, s, s);
                x += (rows[0].Length + 1) * s;
            }
        }

        static string[] MiniGlyphRows(string ch)
        {
            switch (ch)
            {
                case "5": return new[] { "###", "#..", "###", "..#", "###" };
                case "H": return new[] { "#.#", "#.#", "###", "#.#", "#.#" };
                case "W": return new[] { "#...#", "#...#", "#.#.#", "##.##", "#...#" };
                case "K": return new[] { "#.#", "#.#", "##.", "#.#", "#.#" };
                case "+": return new[] { "...", ".#.", "###", ".#.", "..." };
                default: return new[] { "###" };
            }
        }

        static Brush Frozen(Color c)
        {
            uint key = ((uint)c.A << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
            lock (BrushCacheLock)
            {
                Brush cached;
                if (FrozenBrushCache.TryGetValue(key, out cached))
                    return cached;
                var b = new SolidColorBrush(c);
                b.Freeze();
                FrozenBrushCache[key] = b;
                return b;
            }
        }
    }
}
