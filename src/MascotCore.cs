using System;

namespace AgyPet
{
    public enum MascotMood
    {
        Idle,
        Sleeping,
        Listening,
        Thinking,
        Speaking,
        Typing,
        Searching,
        Reading,
        Working,
        Terminal,
        Browsing,
        Delegating,
        Multitasking,
        Background,
        Alert,
        Question,
        Done,
        LowUsage,
        QuotaExhausted,
        Error
    }

    public enum QuotaLimitScope
    {
        None,
        FiveHour,
        Weekly,
        Both
    }

    public struct RgbColor
    {
        public readonly byte R, G, B;
        public RgbColor(byte r, byte g, byte b) { R = r; G = g; B = b; }
    }

    // Pure framework-independent Antigravity mascot palette, pixel masks, click-streak & gaze helpers
    // shared identically across Windows WPF (Mascot.cs) and macOS/Linux Avalonia (MascotView.cs).
    public static class MascotCore
    {
        public const string ClassicSkin = "classic";
        public const string DarkSkin = "dark";
        public const string LightSkin = "light";
        public const string GeminiSkin = "gemini";

        public const string GlideTransition = "glide";
        public const string HopTransition = "hop";
        public const string SwoopTransition = "swoop";
        public const string SkipTransition = "skip";
        public const string WarpTransition = "warp";
        public const string DashTransition = "dash";
        public const string SpringTransition = "spring";
        public const string FloatTransition = "float";
        public const string InstantTransition = "instant";

        public static bool IsChoreographedTransition(string normStyle)
        {
            return normStyle == HopTransition ||
                   normStyle == SwoopTransition ||
                   normStyle == SkipTransition ||
                   normStyle == WarpTransition ||
                   normStyle == DashTransition;
        }

        public static string NormalizeTransitionStyle(string style)
        {
            if (string.Equals(style, HopTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "arc", StringComparison.OrdinalIgnoreCase))
                return HopTransition;
            if (string.Equals(style, SwoopTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "sky", StringComparison.OrdinalIgnoreCase))
                return SwoopTransition;
            if (string.Equals(style, SkipTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "skips", StringComparison.OrdinalIgnoreCase))
                return SkipTransition;
            if (string.Equals(style, WarpTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "portal", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "teleport", StringComparison.OrdinalIgnoreCase))
                return WarpTransition;
            if (string.Equals(style, DashTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "sonic", StringComparison.OrdinalIgnoreCase))
                return DashTransition;
            if (string.Equals(style, SpringTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "bounce", StringComparison.OrdinalIgnoreCase))
                return SpringTransition;
            if (string.Equals(style, FloatTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "drift", StringComparison.OrdinalIgnoreCase))
                return FloatTransition;
            if (string.Equals(style, InstantTransition, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "snap", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "none", StringComparison.OrdinalIgnoreCase))
                return InstantTransition;
            return GlideTransition;
        }

        public struct TransitionState
        {
            public double BaseX, BaseY;
            public double VelX, VelY;
            public double HopStartX, HopStartY;
            public double HopEndX, HopEndY;
            public double HopTotalDist;
            public double HopElapsed;
            public double HopChargeDur;
            public double HopAirDur;
            public double HopLandDur;
            public int HopDir;
            public bool HopActive;
            public bool HopReversingLand;
            public double HopLandElapsed;
            public double ScaleX, ScaleY;
            public double SegStartX, SegStartY;
            public double SegEndX, SegEndY;
            public double SegStartPx, SegEndPx;
            public double DisplayPx;
            public double Progress;

            public void Reset(double x, double y, double px = 0)
            {
                BaseX = x;
                BaseY = y;
                VelX = 0;
                VelY = 0;
                HopStartX = x;
                HopStartY = y;
                HopEndX = x;
                HopEndY = y;
                HopTotalDist = 0;
                HopElapsed = 0;
                HopDir = 1;
                HopActive = false;
                HopReversingLand = false;
                HopLandElapsed = 0;
                ScaleX = 1.0;
                ScaleY = 1.0;
                SegStartX = x;
                SegStartY = y;
                SegEndX = x;
                SegEndY = y;
                if (px > 0)
                {
                    SegStartPx = px;
                    SegEndPx = px;
                    DisplayPx = px;
                }
                Progress = 1.0;
            }
        }

        // Backwards-compatible overload used by lightweight callers & unit tests.
        public static bool StepPlacementTransition(
            string style,
            double targetX,
            double targetY,
            double dt,
            ref double baseX,
            ref double baseY,
            ref double velX,
            ref double velY,
            ref double hopTotalDist,
            out double displayX,
            out double displayY)
        {
            var st = new TransitionState
            {
                BaseX = baseX,
                BaseY = baseY,
                VelX = velX,
                VelY = velY,
                HopTotalDist = hopTotalDist,
                HopDir = 1,
                ScaleX = 1.0,
                ScaleY = 1.0,
            };
            bool moved = StepPlacementTransition(style, targetX, targetY, 0, dt, ref st, out displayX, out displayY);
            baseX = st.BaseX;
            baseY = st.BaseY;
            velX = st.VelX;
            velY = st.VelY;
            hopTotalDist = st.HopTotalDist;
            return moved;
        }

        public static bool StepPlacementTransition(
            string style,
            double targetX,
            double targetY,
            double dt,
            ref TransitionState state,
            out double displayX,
            out double displayY)
        {
            return StepPlacementTransition(style, targetX, targetY, 0, dt, ref state, out displayX, out displayY);
        }

        static double Dist2D(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1, dy = y2 - y1;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        static double Clamp01(double v)
        {
            return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v);
        }

        static void UpdateDisplayPxFromProgress(ref TransitionState state, double targetPx, double t)
        {
            state.Progress = Clamp01(t);
            if (targetPx > 0)
            {
                if (state.DisplayPx <= 0) state.DisplayPx = targetPx;
                if (state.SegStartPx <= 0) state.SegStartPx = state.DisplayPx;
                state.SegEndPx = targetPx;
                state.DisplayPx = state.SegStartPx + (state.SegEndPx - state.SegStartPx) * state.Progress;
            }
        }

        static void ResolveChoreographyDurations(string norm, double dist, out double airDur, out double landDur)
        {
            switch (norm)
            {
                case SwoopTransition:
                    airDur = Math.Max(0.72, Math.Min(1.18, 0.62 + dist / 1400.0));
                    landDur = 0.16;
                    break;
                case SkipTransition:
                    airDur = Math.Max(0.76, Math.Min(1.28, 0.68 + dist / 1300.0));
                    landDur = 0.16;
                    break;
                case WarpTransition:
                    airDur = 0.44;
                    landDur = 0.22;
                    break;
                case DashTransition:
                    airDur = Math.Max(0.42, Math.Min(0.64, 0.38 + dist / 2400.0));
                    landDur = 0.18;
                    break;
                default: // HopTransition
                    airDur = Math.Max(0.68, Math.Min(1.12, 0.56 + dist / 1500.0));
                    landDur = 0.18;
                    break;
            }
        }

        static void EvaluateChoreographyFrame(
            string norm,
            double p,
            double startX,
            double startY,
            double endX,
            double endY,
            out double travel,
            out double dispX,
            out double dispY,
            out double baseX,
            out double baseY,
            out double sx,
            out double sy)
        {
            p = Clamp01(p);
            double jx = endX - startX;
            double jy = endY - startY;
            double jumpDist = Math.Sqrt(jx * jx + jy * jy);
            sx = 1.0;
            sy = 1.0;

            switch (norm)
            {
                case SwoopTransition:
                {
                    // Quintic S-curve + asymmetric high diving swoop
                    travel = p * p * p * (10.0 + p * (-15.0 + 6.0 * p));
                    baseX = startX + jx * travel;
                    baseY = startY + jy * travel;
                    double swoopArc = Math.Sin(Math.PI * Math.Pow(p, 0.72));
                    double arcH = Math.Min(155.0, Math.Max(58.0, jumpDist * 0.31));
                    double sway = Math.Sin(2.0 * Math.PI * p) * Math.Min(26.0, jumpDist * 0.06);
                    double lift = swoopArc * arcH;
                    double stretch = Math.Pow(Math.Sin(Math.PI * p), 2) * 0.095;
                    sx = 1.0 - stretch * 0.55;
                    sy = 1.0 + stretch;
                    dispX = baseX + (Math.Abs(jx) > 24.0 ? sway * (jy >= 0 ? -0.35 : 0.35) : sway);
                    dispY = baseY - lift;
                    break;
                }
                case SkipTransition:
                {
                    int nHops = jumpDist >= 420.0 ? 3 : 2;
                    travel = 0.5 - 0.5 * Math.Cos(Math.PI * p);
                    baseX = startX + jx * travel;
                    baseY = startY + jy * travel;
                    double wave = Math.Abs(Math.Sin(nHops * Math.PI * p));
                    double decay = 1.0 - 0.32 * p;
                    double hopH = Math.Min(74.0, Math.Max(28.0, jumpDist * 0.14)) * decay;
                    double lift = wave * hopH;
                    if (wave > 0.14)
                    {
                        double stretch = Math.Pow((wave - 0.14) / 0.86, 0.85) * 0.085;
                        sx = 1.0 - stretch * 0.55;
                        sy = 1.0 + stretch;
                    }
                    else
                    {
                        double touch = Math.Sin((1.0 - wave / 0.14) * Math.PI * 0.5);
                        double env = p > 0.05 && p < 0.95 ? 1.0 : 0.0;
                        sx = 1.0 + 0.07 * touch * env;
                        sy = 1.0 - 0.08 * touch * env;
                    }
                    dispX = baseX;
                    dispY = baseY - lift;
                    break;
                }
                case WarpTransition:
                {
                    if (p < 0.32)
                    {
                        double u = p / 0.32;
                        double shrink = Math.Sin(u * Math.PI * 0.5);
                        travel = 0.0;
                        baseX = startX;
                        baseY = startY;
                        sx = 1.0 - 0.86 * shrink;
                        sy = 1.0 - 0.78 * shrink;
                        dispX = startX;
                        dispY = startY - shrink * 10.0;
                    }
                    else if (p < 0.68)
                    {
                        double u = (p - 0.32) / 0.36;
                        travel = 0.5 - 0.5 * Math.Cos(Math.PI * u);
                        baseX = startX + jx * travel;
                        baseY = startY + jy * travel;
                        double zip = Math.Sin(u * Math.PI);
                        sx = 0.14 + 0.16 * zip;
                        sy = 0.22 - 0.06 * zip;
                        dispX = baseX;
                        dispY = baseY - 10.0 - zip * 14.0;
                    }
                    else
                    {
                        double u = (p - 0.68) / 0.32;
                        double grow = Math.Sin(u * Math.PI * 0.5);
                        travel = 1.0;
                        baseX = endX;
                        baseY = endY;
                        sx = 0.14 + 0.86 * grow;
                        sy = 0.22 + 0.78 * grow;
                        dispX = endX;
                        dispY = endY - (1.0 - grow) * 10.0;
                    }
                    break;
                }
                case DashTransition:
                {
                    double dirX = jumpDist > 1.0 ? jx / jumpDist : 1.0;
                    double dirY = jumpDist > 1.0 ? jy / jumpDist : 0.0;
                    double coilDist = Math.Min(18.0, jumpDist * 0.05);
                    if (p < 0.22)
                    {
                        double u = p / 0.22;
                        double coil = Math.Sin(u * Math.PI * 0.5);
                        travel = 0.0;
                        baseX = startX;
                        baseY = startY;
                        dispX = startX - dirX * coilDist * coil;
                        dispY = startY - dirY * coilDist * coil;
                        sx = 1.0 + 0.13 * coil;
                        sy = 1.0 - 0.15 * coil;
                    }
                    else
                    {
                        double u = (p - 0.22) / 0.78;
                        double v = 1.0 - Math.Pow(1.0 - u, 3.0);
                        double startOffX = startX - dirX * coilDist;
                        double startOffY = startY - dirY * coilDist;
                        travel = v;
                        baseX = startX + jx * travel;
                        baseY = startY + jy * travel;
                        double speedBlur = Math.Sin(Math.PI * u);
                        double lift = speedBlur * 7.0;
                        // Smooth handoff from coil (1.13, 0.85) -> fast horizontal streak -> (1.0, 1.0)
                        double streak = (1.0 - u) * 0.13 + speedBlur * 0.12;
                        sx = 1.0 + streak * (1.0 - Math.Pow(u, 3.0));
                        sy = 1.0 - ((1.0 - u) * 0.15 + speedBlur * 0.06) * (1.0 - Math.Pow(u, 3.0));
                        dispX = startOffX + (endX - startOffX) * v;
                        dispY = startOffY + (endY - startOffY) * v - lift;
                    }
                    break;
                }
                default: // HopTransition
                {
                    travel = 0.5 - 0.5 * Math.Cos(Math.PI * p);
                    baseX = startX + jx * travel;
                    baseY = startY + jy * travel;
                    double arcHeight = Math.Min(135.0, Math.Max(46.0, jumpDist * 0.26));
                    double lift = Math.Sin(Math.PI * p) * arcHeight;
                    double stretch = Math.Pow(Math.Sin(2.0 * Math.PI * p), 2) * 0.085;
                    sx = 1.0 - stretch * 0.65;
                    sy = 1.0 + stretch;
                    dispX = baseX;
                    dispY = baseY - lift;
                    break;
                }
            }
        }

        static void EvaluateLandingAbsorb(string norm, double pLand, out double sx, out double sy)
        {
            pLand = Clamp01(pLand);
            double absorb = Math.Sin(pLand * Math.PI);
            switch (norm)
            {
                case SwoopTransition:
                    sx = 1.0 + 0.09 * absorb;
                    sy = 1.0 - 0.10 * absorb;
                    break;
                case SkipTransition:
                    sx = 1.0 + 0.11 * absorb;
                    sy = 1.0 - 0.13 * absorb;
                    break;
                case WarpTransition:
                    // Gentle bloom expansion then crisp settle back to (1,1)
                    double pop = absorb * (1.0 - 0.35 * pLand);
                    sx = 1.0 + 0.09 * pop;
                    sy = 1.0 + 0.09 * pop;
                    break;
                case DashTransition:
                    sx = 1.0 + 0.13 * absorb;
                    sy = 1.0 - 0.15 * absorb;
                    break;
                default:
                    sx = 1.0 + 0.15 * absorb;
                    sy = 1.0 - 0.18 * absorb;
                    break;
            }
        }

        // Advances placement coordinates cleanly across all user-selectable transition styles.
        // Supports mid-flight path reversal back along the exact travelled trajectory if the user
        // switches windows again, and linearly interpolates pixel size with path progress.
        public static bool StepPlacementTransition(
            string style,
            double targetX,
            double targetY,
            double targetPx,
            double dt,
            ref TransitionState state,
            out double displayX,
            out double displayY)
        {
            string norm = NormalizeTransitionStyle(style);
            dt = Math.Min(0.05, Math.Max(0.001, dt));
            state.ScaleX = 1.0;
            state.ScaleY = 1.0;
            if (state.HopDir == 0) state.HopDir = 1;

            if (double.IsNaN(state.BaseX) || double.IsNaN(state.BaseY))
            {
                state.Reset(targetX, targetY, targetPx);
                displayX = targetX;
                displayY = targetY;
                return false;
            }

            if (targetPx > 0 && state.DisplayPx <= 0)
                state.DisplayPx = targetPx;

            if (norm == InstantTransition)
            {
                bool moved = Math.Abs(targetX - state.BaseX) > 0.1 || Math.Abs(targetY - state.BaseY) > 0.1 ||
                    (targetPx > 0 && Math.Abs(targetPx - state.DisplayPx) > 0.01);
                state.Reset(targetX, targetY, targetPx);
                displayX = targetX;
                displayY = targetY;
                return moved;
            }

            double dx = targetX - state.BaseX;
            double dy = targetY - state.BaseY;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            if (IsChoreographedTransition(norm))
            {
                if (state.HopActive)
                {
                    double curGoalX = state.HopDir > 0 ? state.HopEndX : state.HopStartX;
                    double curGoalY = state.HopDir > 0 ? state.HopEndY : state.HopStartY;
                    double altGoalX = state.HopDir > 0 ? state.HopStartX : state.HopEndX;
                    double altGoalY = state.HopDir > 0 ? state.HopStartY : state.HopEndY;

                    double distCur = Dist2D(targetX, targetY, curGoalX, curGoalY);
                    double distAlt = Dist2D(targetX, targetY, altGoalX, altGoalY);

                    if (distAlt < 68.0 && distAlt < distCur * 0.55)
                    {
                        // User switched back toward origin: reverse along the exact same trajectory!
                        state.HopDir = -state.HopDir;
                        state.HopReversingLand = false;
                        state.HopLandElapsed = 0;
                        if (state.HopDir > 0)
                        {
                            state.HopEndX = targetX;
                            state.HopEndY = targetY;
                            if (state.HopElapsed < state.HopChargeDur) state.HopElapsed = state.HopChargeDur;
                        }
                        else
                        {
                            state.HopStartX = targetX;
                            state.HopStartY = targetY;
                            double maxAir = state.HopChargeDur + state.HopAirDur;
                            if (state.HopElapsed > maxAir) state.HopElapsed = maxAir;
                        }
                        if (targetPx > 0)
                        {
                            if (state.HopDir > 0) state.SegEndPx = targetPx;
                            else state.SegStartPx = targetPx;
                        }
                    }
                    else if (distCur > 68.0)
                    {
                        // Jumped to a brand-new unrelated spot mid-flight: smoothly re-target from current point
                        double curPx = state.DisplayPx > 0 ? state.DisplayPx : targetPx;
                        double newAirDur, newLandDur;
                        ResolveChoreographyDurations(norm, dist, out newAirDur, out newLandDur);
                        state.HopStartX = state.BaseX;
                        state.HopStartY = state.BaseY;
                        state.HopEndX = targetX;
                        state.HopEndY = targetY;
                        state.HopTotalDist = dist;
                        state.HopDir = 1;
                        state.HopReversingLand = false;
                        state.HopLandElapsed = 0;
                        state.HopAirDur = newAirDur;
                        state.HopLandDur = newLandDur;
                        state.HopElapsed = state.HopElapsed > state.HopChargeDur ? state.HopChargeDur : state.HopElapsed;
                        if (targetPx > 0)
                        {
                            state.SegStartPx = curPx > 0 ? curPx : targetPx;
                            state.SegEndPx = targetPx;
                            state.DisplayPx = state.SegStartPx;
                        }
                    }
                    else
                    {
                        if (state.HopDir > 0)
                        {
                            state.HopEndX = targetX;
                            state.HopEndY = targetY;
                            if (targetPx > 0) state.SegEndPx = targetPx;
                        }
                        else
                        {
                            state.HopStartX = targetX;
                            state.HopStartY = targetY;
                            if (targetPx > 0) state.SegStartPx = targetPx;
                        }
                    }
                }
                else if (dist > 38.0)
                {
                    double newAirDur, newLandDur;
                    ResolveChoreographyDurations(norm, dist, out newAirDur, out newLandDur);
                    state.HopActive = true;
                    state.HopStartX = state.BaseX;
                    state.HopStartY = state.BaseY;
                    state.HopEndX = targetX;
                    state.HopEndY = targetY;
                    state.HopTotalDist = dist;
                    state.HopElapsed = 0;
                    state.HopDir = 1;
                    state.HopReversingLand = false;
                    state.HopLandElapsed = 0;
                    state.HopChargeDur = 0.0;
                    state.HopAirDur = newAirDur;
                    state.HopLandDur = newLandDur;
                    state.SegStartX = state.BaseX;
                    state.SegStartY = state.BaseY;
                    state.SegEndX = targetX;
                    state.SegEndY = targetY;
                    if (targetPx > 0)
                    {
                        state.SegStartPx = state.DisplayPx > 0 ? state.DisplayPx : targetPx;
                        state.SegEndPx = targetPx;
                        state.DisplayPx = state.SegStartPx;
                    }
                }

                if (state.HopActive)
                {
                    double cDur = state.HopChargeDur;
                    double aDur = state.HopAirDur;
                    double lDur = state.HopLandDur;

                    if (state.HopReversingLand)
                    {
                        state.HopLandElapsed += dt;
                        double revLandDur = Math.Min(0.16, lDur > 0 ? lDur : 0.14);
                        if (state.HopLandElapsed < revLandDur)
                        {
                            double p = state.HopLandElapsed / revLandDur;
                            EvaluateLandingAbsorb(norm, p, out state.ScaleX, out state.ScaleY);
                            double posFactor = 1.0 - Math.Exp(-24.0 * dt);
                            state.BaseX += (targetX - state.BaseX) * posFactor;
                            state.BaseY += (targetY - state.BaseY) * posFactor;
                            if (targetPx > 0)
                            {
                                double pxFactor = 1.0 - Math.Exp(-18.0 * dt);
                                state.DisplayPx += (targetPx - state.DisplayPx) * pxFactor;
                            }
                            state.Progress = 1.0;
                            displayX = state.BaseX;
                            displayY = state.BaseY;
                            return true;
                        }
                        if (targetPx > 0 && Math.Abs(targetPx - state.DisplayPx) > 0.008)
                        {
                            double pxFactor = 1.0 - Math.Exp(-18.0 * dt);
                            double posFactor = 1.0 - Math.Exp(-24.0 * dt);
                            state.DisplayPx += (targetPx - state.DisplayPx) * pxFactor;
                            state.BaseX += (targetX - state.BaseX) * posFactor;
                            state.BaseY += (targetY - state.BaseY) * posFactor;
                            state.ScaleX = 1.0;
                            state.ScaleY = 1.0;
                            displayX = state.BaseX;
                            displayY = state.BaseY;
                            return true;
                        }
                        bool settleRev = Dist2D(state.BaseX, state.BaseY, targetX, targetY) > 0.05 ||
                            Math.Abs(state.ScaleX - 1.0) > 0.002 ||
                            Math.Abs(state.ScaleY - 1.0) > 0.002 ||
                            (targetPx > 0 && Math.Abs(state.DisplayPx - targetPx) > 0.001);
                        state.Reset(targetX, targetY, targetPx);
                        displayX = targetX;
                        displayY = targetY;
                        return settleRev;
                    }

                    if (state.HopDir < 0)
                    {
                        bool wasInAir = state.HopElapsed > cDur;
                        state.HopElapsed -= dt;
                        if (wasInAir && state.HopElapsed <= cDur)
                        {
                            // Returned cleanly from mid-air back to origin: brief soft land absorb!
                            state.HopReversingLand = true;
                            state.HopLandElapsed = 0;
                            state.HopElapsed = cDur;
                            state.ScaleX = 1.0;
                            state.ScaleY = 1.0;
                            double posFactor = 1.0 - Math.Exp(-24.0 * dt);
                            state.BaseX += (targetX - state.BaseX) * posFactor;
                            state.BaseY += (targetY - state.BaseY) * posFactor;
                            if (targetPx > 0)
                            {
                                double pxFactor = 1.0 - Math.Exp(-18.0 * dt);
                                state.DisplayPx += (targetPx - state.DisplayPx) * pxFactor;
                            }
                            displayX = state.BaseX;
                            displayY = state.BaseY;
                            return true;
                        }
                        if (state.HopElapsed <= 0)
                        {
                            state.Reset(targetX, targetY, targetPx);
                            displayX = targetX;
                            displayY = targetY;
                            return true;
                        }
                    }
                    else
                    {
                        state.HopElapsed += dt;
                    }

                    double t = state.HopElapsed;
                    double tAir = t - cDur;
                    if (tAir < aDur)
                    {
                        double p = tAir / Math.Max(0.01, aDur);
                        double travel;
                        EvaluateChoreographyFrame(
                            norm,
                            p,
                            state.HopStartX,
                            state.HopStartY,
                            state.HopEndX,
                            state.HopEndY,
                            out travel,
                            out displayX,
                            out displayY,
                            out state.BaseX,
                            out state.BaseY,
                            out state.ScaleX,
                            out state.ScaleY);

                        if (targetPx > 0 && state.SegStartPx > 0 && state.SegEndPx > 0)
                        {
                            state.DisplayPx = state.SegStartPx + (state.SegEndPx - state.SegStartPx) * travel;
                            state.Progress = state.HopDir > 0 ? travel : (1.0 - travel);
                        }
                        return true;
                    }

                    double tLand = tAir - aDur;
                    if (tLand < lDur)
                    {
                        // Soft landing cushion absorbing momentum at target with zero scale or position snap
                        double p = tLand / Math.Max(0.01, lDur);
                        EvaluateLandingAbsorb(norm, p, out state.ScaleX, out state.ScaleY);
                        double posFactor = 1.0 - Math.Exp(-24.0 * dt);
                        state.BaseX += (state.HopEndX - state.BaseX) * posFactor;
                        state.BaseY += (state.HopEndY - state.BaseY) * posFactor;
                        if (targetPx > 0)
                        {
                            double pxFactor = 1.0 - Math.Exp(-18.0 * dt);
                            state.DisplayPx += (targetPx - state.DisplayPx) * pxFactor;
                        }
                        state.Progress = 1.0;
                        displayX = state.BaseX;
                        displayY = state.BaseY;
                        return true;
                    }

                    if (targetPx > 0 && Math.Abs(targetPx - state.DisplayPx) > 0.008)
                    {
                        double pxFactor = 1.0 - Math.Exp(-18.0 * dt);
                        double posFactor = 1.0 - Math.Exp(-24.0 * dt);
                        state.DisplayPx += (targetPx - state.DisplayPx) * pxFactor;
                        state.BaseX += (targetX - state.BaseX) * posFactor;
                        state.BaseY += (targetY - state.BaseY) * posFactor;
                        state.ScaleX = 1.0;
                        state.ScaleY = 1.0;
                        displayX = state.BaseX;
                        displayY = state.BaseY;
                        return true;
                    }

                    bool settleHop = Dist2D(state.BaseX, state.BaseY, targetX, targetY) > 0.05 ||
                        Math.Abs(state.ScaleX - 1.0) > 0.002 ||
                        Math.Abs(state.ScaleY - 1.0) > 0.002 ||
                        (targetPx > 0 && Math.Abs(state.DisplayPx - targetPx) > 0.001);
                    state.Reset(targetX, targetY, targetPx);
                    displayX = targetX;
                    displayY = targetY;
                    return settleHop;
                }
            }

            // Detect target change / reversal for continuous segment-based size interpolation & spring reversal
            double segEndDist = Dist2D(targetX, targetY, state.SegEndX, state.SegEndY);
            bool targetChanged = segEndDist > 1.5 || (targetPx > 0 && Math.Abs(targetPx - state.SegEndPx) > 0.01);
            if (targetChanged)
            {
                double oldSegLen = Dist2D(state.SegStartX, state.SegStartY, state.SegEndX, state.SegEndY);
                bool isReversing = norm == SpringTransition && oldSegLen > 12.0 &&
                    Dist2D(targetX, targetY, state.SegStartX, state.SegStartY) < oldSegLen * 0.55 &&
                    dist > 2.0;

                if (isReversing)
                {
                    // Project spring velocity onto the exact return line toward target and damp outward drift
                    double ux = dx / dist, uy = dy / dist;
                    double vProj = state.VelX * ux + state.VelY * uy;
                    if (vProj < 0) vProj *= 0.12;
                    state.VelX = vProj * ux;
                    state.VelY = vProj * uy;
                }

                if (segEndDist > 1.5 || Dist2D(state.BaseX, state.BaseY, targetX, targetY) > 1.5)
                {
                    state.SegStartX = state.BaseX;
                    state.SegStartY = state.BaseY;
                    state.SegEndX = targetX;
                    state.SegEndY = targetY;
                    if (targetPx > 0)
                    {
                        state.SegStartPx = state.DisplayPx > 0 ? state.DisplayPx : targetPx;
                        state.SegEndPx = targetPx;
                    }
                }
                else if (targetPx > 0)
                {
                    state.SegStartPx = state.DisplayPx > 0 ? state.DisplayPx : targetPx;
                    state.SegEndPx = targetPx;
                }
            }

            if (norm == SpringTransition)
            {
                state.HopActive = false;
                if (dist < 0.35 && Math.Abs(state.VelX) < 2.0 && Math.Abs(state.VelY) < 2.0)
                {
                    bool sizeSettling = targetPx > 0 && Math.Abs(targetPx - state.DisplayPx) > 0.008;
                    if (sizeSettling)
                    {
                        double factorPx = 1.0 - Math.Exp(-14.0 * dt);
                        state.DisplayPx += (targetPx - state.DisplayPx) * factorPx;
                        state.BaseX = targetX;
                        state.BaseY = targetY;
                        displayX = targetX;
                        displayY = targetY;
                        return true;
                    }
                    bool settle = state.BaseX != targetX || state.BaseY != targetY || (targetPx > 0 && Math.Abs(state.DisplayPx - targetPx) > 0.001);
                    state.Reset(targetX, targetY, targetPx);
                    displayX = targetX;
                    displayY = targetY;
                    return settle;
                }
                double stepDt = Math.Min(0.035, dt);
                const double stiffness = 190.0;
                double damp = Math.Exp(-11.0 * stepDt);
                state.VelX = (state.VelX + dx * stiffness * stepDt) * damp;
                state.VelY = (state.VelY + dy * stiffness * stepDt) * damp;
                state.BaseX += state.VelX * stepDt;
                state.BaseY += state.VelY * stepDt;

                double sdx = state.SegEndX - state.SegStartX;
                double sdy = state.SegEndY - state.SegStartY;
                double sLenSq = sdx * sdx + sdy * sdy;
                double u = sLenSq > 1.0
                    ? ((state.BaseX - state.SegStartX) * sdx + (state.BaseY - state.SegStartY) * sdy) / sLenSq
                    : 1.0;
                UpdateDisplayPxFromProgress(ref state, targetPx, u);

                displayX = state.BaseX;
                displayY = state.BaseY;
                return true;
            }

            if (dist < 0.5)
            {
                if (targetPx > 0 && Math.Abs(targetPx - state.DisplayPx) > 0.008)
                {
                    double factorPx = 1.0 - Math.Exp(-14.0 * dt);
                    state.DisplayPx += (targetPx - state.DisplayPx) * factorPx;
                    state.BaseX = targetX;
                    state.BaseY = targetY;
                    displayX = targetX;
                    displayY = targetY;
                    return true;
                }
                bool settle = state.BaseX != targetX || state.BaseY != targetY || (targetPx > 0 && Math.Abs(state.DisplayPx - targetPx) > 0.001);
                state.Reset(targetX, targetY, targetPx);
                displayX = targetX;
                displayY = targetY;
                return settle;
            }

            double speed = norm == FloatTransition ? 6.5 : 14.0;
            double factor = 1.0 - Math.Exp(-speed * dt);
            state.BaseX += dx * factor;
            state.BaseY += dy * factor;
            state.VelX = 0;
            state.VelY = 0;

            double gdx = state.SegEndX - state.SegStartX;
            double gdy = state.SegEndY - state.SegStartY;
            double gLenSq = gdx * gdx + gdy * gdy;
            double gu = gLenSq > 1.0
                ? ((state.BaseX - state.SegStartX) * gdx + (state.BaseY - state.SegStartY) * gdy) / gLenSq
                : 1.0;
            UpdateDisplayPxFromProgress(ref state, targetPx, gu);

            displayX = state.BaseX;
            displayY = state.BaseY;
            return true;
        }

        // Infers a Gemini Desktop App mood & human-readable action label from visible UI text/buttons.
        public static bool ClassifyGeminiUiSignal(
            bool hasStopButton,
            bool hasVoiceLive,
            bool hasErrorBanner,
            bool hasSearchSignal,
            bool hasBrowseSignal,
            bool hasCodeSignal,
            bool hasThinkingSignal,
            double streamingSeconds,
            out MascotMood mood,
            out string actionLabel)
        {
            if (hasErrorBanner)
            {
                mood = MascotMood.Error;
                actionLabel = "Gemini hit an error";
                return true;
            }
            if (hasVoiceLive)
            {
                mood = MascotMood.Listening;
                actionLabel = "Gemini Live · Listening";
                return true;
            }
            if (!hasStopButton && !hasSearchSignal && !hasBrowseSignal && !hasThinkingSignal && !hasCodeSignal)
            {
                mood = MascotMood.Idle;
                actionLabel = "At rest · Ready";
                return false;
            }
            if (hasSearchSignal)
            {
                mood = MascotMood.Searching;
                actionLabel = "Searching the web";
                return true;
            }
            if (hasBrowseSignal)
            {
                mood = MascotMood.Browsing;
                actionLabel = "Reading sources";
                return true;
            }
            if (hasCodeSignal)
            {
                mood = MascotMood.Working;
                actionLabel = "Writing in Canvas / Code";
                return true;
            }
            if (hasThinkingSignal || streamingSeconds < 2.2)
            {
                mood = MascotMood.Thinking;
                actionLabel = "Thinking in Gemini";
                return true;
            }
            // Fallback whenever Gemini is streaming and specific activity isn't exposed
            mood = MascotMood.Working;
            actionLabel = "Generating response";
            return true;
        }

        public static readonly RgbColor AgyBlueCore = new RgbColor(0x1E, 0x78, 0xFF);
        public static readonly RgbColor AgyBlueLeg = new RgbColor(0x2C, 0x86, 0xFF);
        public static readonly RgbColor AgyGold = new RgbColor(0xF8, 0xC6, 0x18);
        public static readonly RgbColor AgyLime = new RgbColor(0x4E, 0xC4, 0x46);
        public static readonly RgbColor AgyTeal = new RgbColor(0x1F, 0xA8, 0xD8);
        public static readonly RgbColor AgyOrange = new RgbColor(0xFA, 0x74, 0x20);
        public static readonly RgbColor AgyCoral = new RgbColor(0xEF, 0x44, 0x3A);
        public static readonly RgbColor AgyViolet = new RgbColor(0x7B, 0x61, 0xEC);

        public static readonly RgbColor DarkTop = new RgbColor(0x44, 0x44, 0x4A);
        public static readonly RgbColor DarkMid = new RgbColor(0x2C, 0x2C, 0x31);
        public static readonly RgbColor DarkLeg = new RgbColor(0x18, 0x18, 0x1B);
        public static readonly RgbColor DarkRim = new RgbColor(0x6E, 0x6E, 0x78);

        // 30 x 27 Antigravity Arch silhouette (1.55x resolution derived from oglogo/Google-Antigravity-Icon-Full-Color.svg)
        public static readonly string[] AgyArchMask =
        {
            ".............####.............",
            "...........########...........",
            "..........##########..........",
            "..........##########..........",
            ".........############.........",
            ".........############.........",
            "........##############........",
            "........##############........",
            "........##############........",
            "........##############........",
            ".......################.......",
            ".......################.......",
            ".......################.......",
            "......##################......",
            "......#######....#######......",
            "......######......######......",
            ".....######........######.....",
            ".....#####..........#####.....",
            ".....####............####.....",
            "....#####............#####....",
            "....####..............####....",
            "...#####..............#####...",
            "...####................####...",
            "..####..................####..",
            ".####....................####.",
            "####......................####",
            "###........................###",
        };

        // Alternating one-leg hop masks preserving 100% exact Idle body colors per pixel (30 x 27)
        public static readonly string[] AgyDanceLeftMask =
        {
            ".............####.............",
            "...........########...........",
            "..........##########..........",
            "..........##########..........",
            ".........############.........",
            ".........############.........",
            "........##############........",
            "........##############........",
            "........##############........",
            "........##############........",
            ".......################.......",
            ".......################.......",
            ".......################.......",
            "......##################......",
            "......#######....#######......",
            "......######......######......",
            ".....######........######.....",
            ".....#####..........#####.....",
            ".....####............####.....",
            "....#####............#####....",
            "....####..............####....",
            "...#####..............#####...",
            "...####................######.",
            "..####..................#####.",
            ".####.........................",
            "####..........................",
            "###...........................",
        };

        public static readonly string[] AgyDanceRightMask =
        {
            ".............####.............",
            "...........########...........",
            "..........##########..........",
            "..........##########..........",
            ".........############.........",
            ".........############.........",
            "........##############........",
            "........##############........",
            "........##############........",
            "........##############........",
            ".......################.......",
            ".......################.......",
            ".......################.......",
            "......##################......",
            "......#######....#######......",
            "......######......######......",
            ".....######........######.....",
            ".....#####..........#####.....",
            ".....####............####.....",
            "....#####............#####....",
            "....####..............####....",
            "...#####..............#####...",
            ".######................####...",
            ".#####..................####..",
            ".........................####.",
            "..........................####",
            "...........................###",
        };

        // Editable 22 x 10 pixel-art headphones mask (0.5px grid, centered at x = 5.5):
        //  'O' = headband frame & outer cup shell, 'C' = inner ear cushion, 'A' = glowing skin accent stripe
        public static readonly string[] HeadphonesMask =
        {
            ".......OOOOOOOO.......",
            "......O........O......",
            ".....O..........O.....",
            ".....O..........O.....",
            "....OC..........CO....",
            "...OAC..........CAO...",
            "...OAC..........CAO...",
            "...OAC..........CAO...",
            "...OAC..........CAO...",
            "....OC..........CO....",
        };

        // Editable 22 x 7 pixel-art New Year's cap mask (0.5px grid, centered at x = 5.5):
        //  'R' = crimson cap fabric, 'S' = shaded fold on drooping tip,
        //  'W' = fluffy white fur brim highlight, 'F' = softer white fur lower rim,
        //  'G' = festive gold New Year emblem, 'P' = drooping pom-pom
        public static readonly string[] NewYearsCapMask =
        {
            "........RRRRR.........",
            ".....SSRRRRRRR........",
            "...PPSSRRRRRRRRR......",
            "..PPP..RRRRRRRRRR.....",
            "...P...RRRRRRRRRR.....",
            ".....WWWWWGGWWWWW.....",
            ".....FFFFFFFFFFFF.....",
        };

        // Tapered snug-fit 22 x 7 cap tailored to Gemini's angled top sparkle spire
        public static readonly string[] GeminiNewYearsCapMask =
        {
            ".........RRRR.........",
            ".......SSRRRRR........",
            ".....PPSSRRRRRR.......",
            "....PPP..RRRRRRR......",
            ".....P...RRRRRRR......",
            ".......WWWGGWWW.......",
            "......FFFFFFFFFF......",
        };

        public static double GetNewYearsCapY(string skin, bool compact)
        {
            bool isGemini = NormalizeSkin(skin) == GeminiSkin;
            if (isGemini) return compact ? 0.05 : -0.45;
            return compact ? 0.15 : -1.45;
        }

        // Compact rounded capsule for Sleeping (30 x 27)
        public static readonly string[] AgyCompactMask =
        {
            "..............................",
            "..............................",
            "..............................",
            "..............................",
            "..............................",
            "..............................",
            ".........############.........",
            "........##############........",
            ".......################.......",
            "......##################......",
            "......##################......",
            "......##################......",
            "......##################......",
            "......##################......",
            "......##################......",
            "......##################......",
            "......##################......",
            "......##################......",
            ".......################.......",
            "........##############........",
            ".........############.........",
            "..............................",
            "..............................",
            "..............................",
            "..............................",
            "..............................",
            "..............................",
        };

        // Exact 28 x 28 4-way symmetric pixel silhouette rasterized from official oglogo/google-gemini.svg (1.55x resolution)
        public static readonly string[] GeminiSparkleMask =
        {
            ".............##.............",
            ".............##.............",
            ".............##.............",
            "............####............",
            "............####............",
            "...........######...........",
            "..........########..........",
            "..........########..........",
            ".........##########.........",
            "........############........",
            "......################......",
            ".....##################.....",
            "...######################...",
            "############################",
            "############################",
            "...######################...",
            ".....##################.....",
            "......################......",
            "........############........",
            ".........##########.........",
            "..........########..........",
            "..........########..........",
            "...........######...........",
            "............####............",
            "............####............",
            ".............##.............",
            ".............##.............",
            ".............##.............",
        };

        public static readonly string[] GeminiDanceLeftMask =
        {
            "............##..............",
            "............##..............",
            "............##..............",
            "...........####.............",
            "...........####.............",
            "..........######............",
            ".........########...........",
            ".........########...........",
            "........##########..........",
            ".......############.........",
            "......################......",
            ".....##################.....",
            "...######################...",
            "############################",
            "############################",
            "...######################...",
            ".....##################.....",
            "......################......",
            ".........############.......",
            "..........##########........",
            "...........########.........",
            "...........########.........",
            "............######..........",
            "............####............",
            "............####............",
            "..............##............",
            "..............##............",
            "..............##............",
        };

        public static readonly string[] GeminiDanceRightMask =
        {
            "..............##............",
            "..............##............",
            "..............##............",
            ".............####...........",
            ".............####...........",
            "............######..........",
            "...........########.........",
            "...........########.........",
            "..........##########........",
            ".........############.......",
            "......################......",
            ".....##################.....",
            "...######################...",
            "############################",
            "############################",
            "...######################...",
            ".....##################.....",
            "......################......",
            ".......############.........",
            "........##########..........",
            ".........########...........",
            ".........########...........",
            "..........######............",
            "............####............",
            "............####............",
            "............##..............",
            "............##..............",
            "............##..............",
        };

        public static readonly string[] GeminiCompactMask =
        {
            "............................",
            "............................",
            "............................",
            "............................",
            ".............##.............",
            "............####............",
            "...........######...........",
            "..........########..........",
            ".........##########.........",
            "........############........",
            "......################......",
            ".....##################.....",
            "....####################....",
            "...######################...",
            "...######################...",
            "....####################....",
            ".....##################.....",
            "......################......",
            "........############........",
            ".........##########.........",
            "..........########..........",
            "...........######...........",
            "............####............",
            ".............##.............",
            "............................",
            "............................",
            "............................",
            "............................",
        };

        public static string NormalizeSkin(string skin)
        {
            if (string.Equals(skin, DarkSkin, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "obsidian", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "monochrome", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "antigravity-dark", StringComparison.OrdinalIgnoreCase))
                return DarkSkin;
            if (string.Equals(skin, LightSkin, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "white", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "day", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "antigravity-light", StringComparison.OrdinalIgnoreCase))
                return LightSkin;
            if (string.Equals(skin, GeminiSkin, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "sparkle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skin, "gemini-sparkle", StringComparison.OrdinalIgnoreCase))
                return GeminiSkin;
            return ClassicSkin;
        }

        public static bool ShouldShowMusicNotes(MascotMood mood, bool isDancing)
        {
            return (mood == MascotMood.Idle && !isDancing) || mood == MascotMood.Sleeping;
        }

        public static string CleanNowPlayingTitle(string rawTitle)
        {
            if (string.IsNullOrWhiteSpace(rawTitle)) return "";
            string s = rawTitle.Trim();
            string[] suffixes =
            {
                " - Google Chrome", " - Microsoft Edge", " — Mozilla Firefox", " - Mozilla Firefox",
                " - Brave", " - Arc", " - Opera", " - YouTube", " - YouTube Music",
                " | YouTube", " - SoundCloud", " - VLC media player"
            };
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < suffixes.Length; i++)
                {
                    if (s.EndsWith(suffixes[i], StringComparison.OrdinalIgnoreCase) && s.Length > suffixes[i].Length + 2)
                    {
                        s = s.Substring(0, s.Length - suffixes[i].Length).Trim();
                        changed = true;
                    }
                }
            }
            if (s.Equals("New Tab", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Google Chrome", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Microsoft Edge", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Mozilla Firefox", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Spotify", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Spotify Free", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Spotify Premium", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Windows Media Player", StringComparison.OrdinalIgnoreCase))
                return "";
            return s;
        }

        public static void NormalizeLookOffset(double dx, double dy, out double nx, out double ny)
        {
            nx = Math.Max(-1.0, Math.Min(1.0, Math.Tanh(dx / 220.0)));
            ny = Math.Max(-1.0, Math.Min(1.0, Math.Tanh(dy / 160.0)));
        }

        public static int ResolveOrbCount(int activeSessionCount)
        {
            if (activeSessionCount <= 0) return 3;
            return Math.Max(2, Math.Min(8, activeSessionCount));
        }

        // Smoothed audio playback detector shared across Windows (WASAPI) and macOS/Linux (CoreAudio/ALSA):
        // Simple, immediate music detection: turns on as soon as output audio is heard,
        // holds briefly (1.2s) across soft gaps, and suppresses automatically during Voice Mode.
        public const float MusicActivePeakThreshold = 0.0004f;
        public const double MusicSilenceHoldSeconds = 2.8;

        public static bool UpdateMusicPlaybackState(
            float peak,
            bool inVoiceMode,
            DateTime nowUtc,
            ref DateTime audioFirstSeenUtc,
            ref DateTime lastAudioActiveUtc,
            ref bool wasPlaying)
        {
            if (inVoiceMode)
            {
                audioFirstSeenUtc = DateTime.MinValue;
                lastAudioActiveUtc = DateTime.MinValue;
                wasPlaying = false;
                return false;
            }

            if (peak > MusicActivePeakThreshold)
            {
                audioFirstSeenUtc = nowUtc;
                lastAudioActiveUtc = nowUtc;
                wasPlaying = true;
                return true;
            }

            if (wasPlaying && lastAudioActiveUtc != DateTime.MinValue &&
                (nowUtc - lastAudioActiveUtc).TotalSeconds <= MusicSilenceHoldSeconds)
            {
                return true;
            }

            audioFirstSeenUtc = DateTime.MinValue;
            wasPlaying = false;
            return false;
        }

        // Prevents the hover-card song badge from twitching between the track title and empty/"Audio Playing"
        // across soft musical beats or transient per-session peak drops while playback remains active.
        public static string ResolveStableNowPlayingTrack(
            bool isPlayingMusic,
            string probedTrack,
            DateTime nowUtc,
            ref string cachedTrack,
            ref DateTime lastTrackSeenUtc)
        {
            if (!isPlayingMusic)
            {
                cachedTrack = "";
                lastTrackSeenUtc = DateTime.MinValue;
                return "";
            }
            if (!string.IsNullOrWhiteSpace(probedTrack))
            {
                cachedTrack = probedTrack.Trim();
                lastTrackSeenUtc = nowUtc;
                return cachedTrack;
            }
            if (!string.IsNullOrEmpty(cachedTrack))
                return cachedTrack;
            return "";
        }

        public static string FormatQuotaScopeBadge(QuotaLimitScope scope)
        {
            switch (scope)
            {
                case QuotaLimitScope.FiveHour: return "5H";
                case QuotaLimitScope.Weekly: return "WK";
                case QuotaLimitScope.Both: return "5+W";
                default: return "5H";
            }
        }

        public static string FormatQuotaScopeLabel(QuotaLimitScope scope)
        {
            switch (scope)
            {
                case QuotaLimitScope.FiveHour: return "5-hour limit low";
                case QuotaLimitScope.Weekly: return "Weekly limit low";
                case QuotaLimitScope.Both: return "5-hour & weekly limits low";
                default: return "Model quota low";
            }
        }

        public static string FormatModelDisplayName(string rawModelId)
        {
            if (string.IsNullOrWhiteSpace(rawModelId)) return "";
            string s = rawModelId.Trim();
            string lower = s.ToLowerInvariant();
            if (lower.Contains("hydrogen")) return "Gemini (High)";
            if (lower.StartsWith("gemini-", StringComparison.Ordinal) || lower.StartsWith("claude-", StringComparison.Ordinal) || lower.StartsWith("gpt-", StringComparison.Ordinal))
            {
                string[] parts = s.Split('-');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Length > 0)
                        parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
                }
                return string.Join(" ", parts);
            }
            return s;
        }

        static bool ContainsWholeWord(string haystack, string word)
        {
            int idx = 0;
            while ((idx = haystack.IndexOf(word, idx, StringComparison.Ordinal)) >= 0)
            {
                bool leftOk = idx == 0 || !char.IsLetterOrDigit(haystack[idx - 1]);
                int end = idx + word.Length;
                bool rightOk = end >= haystack.Length || !char.IsLetterOrDigit(haystack[end]);
                if (leftOk && rightOk) return true;
                idx += word.Length;
            }
            return false;
        }

        public static bool ParseQuotaSignal(
            string text,
            out bool isExhausted,
            out bool isLowQuota,
            out QuotaLimitScope scope,
            out string resetText)
        {
            isExhausted = false;
            isLowQuota = false;
            scope = QuotaLimitScope.None;
            resetText = "";
            if (string.IsNullOrWhiteSpace(text)) return false;

            string low = text.ToLowerInvariant();
            bool mentionsFiveHour =
                low.Contains("5 hour") || low.Contains("5-hour") || low.Contains("5hr") ||
                low.Contains("5h ") || low.Contains("5h limit") || low.Contains("5h usage") ||
                low.Contains("daily limit") || low.Contains("daily usage");
            bool mentionsWeekly =
                low.Contains("weekly") || low.Contains("7-day") || low.Contains("7 day") || low.Contains("this week");
            if (mentionsFiveHour && mentionsWeekly) scope = QuotaLimitScope.Both;
            else if (mentionsWeekly) scope = QuotaLimitScope.Weekly;
            else if (mentionsFiveHour) scope = QuotaLimitScope.FiveHour;

            bool hasLowWord = ContainsWholeWord(low, "low");
            bool hasQuotaWord =
                low.Contains("quota") || low.Contains("rate limit") || low.Contains("rate-limit") ||
                low.Contains("usage limit") || low.Contains("resource_exhausted") || low.Contains("code 429") ||
                low.Contains("credits") || low.Contains("approaching limit") ||
                low.Contains("low usage") || low.Contains("usage finished") ||
                low.Contains("usage exhausted") || low.Contains("out of usage") ||
                low.Contains("limit reached") || low.Contains("limit exceeded") ||
                low.Contains("5-hour limit") || low.Contains("5 hour limit") || low.Contains("5h limit") ||
                low.Contains("weekly limit") || low.Contains("daily limit") ||
                ((mentionsFiveHour || mentionsWeekly) && (low.Contains("usage") || low.Contains("limit") || hasLowWord || low.Contains("left") || low.Contains("remaining") || low.Contains("used") || low.Contains("reset")));
            if (!hasQuotaWord) return false;

            int pctLeft = -1, pctUsed = -1;
            int pctIdx = low.IndexOf('%');
            if (pctIdx > 0)
            {
                int s = pctIdx - 1;
                while (s >= 0 && low[s] >= '0' && low[s] <= '9') s--;
                int val;
                if (int.TryParse(low.Substring(s + 1, pctIdx - s - 1), out val) && val >= 0 && val <= 100)
                {
                    if (low.Contains("left") || low.Contains("remaining")) pctLeft = val;
                    else if (low.Contains("used") || low.Contains("consumed")) pctUsed = val;
                }
            }

            if (low.Contains("resource_exhausted") || low.Contains("code 429") ||
                low.Contains("quota reached") || low.Contains("quota exceeded") ||
                low.Contains("limit reached") || low.Contains("limit exceeded") ||
                low.Contains("out of credits") || low.Contains("out of usage") ||
                low.Contains("usage finished") || low.Contains("usage exhausted") ||
                low.Contains("exhausted") || pctLeft == 0 || pctUsed == 100)
            {
                isExhausted = true;
            }
            else if (hasLowWord || low.Contains("approaching") ||
                low.Contains("running out") || low.Contains("almost out") || low.Contains("nearly at") ||
                (pctLeft > 0 && pctLeft <= 25) || (pctUsed >= 75 && pctUsed < 100))
            {
                isLowQuota = true;
            }

            resetText = ExtractResetWindowText(text);
            return isExhausted || isLowQuota;
        }

        public static string ExtractResetWindowText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string[] markers = { "resets in ", "reset in ", "try again in ", "resets at ", "reset at ", "available at ", "resets on " };
            string low = text.ToLowerInvariant();
            for (int i = 0; i < markers.Length; i++)
            {
                int idx = low.IndexOf(markers[i], StringComparison.Ordinal);
                if (idx < 0) continue;
                int end = idx;
                while (end < text.Length && end - idx < 42 && text[end] != '.' && text[end] != '\n' && text[end] != '\r' && text[end] != ';' && text[end] != ')')
                    end++;
                string raw = text.Substring(idx, end - idx).Trim();
                if (raw.Length > 0)
                    return char.ToUpperInvariant(raw[0]) + raw.Substring(1);
            }
            return "";
        }

        public static RgbColor BodyRgbAt(bool isDark, double x, double y)
        {
            return BodyRgbAt(isDark ? DarkSkin : ClassicSkin, x, y);
        }

        public static RgbColor BodyRgbAt(string skin, double x, double y)
        {
            string norm = NormalizeSkin(skin);
            double u = Math.Max(0.0, Math.Min(1.0, (x - 0.5) / 9.5));
            double v = Math.Max(0.0, Math.Min(1.0, y / 8.5));
            if (norm == DarkSkin) return DarkArchPixel(u, v, false, false, true, false);
            if (norm == LightSkin) return LightArchPixel(u, v, false, false, true, false);
            if (norm == GeminiSkin) return GeminiPixel(u, v, false, false, false, false);
            return OfficialArchPixel(u, v, false, false, false);
        }

        // Exact color field sampled from oglogo/google-gemini.svg:
        //  - Top point: Coral Red (#FA4441)
        //  - Left point: Google Gold Yellow (#F8BF12)
        //  - Bottom point: Emerald Green (#12BA62)
        //  - Center & Right body: Luminous Gemini Blue (#4193E8 -> #3287FE)
        //  - Warm transition arcs on top-left (#EC7A45) and bottom-left (#7ECA58)
        public static RgbColor GeminiPixel(double u, double v, bool compact, bool topEdge, bool sideEdge, bool bottomEdge)
        {
            if (compact) v = Math.Max(0.06, Math.Min(0.94, (v - 0.14) / 0.72));

            var gemBlueMid = new RgbColor(0x41, 0x93, 0xE8);
            var gemBlueRight = new RgbColor(0x32, 0x87, 0xFE);
            var gemOrangeArc = new RgbColor(0xEC, 0x7A, 0x45);
            var gemLimeArc = new RgbColor(0x7E, 0xCA, 0x58);
            var gemRedTop = new RgbColor(0xFA, 0x44, 0x41);
            var gemYellowLeft = new RgbColor(0xF8, 0xBF, 0x12);
            var gemGreenBot = new RgbColor(0x12, 0xBA, 0x62);

            RgbColor c = LerpRgb(gemBlueMid, gemBlueRight, Math.Max(0.0, Math.Min(1.0, (u - 0.45) / 0.45)));

            double wOrg = Gauss(u, v, 0.30, 0.32, 0.12, 0.13);
            c = LerpRgb(c, gemOrangeArc, Math.Min(1.0, wOrg * 0.85));

            double wLim = Gauss(u, v, 0.30, 0.68, 0.12, 0.13);
            c = LerpRgb(c, gemLimeArc, Math.Min(1.0, wLim * 0.85));

            double wRed = Gauss(u, v, 0.46, 0.04, 0.19, 0.18);
            c = LerpRgb(c, gemRedTop, Math.Min(1.0, wRed * 1.12));

            double wYel = Gauss(u, v, 0.04, 0.50, 0.22, 0.18);
            c = LerpRgb(c, gemYellowLeft, Math.Min(1.0, wYel * 1.14));

            double wGrn = Gauss(u, v, 0.46, 0.96, 0.19, 0.18);
            c = LerpRgb(c, gemGreenBot, Math.Min(1.0, wGrn * 1.12));

            if (topEdge && u > 0.52) c = ShiftLight(c, 0.05);
            else if (bottomEdge && v > 0.85) c = ShiftLight(c, -0.04);
            return c;
        }

        // Exact vivid premultiplied color distribution matched to oglogo/Google-Antigravity-Icon-Full-Color.svg
        public static RgbColor OfficialArchPixel(double u, double v, bool compact, bool topEdge, bool innerArch)
        {
            if (compact) v = Math.Max(0.04, Math.Min(0.96, (v - 0.16) / 0.68));

            var svgBlue = new RgbColor(0x31, 0x86, 0xFF);
            var svgGreen = new RgbColor(0x00, 0xC4, 0x62);
            var svgYellowGlow = new RgbColor(0xF8, 0xCE, 0x16);
            var svgGold = new RgbColor(0xFB, 0xBC, 0x04);
            var svgCoral = new RgbColor(0xFC, 0x41, 0x3D);
            var svgLavender = new RgbColor(0x6D, 0x8A, 0xF8);

            RgbColor c = svgBlue;

            double wGreen = Gauss(u, v, 0.24, 0.36, 0.14, 0.21);
            c = LerpRgb(c, svgGreen, Math.Min(0.92, wGreen * 0.92));

            double wYellow = Gauss(u, v, 0.34, 0.14, 0.15, 0.15);
            c = LerpRgb(c, svgYellowGlow, Math.Min(0.92, wYellow * 0.88));

            double wGold = Gauss(u, v, 0.45, 0.04, 0.14, 0.14);
            c = LerpRgb(c, svgGold, Math.Min(0.95, wGold * 0.90));

            double wCoral = Gauss(u, v, 0.64, 0.16, 0.15, 0.22);
            c = LerpRgb(c, svgCoral, Math.Min(0.96, wCoral * 0.96));

            double wLav = Gauss(u, v, 0.72, 0.44, 0.11, 0.15);
            c = LerpRgb(c, svgLavender, Math.Min(0.70, wLav * 0.68));

            double wLegs = Gauss(u, v, 0.50, 0.72, 0.38, 0.26);
            c = LerpRgb(c, svgBlue, Math.Min(0.75, wLegs * 0.65));

            if (topEdge && u < 0.60) c = ShiftLight(c, 0.05);
            return c;
        }

        // Exact luminance-inverted Light Remake mirroring DarkArchPixel
        public static RgbColor LightArchPixel(double u, double v, bool compact, bool topEdge, bool sideEdge, bool bottomEdge)
        {
            RgbColor d = DarkArchPixel(u, v, compact, topEdge, sideEdge, bottomEdge);
            return new RgbColor((byte)(255 - d.R), (byte)(255 - d.G), (byte)(255 - d.B));
        }

        public static RgbColor DarkArchPixel(double u, double v, bool compact, bool topEdge, bool sideEdge, bool bottomEdge)
        {
            if (compact) v = Math.Max(0.05, Math.Min(0.95, (v - 0.16) / 0.68));

            RgbColor c = v < 0.45
                ? LerpRgb(DarkTop, DarkMid, v / 0.45)
                : LerpRgb(DarkMid, DarkLeg, (v - 0.45) / 0.55);

            double crownGlow = Gauss(u, v, 0.52, 0.16, 0.22, 0.20);
            c = ShiftLight(c, crownGlow * 0.14);

            if (topEdge) c = LerpRgb(c, DarkRim, 0.58);
            else if (sideEdge) c = LerpRgb(c, DarkRim, 0.34);
            else if (bottomEdge && v < 0.72) c = ShiftLight(c, -0.18);

            return c;
        }

        // Renders a cached 1-frame BGRA thumbnail for quick-switcher UI buttons with zero UIElement overhead.
        public static byte[] RenderSkinThumbnailBgra(string skin, out int w, out int h)
        {
            string norm = NormalizeSkin(skin);
            bool isDark = norm == DarkSkin;
            bool isLight = norm == LightSkin;
            bool isGemini = norm == GeminiSkin;
            string[] mask = isGemini ? GeminiSparkleMask : AgyArchMask;
            h = mask.Length;
            w = mask[0].Length;
            byte[] px = new byte[w * h * 4];

            for (int r = 0; r < h; r++)
            {
                string row = mask[r];
                for (int c = 0; c < w; c++)
                {
                    if (row[c] != '#') continue;
                    bool hasLeft = c > 0 && row[c - 1] == '#';
                    bool hasRight = c + 1 < w && row[c + 1] == '#';
                    bool hasTop = r > 0 && mask[r - 1][c] == '#';
                    bool hasBottom = r + 1 < h && mask[r + 1][c] == '#';
                    double u = w > 1 ? c / (double)(w - 1) : 0.5;
                    double v = h > 1 ? r / (double)(h - 1) : 0.5;

                    RgbColor col = isDark
                        ? DarkArchPixel(u, v, false, !hasTop, !hasLeft || !hasRight, !hasBottom)
                        : isLight
                            ? LightArchPixel(u, v, false, !hasTop, !hasLeft || !hasRight, !hasBottom)
                            : isGemini
                                ? GeminiPixel(u, v, false, !hasTop, !hasLeft || !hasRight, !hasBottom)
                                : OfficialArchPixel(u, v, false, !hasTop, !hasBottom && v >= 0.44 && v <= 0.72 && u >= 0.30 && u <= 0.70);

                    int idx = (r * w + c) * 4;
                    px[idx + 0] = col.B;
                    px[idx + 1] = col.G;
                    px[idx + 2] = col.R;
                    px[idx + 3] = 255;
                }
            }

            byte eR = isLight ? (byte)0x18 : (byte)0xFF, eG = isLight ? (byte)0x18 : (byte)0xFF, eB = isLight ? (byte)0x1B : (byte)0xFF;
            byte pR = isLight ? (byte)0xFF : (byte)0x0F, pG = isLight ? (byte)0xFF : (byte)0x17, pB = isLight ? (byte)0xFF : (byte)0x2A;
            int gemShift = isGemini ? 1 : 0;
            int[] eyeCols = isGemini ? new[] { 10, 16 } : new[] { 10, 17 };
            foreach (int ex in eyeCols)
            {
                for (int dr = 0; dr < 3; dr++)
                {
                    for (int dc = 0; dc < 2; dc++)
                    {
                        int rr = 9 + gemShift + dr;
                        int cc = ex + dc;
                        if (rr >= 0 && rr < h && cc >= 0 && cc < w)
                        {
                            int idx = (rr * w + cc) * 4;
                            bool pupil = dr >= 1 && dc == 1;
                            px[idx + 0] = pupil ? pB : eB;
                            px[idx + 1] = pupil ? pG : eG;
                            px[idx + 2] = pupil ? pR : eR;
                            px[idx + 3] = 255;
                        }
                    }
                }
            }

            foreach (var pt in new[] { new[] { 4, 24 }, new[] { 5, 23 }, new[] { 5, 24 }, new[] { 5, 25 }, new[] { 6, 24 } })
            {
                int rr = pt[0], cc = pt[1];
                if (rr >= 0 && rr < h && cc >= 0 && cc < w)
                {
                    int idx = (rr * w + cc) * 4;
                    px[idx + 0] = 0xE8; px[idx + 1] = 0xF6; px[idx + 2] = 0xFF; px[idx + 3] = 255;
                }
            }

            return px;
        }

        static double Gauss(double u, double v, double mu, double mv, double su, double sv)
        {
            double du = (u - mu) / su;
            double dv = (v - mv) / sv;
            return Math.Exp(-0.5 * (du * du + dv * dv));
        }

        static RgbColor LerpRgb(RgbColor a, RgbColor b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return new RgbColor(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        static RgbColor ShiftLight(RgbColor c, double delta)
        {
            if (delta >= 0)
                return new RgbColor(
                    (byte)Math.Min(255, Math.Round(c.R + (255 - c.R) * delta)),
                    (byte)Math.Min(255, Math.Round(c.G + (255 - c.G) * delta)),
                    (byte)Math.Min(255, Math.Round(c.B + (255 - c.B) * delta)));
            double k = 1 + delta;
            return new RgbColor(
                (byte)Math.Max(0, Math.Round(c.R * k)),
                (byte)Math.Max(0, Math.Round(c.G * k)),
                (byte)Math.Max(0, Math.Round(c.B * k)));
        }

        public static bool RectCoversScreen(
            double wLeft, double wTop, double wRight, double wBottom,
            double sLeft, double sTop, double sRight, double sBottom,
            double tolerance = 1.0)
        {
            if (sRight <= sLeft || sBottom <= sTop) return false;
            if (wRight <= wLeft || wBottom <= wTop) return false;
            return wLeft <= sLeft + tolerance && wTop <= sTop + tolerance &&
                   wRight >= sRight - tolerance && wBottom >= sBottom - tolerance;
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
            if (previewMode || menuActive) return false;
            if (hideInFullscreen && otherAppFullscreen) return true;
            bool anyRunning = isAppOpen || hasActiveCli;
            if (hideWhenInactive && !anyRunning) return true;
            bool hasVisibleTarget = (isAppOpen && !isAppMinimized) || hasVisibleCli;
            bool anyMinimized = isAppMinimized || isCliMinimized;
            if (hideWhenMinimized && anyMinimized && !hasVisibleTarget) return true;
            return false;
        }

        public const int IdleSnowFlakeCount = 16;

        public struct SnowFlakeSample
        {
            public double X;
            public double Y;
            public double Size;
            public double Alpha;
            public bool Background;
            public bool Star;
        }

        // Deterministic parametric winter snowfall in mascot local coordinates (X: -2.8..13.8, Y: -3.2..8.6)
        public static SnowFlakeSample SampleIdleSnowFlake(int index, double tSec)
        {
            uint h = unchecked((uint)((index + 1) * 2654435761u));
            double r1 = (h & 0xFF) / 255.0;
            double r2 = ((h >> 8) & 0xFF) / 255.0;
            double r3 = ((h >> 16) & 0xFF) / 255.0;

            bool background = (index % 2) == 1;
            bool star = !background && (index == 0 || index == 8);
            double slot = (index + 0.5) / IdleSnowFlakeCount;
            double baseX = -2.8 + slot * 16.6 + (r1 - 0.5) * 0.9;
            double speed = background ? (0.11 + r2 * 0.06) : (0.16 + r2 * 0.08);
            double progress = (tSec * speed + r3) % 1.0;
            if (progress < 0) progress += 1.0;

            double y = -3.2 + progress * 11.8;
            double sway = Math.Sin(tSec * (1.2 + r1 * 0.9) + r2 * 6.28318) * (background ? 0.45 : 0.68);
            double fadeIn = Math.Min(1.0, progress / 0.16);
            double fadeOut = Math.Min(1.0, (1.0 - progress) / 0.20);
            double env = Math.Max(0.0, Math.Min(fadeIn, fadeOut));
            double maxAlpha = background ? 0.50 : 0.88;

            return new SnowFlakeSample
            {
                X = baseX + sway,
                Y = y,
                Size = background ? 0.28 : (star ? 0.36 : 0.38 + r1 * 0.08),
                Alpha = env * maxAlpha,
                Background = background,
                Star = star
            };
        }
    }
}
