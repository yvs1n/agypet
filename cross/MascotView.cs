using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Threading;

namespace AgyPet
{
    // Avalonia port of Mascot.cs sharing 100% of MascotCore pixel art, moods, leg-hop dance,
    // working/idle multi-press wince, cursor-following Idle gaze, and dynamic 2..8 session orbs.
    public class MascotView : Canvas
    {
        public const string ClassicSkin = MascotCore.ClassicSkin;
        public const string DarkSkin = MascotCore.DarkSkin;
        public const string LightSkin = MascotCore.LightSkin;
        public const string GeminiSkin = MascotCore.GeminiSkin;

        static readonly IBrush EyeDark = PetTheme.FrozenRgb(0x0B, 0x12, 0x20);
        static readonly IBrush EyeWhite = PetTheme.FrozenRgb(0xF8, 0xFA, 0xFC);
        static readonly IBrush EyeSoftSilver = PetTheme.FrozenRgb(0xCB, 0xD5, 0xE1);
        static readonly IBrush LightPaper = PetTheme.FrozenRgb(0xE2, 0xE8, 0xF0);
        static readonly IBrush Cloud = PetTheme.FrozenRgb(0xE2, 0xE8, 0xF0);
        static readonly IBrush CloudDim = PetTheme.FrozenRgb(0x64, 0x74, 0x8B);
        static readonly IBrush Steel = PetTheme.FrozenRgb(0x94, 0xA3, 0xB8);
        static readonly IBrush SteelDark = PetTheme.FrozenRgb(0x3F, 0x4A, 0x5C);
        static readonly IBrush DarkCase = PetTheme.FrozenRgb(0x27, 0x27, 0x2A);
        static readonly IBrush DarkScreen = PetTheme.FrozenRgb(0x18, 0x18, 0x1B);
        static readonly IBrush ScreenGlow = PetTheme.FrozenRgb(0xE2, 0xE8, 0xF0);
        static readonly IBrush GlassLit = PetTheme.FrozenRgb(0x38, 0xBD, 0xF8);
        static readonly IBrush Spark = PetTheme.FrozenRgb(0xFF, 0xD2, 0x4A);
        static readonly IBrush SparkHot = PetTheme.FrozenRgb(0xFF, 0xF6, 0xD6);
        static readonly IBrush Amber = PetTheme.FrozenRgb(0xF5, 0x9E, 0x0B);
        static readonly IBrush Blue = PetTheme.FrozenRgb(0x38, 0xBD, 0xF8);
        static readonly IBrush Paper = PetTheme.FrozenRgb(0x0F, 0x17, 0x2A);

        static readonly IBrush AgyBlueBrush = PetTheme.FrozenRgb(MascotCore.AgyBlueCore.R, MascotCore.AgyBlueCore.G, MascotCore.AgyBlueCore.B);
        static readonly IBrush AgyTealBrush = PetTheme.FrozenRgb(MascotCore.AgyTeal.R, MascotCore.AgyTeal.G, MascotCore.AgyTeal.B);
        static readonly IBrush AgyGoldBrush = PetTheme.FrozenRgb(MascotCore.AgyGold.R, MascotCore.AgyGold.G, MascotCore.AgyGold.B);
        static readonly IBrush AgyCoralBrush = PetTheme.FrozenRgb(MascotCore.AgyCoral.R, MascotCore.AgyCoral.G, MascotCore.AgyCoral.B);
        static readonly IBrush AgyEmeraldBrush = PetTheme.FrozenRgb(MascotCore.AgyLime.R, MascotCore.AgyLime.G, MascotCore.AgyLime.B);
        static readonly IBrush AgyVioletBrush = PetTheme.FrozenRgb(MascotCore.AgyViolet.R, MascotCore.AgyViolet.G, MascotCore.AgyViolet.B);
        static readonly IBrush AgyOrbitDim = PetTheme.FrozenRgb(0x94, 0xA3, 0xB8);
        static readonly IBrush AgyShadowBrush = PetTheme.FrozenArgb(0x88, 0x07, 0x07, 0x09);
        static readonly IBrush LightShadowBrush = PetTheme.FrozenArgb(0x66, 0xF4, 0xF4, 0xF5);
        static readonly IBrush ErrorRedBrush = PetTheme.FrozenRgb(0xEF, 0x44, 0x44);
        static readonly IBrush NewYearRedBrush = PetTheme.FrozenRgb(0xDC, 0x26, 0x26);
        static readonly IBrush NewYearShadeBrush = PetTheme.FrozenRgb(0x99, 0x1B, 0x1B);
        static readonly IBrush SnowBrightBrush = PetTheme.FrozenRgb(0xF8, 0xFA, 0xFC);
        static readonly IBrush SnowIceBrush = PetTheme.FrozenRgb(0xBA, 0xE6, 0xFD);
        static readonly IBrush SnowSlateBrush = PetTheme.FrozenRgb(0x94, 0xA3, 0xB8);
        static readonly IBrush MonoBright = PetTheme.FrozenRgb(0xF4, 0xF4, 0xF5);
        static readonly IBrush MonoMid = PetTheme.FrozenRgb(0xA1, 0xA1, 0xAA);
        static readonly IBrush MonoDim = PetTheme.FrozenRgb(0x52, 0x52, 0x5B);
        static readonly IBrush LightMonoBright = PetTheme.FrozenRgb(0x0B, 0x0B, 0x0A);
        static readonly IBrush LightMonoMid = PetTheme.FrozenRgb(0x5E, 0x5E, 0x55);
        static readonly IBrush LightMonoDim = PetTheme.FrozenRgb(0xAD, 0xAD, 0xA4);
        static readonly IBrush LightCase = PetTheme.FrozenRgb(0xD8, 0xD8, 0xD5);
        static readonly IBrush LightScreen = PetTheme.FrozenRgb(0xE7, 0xE7, 0xE4);

        IBrush InkBright { get { return IsLight ? LightMonoBright : MonoBright; } }
        IBrush InkMid { get { return IsLight ? LightMonoMid : MonoMid; } }
        IBrush InkDim { get { return IsLight ? LightMonoDim : MonoDim; } }
        IBrush MonoCaseBrush { get { return IsLight ? LightCase : DarkCase; } }
        IBrush MonoScreenBrush { get { return IsLight ? LightScreen : DarkScreen; } }
        bool IsMono { get { return IsDark || IsLight; } }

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
        int hurtTicks, pressTicks, danceTicks, clickStreak;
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
        bool IsDark { get { return SkinName == DarkSkin; } }
        bool IsLight { get { return SkinName == LightSkin; } }
        bool IsGemini { get { return SkinName == GeminiSkin; } }

        public MascotView(double pixelSize, string skin = ClassicSkin)
        {
            px = pixelSize;
            SkinName = MascotCore.NormalizeSkin(skin);
            ClipToBounds = false;
            RenderTransformOrigin = new RelativePoint(5.5 * px, 9.0 * px, RelativeUnit.Absolute);
            RenderTransform = visualScaleTransform;
            sprite.RenderTransformOrigin = new RelativePoint(5.5 * px, 9.0 * px, RelativeUnit.Absolute);
            sprite.RenderTransform = recoilTransform;
            behind.IsHitTestVisible = false;
            air.IsHitTestVisible = false;
            Children.Add(behind);
            Children.Add(sprite);
            Children.Add(air);

            BuildSprite();

            blinkAt = rnd.Next(25, 60);
            glanceAt = rnd.Next(40, 90);
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (s, e) => OnFrameTick();
            timer.Start();
            AttachedToVisualTree += (s, e) => { Step(false, true); timer.Start(); };
            DetachedFromVisualTree += (s, e) => timer.Stop();
            Step();
        }

        void OnFrameTick()
        {
            const double dt = 0.020;
            animTimeSec += dt;
            animTickAccum += dt;
            bool advanceDiscrete = false;
            if (animTickAccum >= 0.079)
            {
                animTickAccum -= 0.080;
                if (animTickAccum < 0) animTickAccum = 0;
                advanceDiscrete = true;
            }
            Step(advanceDiscrete, true);
        }

        public void SetSkin(string skin)
        {
            string next = MascotCore.NormalizeSkin(skin);
            if (next == SkinName) return;
            SkinName = next;
            BuildSprite();
            Step();
        }

        public void Poke()
        {
            if (Mood == MascotMood.Sleeping) return;
            pressTicks = 0;
            danceTicks = 0;
            hurtTicks = 8;
            Step(false);
        }

        public void Press()
        {
            if (Mood == MascotMood.Sleeping) return;
            hurtTicks = 0;
            pressTicks = 6;
            Step(false);
        }

        public void Dance()
        {
            if (Mood != MascotMood.Idle || hurtTicks > 0) return;
            pressTicks = 0;
            danceTicks = 24;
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

        internal void CopyAnimationStateFrom(MascotView other)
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

        public void SetLookOffset(double nx, double ny)
        {
            lookTargetX = Math.Max(-1.0, Math.Min(1.0, nx));
            lookTargetY = Math.Max(-1.0, Math.Min(1.0, ny));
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

        public void RefreshVisuals()
        {
            Step(false);
        }

        void BuildSprite()
        {
            Width = 11.0 * px;
            Height = 9.0 * px;
            RenderTransformOrigin = new RelativePoint(5.5 * px, 9.0 * px, RelativeUnit.Absolute);
            sprite.Width = Width;
            sprite.Height = Height;
            sprite.RenderTransformOrigin = new RelativePoint(5.5 * px, 9.0 * px, RelativeUnit.Absolute);

            behind.Children.Clear();
            sprite.Children.Clear();
            archNormalLayer.Children.Clear();
            archDanceLeftLayer.Children.Clear();
            archDanceRightLayer.Children.Clear();
            archCompactLayer.Children.Clear();
            gear.Children.Clear();
            air.Children.Clear();

            RenderPixelMask(archNormalLayer, IsGemini ? MascotCore.GeminiSparkleMask : MascotCore.AgyArchMask, false);
            RenderPixelMask(archDanceLeftLayer, IsGemini ? MascotCore.GeminiDanceLeftMask : MascotCore.AgyDanceLeftMask, false);
            RenderPixelMask(archDanceRightLayer, IsGemini ? MascotCore.GeminiDanceRightMask : MascotCore.AgyDanceRightMask, false);
            RenderPixelMask(archCompactLayer, IsGemini ? MascotCore.GeminiCompactMask : MascotCore.AgyCompactMask, true);
            archDanceLeftLayer.IsVisible = false;
            archDanceRightLayer.IsVisible = false;
            archCompactLayer.IsVisible = false;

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
                    RgbColor col = IsDark
                        ? MascotCore.DarkArchPixel(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
                        : IsLight
                            ? MascotCore.LightArchPixel(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
                            : IsGemini
                                ? MascotCore.GeminiPixel(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
                                : MascotCore.OfficialArchPixel(u, v, compact, !hasTop, !hasBottom && v >= 0.44 && v <= 0.72 && u >= 0.30 && u <= 0.70);

                    double bleedX = hasRight ? Math.Min(0.03, cellW * 0.08) : 0.0;
                    double bleedY = hasBottom ? Math.Min(0.03, cellH * 0.08) : 0.0;
                    Dot(layer, PetTheme.FrozenRgb(col.R, col.G, col.B), x, y, cellW + bleedX, cellH + bleedY);
                }
            }
        }

        void Dot(Canvas layer, IBrush fill, double x, double y, double w = 1, double h = 1, double opacity = 1.0)
        {
            var r = new Rectangle { Fill = fill, Width = w * px, Height = h * px };
            if (opacity < 0.999) r.Opacity = opacity;
            SetLeft(r, x * px);
            SetTop(r, y * px);
            layer.Children.Add(r);
        }

        void Shape(Canvas layer, IBrush fill, double x, double y, params string[] rows)
        {
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Length; c++)
                    if (rows[r][c] == '#')
                        Dot(layer, fill, x + c, y + r);
        }

        IBrush BodyBrushAt(double x, double y)
        {
            var c = MascotCore.BodyRgbAt(SkinName, x, y);
            return PetTheme.FrozenRgb(c.R, c.G, c.B);
        }

        IBrush EyePrimary { get { return (IsLight || DarkEyes) ? EyeDark : EyeWhite; } }
        IBrush EyePupil { get { return (IsLight || DarkEyes) ? EyeWhite : EyeDark; } }
        IBrush EyeGlint { get { return EyePupil; } }
        IBrush ArmLeftUpper { get { return BodyBrushAt(2.0, 4.8); } }
        IBrush ArmLeftLower { get { return BodyBrushAt(2.0, 5.4); } }
        IBrush ArmRightUpper { get { return BodyBrushAt(9.0, 4.8); } }
        IBrush ArmRightLower { get { return BodyBrushAt(9.0, 5.4); } }

        public void Step(bool advanceTick = true, bool continuous = false)
        {
            if (advanceTick) tick++;
            behind.Children.Clear();
            gear.Children.Clear();
            air.Children.Clear();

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
            int hopStep = (tick / 3) % 4;
            double danceBob = dancing ? (continuous ? -Math.Abs(Math.Sin(tSec * 10.5)) * 0.48 * px : ((hopStep == 1 || hopStep == 3) ? -0.48 * px : -0.1 * px)) : 0;
            double doneHop = mood == MascotMood.Done
                ? (continuous ? -Math.Abs(Math.Sin(tSec * 5.6)) * 1.1 * px : -Math.Round(Math.Abs(Math.Sin(tick * 0.45)) * 1.1) * px)
                : 0;
            double lowDip = mood == MascotMood.LowUsage ? (continuous ? Math.Max(0.0, Math.Sin(tSec * 4.9)) * 0.16 * px : ((tick % 16 >= 8) ? 0.14 * px : 0)) : 0;
            double baseBob = dancing ? danceBob : (doneHop != 0 ? doneHop : lowDip);
            bool wiggles = mood == MascotMood.Alert || mood == MascotMood.Question || mood == MascotMood.Error;

            double y = baseBob;
            SetTop(sprite, y);

            bool typing = mood == MascotMood.Working && tick % 90 < 72;
            double danceShift = dancing ? (continuous ? -Math.Sin(tSec * 5.25) * 0.22 * px : (hopStep == 0 ? -0.18 * px : hopStep == 2 ? 0.18 * px : 0)) : 0;
            double errorShake = mood == MascotMood.Error && tick % 6 < 2 ? (continuous ? Math.Sin(tSec * 46.0) * 0.36 * px : (tick % 2 == 0 ? -0.4 : 0.4) * px) : 0;
            double x = hurt && hurtTicks >= 5 ? ((hurtTicks % 2 == 0 ? -0.26 : 0.26) * px)
                : mood == MascotMood.Error ? errorShake
                : (wiggles && tick % 12 < 4 ? (continuous ? Math.Sin(tSec * 32.0) * 0.32 * px : (tick % 2 == 0 ? -px * 0.4 : px * 0.4)) : danceShift);
            SetLeft(sprite, x);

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
            archCompactLayer.IsVisible = compact;
            archDanceLeftLayer.IsVisible = leftHop;
            archDanceRightLayer.IsVisible = rightHop;
            archNormalLayer.IsVisible = !compact && !leftHop && !rightHop;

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

            bool idleShowActive = mood == MascotMood.Idle && !dancing && !pressed && !hurt && face && tick >= 35;
            int idlePhase = idleShowActive ? ((tick - 35) / 55) % 4 : 0;
            int idleLocal = idleShowActive ? (tick - 35) % 55 : 0;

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
                    if (face) DrawSpeakingFace(closed, Math.Sin(tSec * 1.75) * 0.5, -0.18 * Math.Abs(Math.Sin(tSec * 1.15)), tSec);
                    else if (lowUsageFace) Dot(gear, EyePrimary, Math.Sin(tSec * 16.0) >= 0 ? 5.12 : 5.19, Math.Sin(tSec * 16.0) >= 0 ? 4.24 : 4.34, Math.Sin(tSec * 16.0) >= 0 ? 0.86 : 0.72, Math.Sin(tSec * 16.0) >= 0 ? 0.42 : 0.24);
                    DrawSpeechBubbles(tSec);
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
                    if (face) DrawFocusedWorkingFace(-0.72 + Math.Sin(tSec * 2.8) * 0.28, Math.Sin(tSec * 1.4) * 0.45);
                    DrawLaptop(typing, tSec);
                    break;
                case MascotMood.Terminal:
                    if (face) DrawFocusedWorkingFace(-0.72 + Math.Sin(tSec * 2.8) * 0.28, Math.Sin(tSec * 1.4) * 0.45);
                    DrawTerminal(tSec);
                    break;
                case MascotMood.Browsing:
                    if (face) DrawEyes(3.9, 3.1, 6.3, 3.1, false, 0.25 + Math.Sin(tSec * 2.0) * 0.65, -0.3 + Math.Cos(tSec * 2.8) * 0.3);
                    DrawGlobe(tSec);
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
                    DrawExclamation(tSec);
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

            if (hurt)
                DrawHurtOverlay(compact);
            else if (pressed)
                DrawPressSparkle();
        }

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

        void DrawPupilDot(double ex, double ey, double ew, double eh, double gx, double gy, double pSize, double padX, double padY, IBrush pupilBrush)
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

        void DrawHurtOverlay(bool compact)
        {
            double ey = (compact ? 3.85 : 3.05) + GeminiEyeShiftY;
            Dot(gear, EyePrimary, 3.65, ey, 0.4, 0.35);
            Dot(gear, EyePrimary, 4.05, ey + 0.32, 0.45, 0.35);
            Dot(gear, EyePrimary, 3.65, ey + 0.64, 0.4, 0.35);
            Dot(gear, EyePrimary, 6.75, ey, 0.4, 0.35);
            Dot(gear, EyePrimary, 6.3, ey + 0.32, 0.45, 0.35);
            Dot(gear, EyePrimary, 6.75, ey + 0.64, 0.4, 0.35);
        }

        void DrawShutEyes(double lx, double ly, double rx, double ry)
        {
            ly += GeminiEyeShiftY;
            ry += GeminiEyeShiftY;
            Dot(gear, EyePrimary, lx, ly, 0.80, 0.32);
            Dot(gear, EyePrimary, rx, ry, 0.80, 0.32);
        }

        void DrawFocusedWorkingFace(double gx, double gy)
        {
            DrawEyes(3.65, 3.45, 5.95, 3.45, false, gx, gy, shortEyes: true);
        }

        void DrawHappyEyes()
        {
            double dy = GeminiEyeShiftY;
            Dot(gear, EyePrimary, 3.75, 3.4 + dy, 0.36, 0.36);
            Dot(gear, EyePrimary, 4.10, 3.04 + dy, 0.45, 0.36);
            Dot(gear, EyePrimary, 4.55, 3.4 + dy, 0.36, 0.36);
            Dot(gear, EyePrimary, 6.05, 3.4 + dy, 0.36, 0.36);
            Dot(gear, EyePrimary, 6.40, 3.04 + dy, 0.45, 0.36);
            Dot(gear, EyePrimary, 6.85, 3.4 + dy, 0.36, 0.36);
        }

        void DrawSpeakingFace(bool closed, double gx, double gy, double tSec)
        {
            DrawEyes(3.9, 3.1, 6.3, 3.1, closed, gx, gy);
            bool wide = Math.Sin(tSec * 16.0) >= 0;
            Dot(gear, EyePrimary, wide ? 5.12 : 5.19, wide ? 4.24 : 4.34, wide ? 0.86 : 0.72, wide ? 0.42 : 0.24);
        }

        void DrawPlayfulWinkEyes(double gx, double gy)
        {
            double dy = GeminiEyeShiftY;
            const double ew = 0.80;
            const double eh = 0.82;
            Dot(gear, EyePrimary, 3.9, 3.45 + dy, ew, 0.28);
            Dot(gear, EyePrimary, 6.3, 3.2 + dy, ew, eh);
            DrawPupilDot(6.3, 3.2 + dy, ew, eh, gx, gy, 0.32, 0.05, 0.05, EyePupil);
        }

        void DrawErrorGlitchFace()
        {
            IBrush col = IsMono ? InkBright : EyeWhite;
            double dy = GeminiEyeShiftY;
            Dot(gear, col, 3.55, 2.95 + dy, 0.45, 0.35);
            Dot(gear, col, 4.0, 3.3 + dy, 0.45, 0.35);
            Dot(gear, col, 3.55, 3.65 + dy, 0.45, 0.35);
            Dot(gear, col, 6.85, 2.95 + dy, 0.45, 0.35);
            Dot(gear, col, 6.4, 3.3 + dy, 0.45, 0.35);
            Dot(gear, col, 6.85, 3.65 + dy, 0.45, 0.35);
        }

        void DrawThinkingEyes(double gx, double gy)
        {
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

        void DrawIdleCreativeShow(double tSec, int idlePhase, int idleLocal)
        {
            if (tick < 35)
            {
                DrawIdleSparkle();
                return;
            }
            if (idlePhase == 1)
            {
                double lift = Math.Sin(tSec * 4.5) * 0.22;
                double sx = 9.0, sy = 1.15 + lift;
                IBrush starCore = IsMono ? InkBright : SparkHot;
                IBrush starRay = IsMono ? InkMid : AgyGoldBrush;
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
            IBrush core = IsMono ? InkBright : (phase < 8 ? SparkHot : EyeWhite);
            IBrush rays = IsMono ? InkMid : Cloud;
            Dot(air, core, sx, sy, 0.5, 0.5);
            if (phase < 12)
            {
                Dot(air, rays, sx - 0.5, sy, 0.5, 0.5);
                Dot(air, rays, sx + 0.5, sy, 0.5, 0.5);
                Dot(air, rays, sx, sy - 0.5, 0.5, 0.5);
                Dot(air, rays, sx, sy + 0.5, 0.5, 0.5);
            }
        }

        void DrawThoughtCloud(double tSec)
        {
            int pulse = (int)(tSec * 4.2) % 3;
            double drift = Math.Sin(tSec * 2.8) * 0.14;
            IBrush cloudBg = IsMono ? MonoCaseBrush : Paper;
            IBrush cloudRim = IsMono ? InkMid : AgyBlueBrush;
            Dot(air, cloudRim, 8.4, 0.6 + drift * 0.4, 0.5, 0.5);
            Dot(air, cloudRim, 9.1, -0.2 + drift * 0.7, 0.75, 0.75);
            Dot(air, cloudRim, 8.7, -2.6 + drift, 4.8, 2.2);
            Dot(air, cloudBg, 9.1, -2.25 + drift, 4.0, 1.5);

            IBrush[] sparks = IsMono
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
            IBrush c1 = IsMono ? InkBright : AgyCoralBrush;
            IBrush c2 = IsMono ? InkMid : AgyEmeraldBrush;
            IBrush c3 = IsMono ? InkBright : AgyGoldBrush;
            IBrush c4 = IsMono ? InkMid : GlassLit;
            IBrush c5 = IsMono ? InkDim : AgyBlueBrush;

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
            IBrush[] colors = IsMono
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

        void DrawTerminal(double tSec)
        {
            double tx = -4.3;
            Dot(air, IsMono ? InkMid : SteelDark, tx, 1.7, 5.4, 6.4);
            Dot(air, IsMono ? MonoScreenBrush : DarkScreen, tx + 0.45, 2.2, 4.5, 5.4);

            Dot(air, IsMono ? InkBright : AgyCoralBrush, tx + 0.75, 2.45, 0.45, 0.45);
            Dot(air, IsMono ? InkMid : AgyGoldBrush, tx + 1.4, 2.45, 0.45, 0.45);
            Dot(air, IsMono ? InkDim : AgyEmeraldBrush, tx + 2.05, 2.45, 0.45, 0.45);

            int written = (int)(tSec * 2.5);
            IBrush prompt = IsMono ? InkBright : AgyEmeraldBrush;
            IBrush[] colors = IsMono
                ? new[] { InkBright, InkMid, InkDim, InkBright }
                : new[] { AgyEmeraldBrush, Cloud, AgyTealBrush, AgyGoldBrush };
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
            if (Math.Sin(tSec * 10.5) >= 0)
                Dot(air, prompt, tx + 3.9, 6.25, 0.52, 0.52);

            double spark = (tSec * 1.8) % 1.0;
            Dot(air, IsMono ? InkBright : AgyEmeraldBrush, tx + 2.3 + Math.Sin(tSec * 5.0) * 0.35, 1.3 - spark * 1.3, 0.38, 0.38);

            bool tapL = Math.Sin(tSec * 18.0) >= 0;
            Dot(gear, BodyBrushAt(2.0, 5.0), 0.5, 5.0, 1.8, 0.85);
            Dot(gear, BodyBrushAt(2.0, 5.85), 0.5, 5.85, 0.8, tapL ? 1.55 : 0.85);
            Dot(gear, BodyBrushAt(2.0, 5.85), 1.45, 5.85, 0.8, !tapL ? 1.55 : 0.85);
        }

        void DrawBook(double tSec)
        {
            double bx = 0.25, by = 4.25;
            IBrush cover = IsMono ? InkDim : SteelDark;
            IBrush page = IsMono ? MonoScreenBrush : Paper;
            IBrush pageShade = IsMono ? MonoCaseBrush : Cloud;
            IBrush spine = IsMono ? InkBright : AgyBlueBrush;
            IBrush ink = IsMono ? InkMid : Steel;
            IBrush activeInk = IsMono ? InkBright : AgyBlueBrush;
            IBrush ribbon = IsMono ? InkBright : AgyCoralBrush;

            Dot(gear, cover, bx, by + 0.15, 5.15, 3.35);
            Dot(gear, cover, bx + 5.35, by + 0.15, 5.15, 3.35);
            Dot(gear, cover, bx + 4.75, by + 0.35, 1.0, 3.25);

            Dot(gear, pageShade, bx + 0.45, by + 0.05, 4.45, 0.28);
            Dot(gear, pageShade, bx + 5.60, by + 0.05, 4.45, 0.28);
            Dot(gear, page, bx + 0.45, by + 0.25, 4.35, 2.95);
            Dot(gear, page, bx + 5.70, by + 0.25, 4.35, 2.95);

            Dot(gear, spine, bx + 4.95, by + 0.20, 0.60, 3.10);
            Dot(gear, ribbon, bx + 5.05, by + 3.30, 0.42, 0.78 + Math.Sin(tSec * 2.4) * 0.08);

            int activeLine = (int)(tSec * 2.2) % 6;
            for (int r = 0; r < 3; r++)
            {
                double ly = by + 0.75 + r * 0.75;
                Dot(gear, activeLine == r ? activeInk : ink, bx + 0.95, ly, r == 2 ? 2.4 : 3.2, 0.30);
                Dot(gear, activeLine == r + 3 ? activeInk : ink, bx + 6.20, ly, r == 2 ? 2.5 : 3.2, 0.30);
            }

            double holdBob = Math.Sin(tSec * 3.0) * 0.08;
            Dot(gear, ArmLeftUpper, bx - 0.15, by + 1.05 + holdBob, 0.68, 1.25);
            Dot(gear, ArmRightUpper, bx + 9.97, by + 1.05 + holdBob, 0.68, 1.25);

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

        void DrawMagnifier(double tSec)
        {
            double gx = 3.5 + Math.Sin(tSec * 1.75) * 2.8;
            double gy = -2.4 + Math.Sin(tSec * 3.5) * 0.22;
            Shape(air, IsMono ? InkBright : Blue, gx, gy, ".###.", "#...#", "#...#", ".###.");
            Dot(air, IsMono ? InkMid : AgyBlueBrush, gx + 4, gy + 3.8, 0.9, 0.9);
            Dot(air, IsMono ? InkDim : AgyTealBrush, gx + 4.7, gy + 4.5, 0.8, 0.8);
            if (Math.Sin(tSec * 7.5) >= 0) Dot(air, IsMono ? InkMid : EyeWhite, gx + 2, gy + 1.5, 1.0, 1.0);
        }

        void DrawGlobe(double tSec)
        {
            double gx = 8.6, gy = -1.0 + Math.Sin(tSec * 2.2) * 0.12;
            Shape(air, IsMono ? InkBright : Blue, gx, gy, ".###.", "#...#", "#...#", ".###.");
            Dot(air, IsMono ? InkMid : AgyBlueBrush, gx + 1, gy + 1.5, 3.0, 0.45);
            double bandW = 1.6 + Math.Sin(tSec * 3.0) * 0.95;
            Dot(air, IsMono ? InkBright : AgyGoldBrush, gx + bandW, gy + 0.5, 0.65, 3.0);
            double satA = tSec * 2.5;
            Dot(air, IsMono ? InkBright : AgyEmeraldBrush, gx + 2.2 + Math.Cos(satA) * 2.6, gy + 1.8 + Math.Sin(satA) * 1.4, 0.44, 0.44);
        }

        void DrawWaves(double tSec)
        {
            double beat = (tSec * 4.0) % 3.0;
            int ring = (int)beat;
            for (int i = 0; i <= ring; i++)
            {
                double sway = Math.Sin(tSec * 6.0 - i * 0.9) * 0.25;
                double h = 3.6 - i * 0.85 + sway;
                double top = 4.5 - h / 2;
                IBrush col = i == ring ? (IsMono ? InkBright : Blue) : (IsMono ? InkMid : AgyBlueBrush);
                Dot(air, col, -0.4 - i * 0.95, top, 0.75, h);
                Dot(air, col, 10.6 + i * 0.95, top, 0.75, h);
            }
        }

        void DrawSpeechBubbles(double tSec)
        {
            int p = tick / 3 % 4;
            double b0 = Math.Sin(tSec * 6.0) * 0.16;
            double b1 = Math.Sin(tSec * 6.0 - 1.0) * 0.16;
            double b2 = Math.Sin(tSec * 6.0 - 2.0) * 0.16;
            if (p >= 1) Dot(air, IsMono ? InkBright : EyeWhite, 10.3, 3.8 + b0, 0.9, 0.9);
            if (p >= 2) Dot(air, IsMono ? InkMid : Blue, 11.4, 2.9 + b1, 0.9, 0.9);
            if (p >= 3) Dot(air, IsMono ? InkDim : AgyVioletBrush, 12.5, 2.0 + b2, 0.9, 0.9);
        }

        void DrawTypingScene(double tSec)
        {
            double ky = 6.2;
            Dot(gear, IsMono ? MonoCaseBrush : SteelDark, 1.4, ky, 8.2, 1.4);
            int activeKey = (int)(tSec * 6.0) % 4;
            for (int i = 0; i < 4; i++)
            {
                bool pressed = i == activeKey;
                IBrush keyCol = pressed ? (IsMono ? InkBright : Blue) : (IsMono ? InkMid : Cloud);
                Dot(gear, keyCol, 2.1 + i * 1.8, ky + (pressed ? 0.45 : 0.25), 1.1, 0.55);
            }
            double pawSwing = Math.Sin(tSec * 19.0) * 0.26;
            double leftY = 5.05 + pawSwing;
            double rightY = 5.05 - pawSwing;
            Dot(gear, BodyBrushAt(2.0, leftY), 1.6, leftY, 0.65, 0.9);
            Dot(gear, BodyBrushAt(9.0, rightY), 8.7, rightY, 0.65, 0.9);

            Dot(air, IsMono ? MonoCaseBrush : Paper, 8.7, -0.9, 4.2, 2.0);
            for (int d = 0; d < 3; d++)
            {
                double lift = Math.Max(0.0, Math.Sin(tSec * 5.2 - d * 0.95)) * 0.34;
                IBrush dc = d == 0 ? (IsMono ? InkBright : AgyGoldBrush) : (d == 1 ? (IsMono ? InkMid : AgyEmeraldBrush) : (IsMono ? InkBright : Blue));
                Dot(air, dc, 9.35 + d * 1.15, -0.18 - lift, 0.62, 0.62);
            }
        }

        void DrawDelegatingDispatch(double tSec)
        {
            double cycle = (tSec * 1.45) % 2.0;
            bool upper = cycle < 1.0;
            double frac = cycle - Math.Floor(cycle);
            double throwWave = Math.Sin(frac * Math.PI);

            Dot(gear, ArmLeftUpper, 1.5, 4.8, 0.5, 1.0);
            Dot(gear, ArmLeftLower, 1.1, 5.4, 0.5, 0.5);
            Dot(gear, BodyBrushAt(9.0, 4.2), 8.7, 4.2 - throwWave * 0.35, 1.1, 0.65);

            IBrush cardFrame = IsMono ? MonoCaseBrush : Paper;
            IBrush cardSlot = IsMono ? InkMid : SteelDark;
            for (int row = 0; row < 2; row++)
            {
                double ny = row == 0 ? 0.1 : 3.4;
                Dot(air, cardSlot, 9.5, ny, 4.1, 2.6);
                Dot(air, cardFrame, 9.85, ny + 0.35, 3.4, 1.9);
                bool receiving = (row == 0) == upper && frac > 0.68;
                bool active = (row == 0) == upper;
                IBrush badge = row == 0 ? (IsMono ? InkBright : AgyGoldBrush) : (IsMono ? InkMid : AgyVioletBrush);
                Dot(air, badge, 10.2, ny + 0.7, 0.65, 0.65);
                Dot(air, receiving ? (IsMono ? InkBright : AgyEmeraldBrush) : (active ? (IsMono ? InkBright : GlassLit) : (IsMono ? InkDim : CloudDim)), 11.1, ny + 0.8, 1.5, 0.45);
                Dot(air, IsMono ? InkDim : AgyEmeraldBrush, 10.2, ny + 1.55, 2.1, 0.38);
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

        void DrawMultitaskingJuggle(double tSec)
        {
            double sway = Math.Sin(tSec * 12.0) * 0.35;
            double ly = 3.85 - sway;
            double ry = 3.85 + sway;
            Dot(gear, BodyBrushAt(2.0, ly), 1.0, ly, 0.55, 1.0);
            Dot(gear, BodyBrushAt(2.0, 4.4), 1.5, 4.4, 0.5, 0.6);
            Dot(gear, BodyBrushAt(9.0, ry), 9.45, ry, 0.55, 1.0);
            Dot(gear, BodyBrushAt(9.0, 4.4), 8.95, 4.4, 0.5, 0.6);

            IBrush[] orbPalette = IsMono
                ? new[] { InkBright, InkMid }
                : new[] { AgyGoldBrush, AgyEmeraldBrush, Blue, AgyVioletBrush, AgyCoralBrush, AgyBlueBrush, AgyTealBrush, EyeWhite };

            int orbCount = MascotCore.ResolveOrbCount(activeSessionCount);
            double orbSize = orbCount >= 6 ? 0.9 : 1.05;
            for (int i = 0; i < orbCount; i++)
            {
                double a = tSec * 2.9 + i * (Math.PI * 2.0 / orbCount);
                double depth = Math.Sin(a);
                Canvas layer = depth >= 0 ? air : behind;
                double scale = depth >= 0 ? 1.06 : 0.78;
                double sz = orbSize * scale;
                double ox = 5.1 + Math.Cos(a) * 4.05;
                double oy = -0.35 + depth * 1.55;
                Dot(layer, orbPalette[i % orbPalette.Length], ox, oy, sz, sz);
                double pa = a - 0.32;
                double pDepth = Math.Sin(pa);
                Dot(pDepth >= 0 ? air : behind, IsMono ? InkDim : AgyOrbitDim, 5.2 + Math.Cos(pa) * 4.05, -0.28 + pDepth * 1.55, 0.42 * scale, 0.42 * scale);
            }
        }

        void DrawBackgroundServer(double tSec)
        {
            bool beat = Math.Sin(tSec * 4.0) >= 0;
            double rx = 9.0;
            Dot(air, IsMono ? MonoCaseBrush : Paper, rx, 0.6, 3.8, 4.6);
            Dot(air, IsMono ? InkMid : SteelDark, rx + 0.35, 1.0, 3.1, 1.5);
            Dot(air, IsMono ? InkMid : SteelDark, rx + 0.35, 3.1, 3.1, 1.5);

            IBrush led1 = beat ? (IsMono ? InkBright : AgyEmeraldBrush) : (IsMono ? InkDim : AgyTealBrush);
            IBrush led2 = !beat ? (IsMono ? InkBright : GlassLit) : (IsMono ? InkDim : AgyBlueBrush);
            Dot(air, led1, rx + 0.8, 1.45, 0.65, 0.65);
            Dot(air, led2, rx + 0.8, 3.55, 0.65, 0.65);
            double bw = 1.0 + 0.35 * (0.5 + 0.5 * Math.Sin(tSec * 3.0));
            Dot(air, IsMono ? InkBright : Cloud, rx + 1.9, 1.6, bw, 0.35);
            Dot(air, IsMono ? InkMid : Cloud, rx + 1.9, 3.7, 1.35 - 0.25 * (bw - 1.0), 0.35);
        }

        void DrawZzz(double tSec)
        {
            int p = tick / 10 % 4;
            double d1 = Math.Sin(tSec * 2.2) * 0.22;
            double d2 = Math.Cos(tSec * 2.2) * 0.28;
            if (p >= 1) Shape(air, IsMono ? InkDim : CloudDim, 8.6, -1.1 - d1, "###", "..#", ".#.", "###");
            if (p >= 2) Shape(air, IsMono ? InkBright : Blue, 11.4, -2.5 - d2, "####", "..#.", ".#..", "####");
        }

        void DrawExclamation(double tSec)
        {
            if (Math.Sin(tSec * 7.8) < -0.45) return;
            double pop = Math.Sin(tSec * 12.0) * 0.14;
            double bx = ShowNewYearsCap ? 8.6 : 5.0;
            double by = ShowNewYearsCap ? -2.0 : -2.3;
            Dot(air, IsMono ? InkBright : Amber, bx, by + pop, 1, 2.2);
            Dot(air, IsMono ? InkBright : Amber, bx, by + 2.6 + pop, 1, 0.8);
        }

        void DrawQuestion(double tSec)
        {
            if (Math.Sin(tSec * 5.0) < -0.55) return;
            double bob = Math.Sin(tSec * 3.8) * 0.18;
            double qx = ShowNewYearsCap ? 7.8 : 4.0;
            double qy = ShowNewYearsCap ? -2.2 : -2.3;
            Shape(air, IsMono ? InkBright : Blue, qx, qy + bob, ".##.", "...#", "..#.");
            Dot(air, IsMono ? InkBright : Blue, qx + 2.0, qy + 2.8 + bob, 0.9, 0.9);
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

            double bx = 9.8, by = -0.1;
            IBrush shellCol = IsMono ? InkMid : Steel;
            IBrush bgCol = IsMono ? MonoScreenBrush : Paper;
            IBrush warnCol = IsMono ? InkBright : Amber;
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

            double bx = 9.8, by = 0.2;
            bool pulseOn = tick % 8 < 5;
            IBrush rimCol = pulseOn ? (IsMono ? InkBright : ErrorRedBrush) : (IsMono ? InkDim : SteelDark);
            IBrush bgCol = IsMono ? MonoScreenBrush : Paper;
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

            double hx = -2.5, hy = 0.8;
            IBrush hCol = IsMono ? InkMid : Steel;
            IBrush sandCol = IsMono ? InkBright : AgyGoldBrush;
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
            IBrush col;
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

        void DrawErrorLightning(double tSec)
        {
            if (Math.Sin(tSec * 9.0) < -0.35) return;
            IBrush mark = IsMono ? InkBright : ErrorRedBrush;
            double mx = ShowNewYearsCap ? 8.8 : 5.0;
            double my = ShowNewYearsCap ? -2.2 : -3.4;
            Dot(air, mark, mx, my, 1.0, 2.2);
            Dot(air, mark, mx, my + 2.6, 1.0, 0.85);
        }

        void DrawPressSparkle()
        {
            double dy = (6 - Math.Min(6, pressTicks)) * 0.14;
            IBrush leftStar = IsMono ? InkBright : Spark;
            IBrush rightStar = IsMono ? InkMid : GlassLit;
            double lx = ShowNewYearsCap ? 0.55 : 1.55;
            Dot(air, leftStar, lx, -0.75 - dy, 0.38, 1.08);
            Dot(air, leftStar, lx - 0.35, -0.40 - dy, 1.08, 0.38);
            Dot(air, rightStar, 9.05, -0.85 - dy, 0.38, 1.08);
            Dot(air, rightStar, 8.70, -0.50 - dy, 1.08, 0.38);
            if (pressTicks >= 4)
            {
                Dot(air, IsMono ? InkMid : AgyGoldBrush, lx + 0.80, 0.15 - dy * 0.5, 0.35, 0.35);
                Dot(air, IsMono ? InkBright : SparkHot, 8.15, 0.05 - dy * 0.5, 0.35, 0.35);
            }
        }

        void DrawEighthNote(Canvas layer, IBrush fill, double x, double y)
        {
            Dot(layer, fill, x, y, 0.38, 1.25);
            Dot(layer, fill, x + 0.38, y, 0.55, 0.4);
            Dot(layer, fill, x - 0.32, y + 1.0, 0.72, 0.46);
        }

        void DrawDanceNotes(double tSec)
        {
            double liftA = (0.5 + 0.5 * Math.Sin(tSec * 4.5)) * 0.84;
            double liftB = (0.5 + 0.5 * Math.Sin(tSec * 4.5 + Math.PI)) * 0.84;
            IBrush leftCol = IsMono ? InkBright : AgyGoldBrush;
            IBrush rightCol = IsMono ? InkMid : GlassLit;
            DrawEighthNote(air, leftCol, 0.65, 0.9 - liftA);
            DrawEighthNote(air, rightCol, 9.25, 0.5 - liftB);
        }

        void DrawHeadphones(bool compact)
        {
            double yBase = compact ? 1.4 : (IsGemini ? 1.25 : -0.45);
            IBrush frameCol = IsMono ? InkMid : Steel;
            IBrush cushionCol = IsMono ? MonoScreenBrush : Paper;
            IBrush accentCol = IsMono ? InkBright : GlassLit;

            var mask = MascotCore.HeadphonesMask;
            for (int r = 0; r < mask.Length; r++)
            {
                string row = mask[r];
                for (int c = 0; c < row.Length; c++)
                {
                    char ch = row[c];
                    if (ch == '.') continue;
                    IBrush fill = ch == 'A' ? accentCol : (ch == 'C' ? cushionCol : frameCol);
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

            IBrush c1 = IsMono ? InkBright : GlassLit;
            IBrush c2 = IsMono ? InkMid : AgyGoldBrush;

            double lx = (compact ? -0.25 : 0.25) - (ShowNewYearsCap && !compact ? 0.55 : 0.0);
            double ly = (compact ? 0.95 : -0.05) - lift1;
            Dot(air, c1, lx, ly, 1.75, 0.38);
            Dot(air, c1, lx, ly + 0.38, 0.38, 0.95);
            Dot(air, c1, lx + 1.37, ly + 0.38, 0.38, 0.95);
            Dot(air, c1, lx - 0.32, ly + 1.1, 0.72, 0.46);
            Dot(air, c1, lx + 1.05, ly + 1.1, 0.72, 0.46);

            if (!compact)
                DrawEighthNote(air, c2, 9.15, -0.25 - lift2);
        }

        void DrawNewYearsCap(bool compact, bool leftHop, bool rightHop, bool lively, double tSec)
        {
            double xBase = leftHop ? -0.18 : (rightHop ? 0.18 : 0.0);
            double yBase = MascotCore.GetNewYearsCapY(SkinName, compact);
            double swayAmp = lively ? 0.16 : 0.06;
            double tipDx = Math.Sin(tSec * (lively ? 6.0 : 2.1)) * swayAmp;
            double pomDy = lively ? -Math.Abs(Math.Sin(tSec * 5.5)) * 0.20 : Math.Cos(tSec * 2.1) * 0.05;

            IBrush redCol = IsMono ? InkMid : NewYearRedBrush;
            IBrush shadeCol = IsMono ? InkDim : NewYearShadeBrush;
            IBrush brimTopCol = IsMono ? InkBright : EyeWhite;
            IBrush brimBotCol = IsMono ? InkMid : EyeSoftSilver;
            IBrush pomCol = IsMono ? InkBright : EyeWhite;
            IBrush goldCol = IsMono ? InkBright : AgyGoldBrush;

            var mask = IsGemini ? MascotCore.GeminiNewYearsCapMask : MascotCore.NewYearsCapMask;
            for (int r = 0; r < mask.Length; r++)
            {
                string row = mask[r];
                for (int c = 0; c < row.Length; c++)
                {
                    char ch = row[c];
                    if (ch == '.') continue;
                    IBrush fill = ch == 'R' ? redCol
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
                IBrush col = IsLight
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
    }
}
