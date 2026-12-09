using System;
using System.IO;
using AgyPet;

namespace AgyPet.CrossTests
{
    static class CrossTests
    {
        static int passed, failed;

        [STAThread]
        static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Run("Shared MascotCore palette & masks render vibrant Classic & crisp Dark skins", () =>
            {
                AssertEq("classic", MascotCore.NormalizeSkin(null));
                AssertEq("dark", MascotCore.NormalizeSkin("obsidian"));
                var topCenter = MascotCore.OfficialArchPixel(0.42, 0.08, false, true, false);
                var bottomLeg = MascotCore.OfficialArchPixel(0.15, 0.90, false, false, false);
                AssertTrue(topCenter.R > 200 && topCenter.G > 110, "Official top should be gold/orange");
                AssertTrue(bottomLeg.B > 200 && bottomLeg.B > bottomLeg.R, "Official leg should be blue");

                var arm = MascotCore.BodyRgbAt(false, 1.5, 4.8);
                var expected = MascotCore.OfficialArchPixel((1.5 - 0.5) / 9.5, 4.8 / 8.5, false, false, false);
                AssertEq(expected.R, arm.R);
                AssertEq(expected.G, arm.G);
                AssertEq(expected.B, arm.B);

                var darkArm = MascotCore.BodyRgbAt(true, 1.5, 4.8);
                var expectedDark = MascotCore.DarkArchPixel((1.5 - 0.5) / 9.5, 4.8 / 8.5, false, false, true, false);
                AssertEq(expectedDark.R, darkArm.R);
                AssertEq(expectedDark.G, darkArm.G);
                AssertEq(expectedDark.B, darkArm.B);

                AssertTrue(!Equals(PetTheme.DotBrushForMood(MascotMood.Multitasking, true), PetTheme.DotBrushForMood(MascotMood.Idle, true)),
                    "Cross hover card dark dots must separate Multitasking from Idle");

                AssertEq(3, MascotCore.ResolveOrbCount(0));
                AssertEq(2, MascotCore.ResolveOrbCount(2));
                AssertEq(6, MascotCore.ResolveOrbCount(6));
                AssertEq(8, MascotCore.ResolveOrbCount(14));
            });

            Run("Procedural PNG icon encodes valid signature & RGBA dimensions without System.Drawing", () =>
            {
                byte[] png = PetTheme.RenderMascotPng(32, false);
                byte[] pngDark = PetTheme.RenderMascotPng(32, true);
                AssertTrue(png != null && png.Length > 200, "PNG output should be non-empty");
                AssertTrue(pngDark != null && pngDark.Length > 200, "Dark PNG output should be non-empty");
                AssertEq((byte)137, png[0]);
                AssertEq((byte)80, png[1]);
                AssertEq((byte)78, png[2]);
                AssertEq((byte)71, png[3]);
            });

            Run("Updater parses platform assets for Windows, macOS, and Linux arm64/x64", () =>
            {
                string json = "{\"tag_name\":\"v0.4.0\",\"draft\":false,\"prerelease\":false,\"assets\":[" +
                    "{\"name\":\"AgyPet.exe\",\"browser_download_url\":\"https://github.com/yvs1n/agypet/releases/download/v0.4.0/AgyPet.exe\",\"digest\":\"sha256:win1\"}," +
                    "{\"name\":\"AgyPet-macOS.dmg\",\"browser_download_url\":\"https://github.com/yvs1n/agypet/releases/download/v0.4.0/AgyPet-macOS.dmg\",\"digest\":\"sha256:mac1\"}," +
                    "{\"name\":\"AgyPet-linux-x64\",\"browser_download_url\":\"https://github.com/yvs1n/agypet/releases/download/v0.4.0/AgyPet-linux-x64\",\"digest\":\"sha256:linx1\"}," +
                    "{\"name\":\"AgyPet-linux-arm64\",\"browser_download_url\":\"https://github.com/yvs1n/agypet/releases/download/v0.4.0/AgyPet-linux-arm64\",\"digest\":\"sha256:lina1\"}" +
                    "]}";

                AssertEq("mac1", Updater.ParseRelease(json, "AgyPet-macOS.dmg").Sha256);
                AssertEq("linx1", Updater.ParseRelease(json, "AgyPet-linux-x64").Sha256);
                AssertEq("lina1", Updater.ParseRelease(json, "AgyPet-linux-arm64").Sha256);
                AssertEq("win1", Updater.ParseRelease(json, "AgyPet.exe").Sha256);
                AssertTrue(Updater.IsNewer("v0.4.0", new Version(0, 3, 8, 0)), "0.4.0 > 0.3.8");
                AssertEq(TimeSpan.FromHours(1), Updater.CheckInterval);
                AssertTrue(Updater.ShouldAutoInstall(false, true, false), "Windows/Linux auto-install when AutoUpdate enabled");
                AssertTrue(!Updater.ShouldAutoInstall(false, true, true), "macOS stages DMG on background checks");
                AssertEq("https://github.com/yvs1n/agypet/releases/download/v1.0.5/AgyPet-linux-x64",
                    Updater.ParseReleaseFromRedirectUrl("/yvs1n/agypet/releases/tag/v1.0.5", "AgyPet-linux-x64").Url);
            });

            Run("PlatformWindowTracker parses Antigravity titles, process names, and terminal hosts", () =>
            {
                AssertTrue(PlatformWindowTracker.IsAntigravityName("Antigravity"), "Antigravity app");
                AssertTrue(PlatformWindowTracker.IsAntigravityName("Antigravity.app"), "macOS .app name");
                AssertTrue(PlatformWindowTracker.IsTerminalName("iTerm2"), "macOS iTerm2");
                AssertTrue(PlatformWindowTracker.IsTerminalName("gnome-terminal-server"), "Linux GNOME terminal");
                AssertTrue(PlatformWindowTracker.IsTerminalName("Ghostty"), "Ghostty terminal");

                var cands = PlatformWindowTracker.ParseWindowTitleCandidates("Implement Cross Platform - Antigravity");
                AssertEq(1, cands.Length);
                AssertEq("Implement Cross Platform", cands[0]);
            });

            Run("Cross placement honors taskbar buffer sizing & bottom/dock corners", () =>
            {
                var screen = new ScreenRectDip(0, 0, 1440, 900);
                var work = new ScreenRectDip(0, 25, 1440, 827); // 48 DIP dock at bottom
                AssertEq("medium", PetWindow.ResolveEffectiveSize("small", "taskbar-right", false, false, true, false, work, screen));
                AssertEq("small", PetWindow.ResolveEffectiveSize("small", "taskbar-right", false, false, false, false, work, screen));
                AssertEq(
                    PetWindow.ResolveEffectivePixelSize(6.3, "taskbar-right", false, false, true, false, work, screen),
                    PetWindow.ResolveEffectivePixelSize(6.3, "taskbar-right", false, false, true, true, work, screen));

                double lx, ty;
                PetWindow.PlaceInCorner("bottom-right", work, screen, 46.2, 37.8, 36, 24, out lx, out ty);
                AssertEq(work.Bottom - 37.8 - 24, ty);
            });

            Run("macOS menu bar template icon, CLI detection, right-click support, and default above-Dock placement", () =>
            {
                byte[] macIcon = PetTheme.RenderMacMenuBarPng(36);
                AssertTrue(macIcon != null && macIcon.Length > 200, "macOS menu bar PNG should be non-empty");
                AssertEq((byte)137, macIcon[0]);
                AssertEq((byte)80, macIcon[1]);
                AssertEq((byte)78, macIcon[2]);
                AssertEq((byte)71, macIcon[3]);

                AssertTrue(PlatformWindowTracker.IsCliProcessName("agy"), "agy CLI process");
                AssertTrue(PlatformWindowTracker.IsCliProcessName("agy-cli"), "agy-cli process");
                AssertTrue(PlatformWindowTracker.IsCliProcessName("antigravity-cli"), "antigravity-cli process");
                AssertTrue(!PlatformWindowTracker.IsCliProcessName("Antigravity"), "Antigravity GUI is not CLI process");

                AssertTrue(!PetWindow.ShouldAllowRightClickContextMenu(true), "macOS disables right-click context menu while keeping menu bar menu intact");
                AssertTrue(PetWindow.ShouldAllowRightClickContextMenu(false), "Non-macOS keeps right-click context menu");
                AssertEq("AgyPet", new CrossApp().Name);

                AssertEq("bottom-center", PetSettings.DefaultMinimizedCornerFor(true));
                AssertEq("top-right", PetSettings.DefaultMinimizedCornerFor(false));
                AssertEq("top-right", PetWindow.ResolveAwayCornerForPlatform(true, false, "top-right"));
                AssertEq("bottom-left", PetWindow.ResolveAwayCornerForPlatform(true, false, "bottom-left"));
                AssertEq("top-right", PetWindow.ResolveAwayCornerForPlatform(false, false, "top-right"));

                var screen = new ScreenRectDip(0, 0, 1440, 900);
                var work = new ScreenRectDip(0, 25, 1440, 827);
                double lx, ty;
                PetWindow.PlaceInCorner("bottom-center", work, screen, 46.2, 37.8, 36, 24, out lx, out ty);
                AssertEq(work.Left + (work.Width - (46.2 + 72)) * 0.5, lx);
                AssertEq(work.Bottom - 37.8 - 24, ty);
            });

            Run("Transcript parser extracts steps, focus, and moods in .NET 8 build cleanly", () =>
            {
                string[] lines =
                {
                    "{\"type\":\"PLANNER_RESPONSE\",\"tool_calls\":[{\"name\":\"update_focus\",\"args\":{\"focus\":\"Testing macOS & Linux\"}},{\"name\":\"update_steps\",\"args\":{\"steps\":\"[{\\\"title\\\":\\\"Build macOS\\\",\\\"status\\\":\\\"done\\\"},{\\\"title\\\":\\\"Test Linux\\\",\\\"status\\\":\\\"in_progress\\\"}]\"}},{\"name\":\"run_command\",\"args\":{\"CommandLine\":\"dotnet test\"}}]}"
                };
                var info = ActivityMonitor.ParseTranscriptLines(lines);
                AssertEq(MascotMood.Terminal, info.Mood);
                AssertEq(50, info.PercentDone);
                AssertEq(1, info.StepsInProgress);
                AssertEq("Testing macOS & Linux", info.FocusDetail);

                var s = new PetSettings();
                s.SetPixelSize(5.4);
                string raw = System.Text.Json.JsonSerializer.Serialize(s, PetSettingsJsonContext.Default.PetSettings);
                var back = System.Text.Json.JsonSerializer.Deserialize(raw, PetSettingsJsonContext.Default.PetSettings);
                back.Normalize();
                AssertEq(5.4, back.PixelSize);
                AssertEq("large", back.Size);

                // Submenu body factory creates distinct instances per hover so re-entering a submenu never crashes
                var firstSub = PetWindow.BuildFreshMenuBody(() => new Avalonia.Controls.Control[] { new Avalonia.Controls.TextBlock { Text = "A" } });
                var secondSub = PetWindow.BuildFreshMenuBody(() => new Avalonia.Controls.Control[] { new Avalonia.Controls.TextBlock { Text = "A" } });
                AssertTrue(!object.ReferenceEquals(firstSub, secondSub), "Each submenu open must produce a fresh detached body");
            });

            Run("Themed headphones & cross-platform audio detection work cleanly for Classic and Dark", () =>
            {
                AssertTrue(MascotCore.HeadphonesMask.Length == 10 && MascotCore.HeadphonesMask[0].Length == 22, "Headphones mask should stay 22x10 centered");
                AssertTrue(PlatformWindowTracker.IsAlsaStatusRunning("state: RUNNING\nowner_pid : 123"), "ALSA RUNNING state detected");
                AssertTrue(!PlatformWindowTracker.IsAlsaStatusRunning("closed"), "ALSA closed state ignored");
                AssertTrue(PlatformWindowTracker.IsPactlOutputPlaying("Sink Input #12\n\tCorked: no\n\tMute: no"), "Uncorked Pulse/PipeWire stream detected");
                AssertTrue(!PlatformWindowTracker.IsPactlOutputPlaying("Sink Input #12\n\tCorked: yes\n\tMute: no"), "Corked stream ignored");

                DateTime first = DateTime.MinValue, last = DateTime.MinValue;
                bool playing = false;
                var t0 = new DateTime(2026, 11, 27, 19, 0, 0, DateTimeKind.Utc);
                AssertTrue(MascotCore.UpdateMusicPlaybackState(1.0f, false, t0, ref first, ref last, ref playing), "Active playback immediately turns headphones on");
                AssertTrue(MascotCore.UpdateMusicPlaybackState(0.0008f, false, t0.AddMilliseconds(300), ref first, ref last, ref playing), "Quiet playback keeps headphones on");
                AssertTrue(MascotCore.UpdateMusicPlaybackState(0.0f, false, t0.AddSeconds(2.2), ref first, ref last, ref playing), "Brief silence gap holds headphones");
                AssertTrue(!MascotCore.UpdateMusicPlaybackState(0.0f, false, t0.AddSeconds(3.2), ref first, ref last, ref playing), "Sustained silence turns headphones off cleanly");

                foreach (string skin in new[] { MascotView.ClassicSkin, MascotView.DarkSkin, MascotView.LightSkin, MascotView.GeminiSkin })
                {
                    var mv = new MascotView(4.2, skin) { Mood = MascotMood.Idle, ShowHeadphones = true, IsPlayingMusic = false };
                    mv.Snap(1);
                    int baseGear = mv.GearLayer.Children.Count;
                    int baseAir = mv.AirLayer.Children.Count;

                    mv.IsPlayingMusic = true;
                    mv.Snap(2);
                    AssertTrue(mv.GearLayer.Children.Count > baseGear, skin + ": headphones should render on gear layer");
                    AssertTrue(mv.AirLayer.Children.Count > baseAir, skin + ": music notes should render on air layer");

                    mv.Mood = MascotMood.Working;
                    mv.Snap(3);
                    AssertTrue(mv.GearLayer.Children.Count > baseGear, skin + ": headphones stay on Working");
                    AssertTrue(!MascotCore.ShouldShowMusicNotes(MascotMood.Working, false), skin + ": notes hidden when Working");
                }

                var sleepNoMusic = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Sleeping, ShowHeadphones = true, IsPlayingMusic = false };
                sleepNoMusic.Snap(25);
                var sleepMusic = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Sleeping, ShowHeadphones = true, IsPlayingMusic = true };
                sleepMusic.Snap(25);
                AssertEq(sleepNoMusic.AirLayer.Children.Count + 5, sleepMusic.AirLayer.Children.Count);

                AssertEq("Chill Mix", PlatformWindowTracker.ExtractPactlMediaName("Sink Input #4\n\tCorked: no\n\tMute: no\n\tProperties:\n\t\tmedia.name = \"Chill Mix - YouTube\""));
                AssertEq("light", MascotCore.NormalizeSkin("white"));
                AssertTrue(PetTheme.ForSkin(MascotCore.LightSkin) != PetTheme.ForSkin(MascotCore.DarkSkin), "Distinct Light palette");
            });

            Run("Clicking/petting squishes MascotView around bottom-center feet without moving legs", () =>
            {
                var mv = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Idle };
                mv.Snap(1);
                AssertEq(11.0 * 4.2, mv.SpriteLayer.Width);
                AssertEq(9.0 * 4.2, mv.SpriteLayer.Height);
                AssertEq(Avalonia.RelativeUnit.Absolute, mv.SpriteLayer.RenderTransformOrigin.Unit);
                AssertEq(5.5 * 4.2, mv.SpriteLayer.RenderTransformOrigin.Point.X);
                AssertEq(9.0 * 4.2, mv.SpriteLayer.RenderTransformOrigin.Point.Y);

                mv.Press();
                AssertTrue(mv.IsPressed, "Press should activate press state");
                AssertTrue(mv.AirLayer.Children.Count > 0, "Pressing should render joyful petting sparkle & heart on air layer");
                AssertTrue(mv.RecoilTransform.ScaleY < 1.0 && mv.RecoilTransform.ScaleX > 1.0,
                    "Press should squish vertically and widen slightly horizontally");
                AssertTrue(Math.Abs(Avalonia.Controls.Canvas.GetTop(mv.SpriteLayer)) < 0.001,
                    "Idle Press must not shift sprite Canvas Top vertically");

                mv.Dance();
                AssertTrue(mv.IsDancing, "Dance should activate dancing state in Idle");
                AssertEq(6, mv.AirLayer.Children.Count);
            });

            Run("Cross-platform fullscreen classification distinguishes other fullscreen apps from Antigravity & shells", () =>
            {
                var defaults = new PetSettings();
                AssertTrue(defaults.HideInFullscreen, "HideInFullscreen should default to true");

                AssertTrue(PetWindow.ShouldHideMascot(false, false, true, false, false, false, false, false, false, true, true),
                    "HideInFullscreen hides mascot when another app is fullscreen");
                AssertTrue(!PetWindow.ShouldHideMascot(false, false, true, false, false, false, false, false, false, true, false),
                    "Stays visible when Antigravity itself is fullscreen");

                var screens = new[] { new ScreenRectDip(0, 0, 1440, 900) };
                bool targetFs, otherFs;
                ScreenRectDip fsBounds;

                PlatformWindowTracker.ClassifyFullscreen(false, screens[0], false, false, screens, out targetFs, out otherFs, out fsBounds);
                AssertTrue(otherFs && !targetFs, "Other app covering full screen sets IsOtherAppFullscreen");

                PlatformWindowTracker.ClassifyFullscreen(true, screens[0], true, false, screens, out targetFs, out otherFs, out fsBounds);
                AssertTrue(targetFs && !otherFs, "Antigravity/CLI fullscreen sets IsTargetFullscreen only");

                PlatformWindowTracker.ClassifyFullscreen(false, new ScreenRectDip(0, 25, 1440, 827), false, false, screens, out targetFs, out otherFs, out fsBounds);
                AssertTrue(!targetFs && !otherFs, "Normal window below menu bar and above dock is not fullscreen");

                AssertTrue(PlatformWindowTracker.IsMacShellWindow("Finder", ""), "macOS Finder desktop background ignored");
                AssertTrue(!PlatformWindowTracker.IsMacShellWindow("Finder", "Downloads"), "macOS Finder window allowed");
            });

            Run("Audio track stabilization and LowUsage / QuotaExhausted render cleanly across all skins", () =>
            {
                string cached = "";
                DateTime seen = DateTime.MinValue;
                DateTime t0 = DateTime.UtcNow;
                AssertEq("Track A", MascotCore.ResolveStableNowPlayingTrack(true, "Track A", t0, ref cached, ref seen));
                AssertEq("Track A", MascotCore.ResolveStableNowPlayingTrack(true, "", t0.AddMilliseconds(250), ref cached, ref seen));
                AssertEq("", MascotCore.ResolveStableNowPlayingTrack(false, "", t0.AddSeconds(3), ref cached, ref seen));

                bool ex, low;
                QuotaLimitScope sc;
                string reset;
                AssertTrue(MascotCore.ParseQuotaSignal("Weekly limit reached (code 429). Resets at 5:00 PM.", out ex, out low, out sc, out reset), "Cross quota parse");
                AssertTrue(ex && sc == QuotaLimitScope.Weekly && reset == "Resets at 5:00 PM", "Cross quota fields match");

                foreach (string skin in new[] { MascotView.ClassicSkin, MascotView.DarkSkin, MascotView.LightSkin, MascotView.GeminiSkin })
                {
                    var lv = new MascotView(4.2, skin) { Mood = MascotMood.LowUsage, LimitScope = QuotaLimitScope.FiveHour };
                    lv.Snap(2);
                    AssertTrue(lv.AirLayer.Children.Count > 10, skin + ": Cross LowUsage draws visuals");

                    var qv = new MascotView(4.2, skin) { Mood = MascotMood.QuotaExhausted, LimitScope = QuotaLimitScope.Both };
                    qv.Snap(2);
                    AssertTrue(qv.AirLayer.Children.Count > 10 && qv.RecoilTransform.ScaleY < 1.0, skin + ": Cross QuotaExhausted draws visuals & slump");
                    AssertTrue(PetTheme.DotBrushForMood(MascotMood.QuotaExhausted, skin) != null, skin + ": Cross DotBrushForMood supports QuotaExhausted");

                    var wLow = new MascotView(4.2, skin) { Mood = MascotMood.Working, IsLowUsage = true };
                    wLow.Snap(2);
                    var wNorm = new MascotView(4.2, skin) { Mood = MascotMood.Working, IsLowUsage = false };
                    wNorm.Snap(2);
                    AssertTrue(wLow.AirLayer.Children.Count == wNorm.AirLayer.Children.Count + 2, skin + ": Cross IsLowUsage adds temple sweat drop on Working");
                }
            });

            Run("Gemini Desktop App name matching, 1.55x masks, inverted light eyes, and reversible linear-size transitions work cross-platform", () =>
            {
                AssertTrue(PlatformWindowTracker.IsGeminiName("Gemini.app"), "Matches macOS Gemini.app");
                AssertTrue(PlatformWindowTracker.IsGeminiName("Google Gemini"), "Matches Google Gemini");
                AssertTrue(!PlatformWindowTracker.IsGeminiName("Google Chrome"), "Excludes Google Chrome");

                AssertEq(27, MascotCore.AgyArchMask.Length);
                AssertEq(30, MascotCore.AgyArchMask[0].Length);
                AssertEq(28, MascotCore.GeminiSparkleMask.Length);
                AssertEq(28, MascotCore.GeminiSparkleMask[0].Length);

                var hopSt = new MascotCore.TransitionState { BaseX = 0, BaseY = 0, ScaleX = 1, ScaleY = 1, DisplayPx = 6.0 };
                double hx = 0, hy = 0;
                for (int i = 0; i < 6; i++)
                    MascotCore.StepPlacementTransition(MascotCore.HopTransition, 400, 0, 3.6, 0.05, ref hopSt, out hx, out hy);
                AssertTrue(hx > 10 && hy < -15.0 && hopSt.DisplayPx < 6.0 && hopSt.DisplayPx > 3.6, "Cross hop scales size linearly during flight");
                double beforeRevX = hx;
                MascotCore.StepPlacementTransition(MascotCore.HopTransition, 0, 0, 6.0, 0.05, ref hopSt, out hx, out hy);
                AssertTrue(hopSt.HopDir == -1 && hx < beforeRevX && hy < -10.0, "Cross hop reverses along same arc on window switch back");

                double bx = 0, by = 0, vx = 0, vy = 0, hop = 0, dx, dy;
                AssertTrue(MascotCore.StepPlacementTransition(MascotCore.SpringTransition, 200, 100, 0.016, ref bx, ref by, ref vx, ref vy, ref hop, out dx, out dy), "Spring transition advances");
                AssertTrue(vx > 0 && dy > 0, "Spring builds positive velocity toward target");

                var multi = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Multitasking, ActiveSessionCount = 6 };
                multi.Snap(6);
                AssertTrue(multi.BehindLayer.Children.Count >= 1 && multi.AirLayer.Children.Count >= 1,
                    "Cross Multitasking sorts orbs across BehindLayer and AirLayer");

                var creative = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Idle };
                creative.Snap(100);
                AssertTrue(creative.GearLayer.Children.Count == 3 && creative.AirLayer.Children.Count >= 5,
                    "Cross creative Idle phase 1 renders playful wink and spinning star");

                foreach (string style in new[] { MascotCore.HopTransition, MascotCore.SwoopTransition, MascotCore.SkipTransition, MascotCore.DashTransition, MascotCore.WarpTransition })
                {
                    var cts = new MascotCore.TransitionState { BaseX = 50, BaseY = 50, ScaleX = 1.0, ScaleY = 1.0, DisplayPx = 4.2 };
                    double prevY = 1.0, maxStep = 0.0, cx = 50, cy = 50;
                    bool done = false;
                    for (int k = 0; k < 160; k++)
                    {
                        bool moving = MascotCore.StepPlacementTransition(style, 550, 380, 3.4, 0.016, ref cts, out cx, out cy);
                        maxStep = Math.Max(maxStep, Math.Abs(cts.ScaleY - prevY));
                        prevY = cts.ScaleY;
                        if (!moving) { done = true; break; }
                    }
                    AssertTrue(done && maxStep < 0.16 && Math.Abs(cx - 550) < 0.2 && Math.Abs(cts.DisplayPx - 3.4) < 0.02,
                        style + ": Cross smooth continuous landing");
                }

                var bookV = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Reading };
                bookV.Snap(4);
                AssertTrue(bookV.GearLayer.Children.Count >= 18, "Cross Reading renders open hardcover book with spine & bookmark");
                var errV = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Error };
                errV.Snap(0);
                AssertEq(2, errV.AirLayer.Children.Count);

                var doneLowV = new MascotView(4.2, MascotView.ClassicSkin) { Mood = MascotMood.Done, IsLowUsage = true };
                doneLowV.Snap(2);
                AssertEq(14, doneLowV.AirLayer.Children.Count);
            });

            Run("Cross New Year's cap and Idle snowfall work across all skins and animations", () =>
            {
                var def = new PetSettings();
                AssertTrue(!def.NewYearsCap && !def.IdleSnow, "Cross defaults keep NewYearsCap and IdleSnow off");

                foreach (string sk in new[] { MascotView.ClassicSkin, MascotView.DarkSkin, MascotView.LightSkin, MascotView.GeminiSkin })
                {
                    foreach (var md in new[] { MascotMood.Idle, MascotMood.Sleeping, MascotMood.Working, MascotMood.Done, MascotMood.Error, MascotMood.Alert })
                    {
                        var bare = new MascotView(4.2, sk) { Mood = md };
                        bare.Snap(6);
                        int bareGear = bare.GearLayer.Children.Count;

                        var capped = new MascotView(4.2, sk) { Mood = md, ShowNewYearsCap = true };
                        capped.Snap(6);
                        AssertTrue(capped.GearLayer.Children.Count > bareGear, sk + "/" + md + ": Cross NewYearsCap renders onto GearLayer");
                    }
                }

                var snowV = new MascotView(4.2, MascotView.GeminiSkin) { Mood = MascotMood.Idle, ShowIdleSnow = true };
                snowV.Snap(10);
                AssertTrue(snowV.BehindLayer.Children.Count >= 4 && snowV.AirLayer.Children.Count >= 4, "Cross Falling snow adds flakes to BehindLayer & AirLayer");

                snowV.Mood = MascotMood.Sleeping;
                snowV.Snap(10);
                AssertTrue(snowV.BehindLayer.Children.Count >= 4, "Cross Falling snow continues smoothly in Sleeping and other animations");

                snowV.ShowIdleSnow = false;
                snowV.Snap(10);
                AssertEq(0, snowV.BehindLayer.Children.Count);
            });

            Console.WriteLine("Cross tests complete: " + passed + " passed, " + failed + " failed.");
            return failed == 0 ? 0 : 1;
        }

        static void Run(string name, Action body)
        {
            try { body(); passed++; Console.WriteLine("  PASS  " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("  FAIL  " + name + " -> " + ex.Message); }
        }

        static void AssertTrue(bool cond, string msg) { if (!cond) throw new Exception(msg); }
        static void AssertEq<T>(T exp, T act)
        {
            if (!Equals(exp, act)) throw new Exception("Expected '" + exp + "' got '" + act + "'");
        }
    }
}
