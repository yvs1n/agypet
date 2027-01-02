using System;
using System.IO;
using System.Windows.Media;

namespace AgyPet.Tests
{
    static class AgyPetTests
    {
        static int passed, failed;

        [STAThread]
        static int Main()
        {
            Run("Skin normalization defaults to classic and accepts dark aliases", () =>
            {
                AssertEq(Mascot.ClassicSkin, Mascot.NormalizeSkin("classic"));
                AssertEq(Mascot.ClassicSkin, Mascot.NormalizeSkin(""));
                AssertEq(Mascot.ClassicSkin, Mascot.NormalizeSkin("unknown"));
                AssertEq(Mascot.DarkSkin, Mascot.NormalizeSkin("dark"));
                AssertEq(Mascot.DarkSkin, Mascot.NormalizeSkin("obsidian"));
                AssertEq(Mascot.DarkSkin, Mascot.NormalizeSkin("monochrome"));
            });

            Run("Official Antigravity palette stays vibrant blue in core and green/red at shoulders", () =>
            {
                Color core = Mascot.OfficialArchPixelColor(0.50, 0.72, false, false, false);
                AssertTrue(core.B > 210 && core.B > core.R + 120, "Core should be vivid Antigravity blue");

                Color leftShoulder = Mascot.OfficialArchPixelColor(0.22, 0.34, false, false, false);
                AssertTrue(leftShoulder.G > leftShoulder.R && leftShoulder.G > 140, "Left shoulder should be fresh green");

                Color rightCrest = Mascot.OfficialArchPixelColor(0.66, 0.18, false, false, false);
                AssertTrue(rightCrest.R > 190 && rightCrest.R > rightCrest.B + 80, "Right crest should be warm orange-red");
            });

            Run("Dark Remake palette stays monochrome with brighter top rim", () =>
            {
                Color top = Mascot.DarkArchPixelColor(0.50, 0.05, false, true, false, false);
                Color leg = Mascot.DarkArchPixelColor(0.15, 0.90, false, false, false, false);
                AssertTrue(Math.Abs(top.R - top.B) <= 16, "Dark remake top should be neutral monochrome");
                AssertTrue(top.R > leg.R + 30, "Top edge should be brighter than legs for crisp contrast");
            });

            Run("Transcript parser extracts update_steps progress, update_focus, and tool mood", () =>
            {
                string[] lines =
                {
                    "{\"type\":\"PLANNER_RESPONSE\",\"tool_calls\":[{\"name\":\"update_focus\",\"args\":{\"focus\":\"Building overlay window\"}},{\"name\":\"update_steps\",\"args\":{\"steps\":\"[{\\\"title\\\":\\\"Step 1\\\",\\\"status\\\":\\\"done\\\"},{\\\"title\\\":\\\"Step 2\\\",\\\"status\\\":\\\"done\\\"},{\\\"title\\\":\\\"Step 3\\\",\\\"status\\\":\\\"in_progress\\\"},{\\\"title\\\":\\\"Step 4\\\",\\\"status\\\":\\\"pending\\\"}]\"}},{\"name\":\"edit_file\",\"args\":{\"Path\":\"c:/proj/src/PetWindow.cs\"}}]}"
                };
                var info = ActivityMonitor.ParseTranscriptLines(lines);
                AssertEq(MascotMood.Working, info.Mood);
                AssertEq("Editing PetWindow.cs", info.ActionLabel);
                AssertEq("Building overlay window", info.FocusDetail);
                AssertTrue(info.HasProgress, "Expected progress to be parsed");
                AssertEq(2, info.StepsDone);
                AssertEq(4, info.StepsTotal);
                AssertEq(1, info.StepsInProgress);
                AssertEq(50, info.PercentDone);
                var info2 = ActivityMonitor.ParseTranscriptLines(new[]
                {
                    "{\"type\":\"PLANNER_RESPONSE\",\"tool_calls\":[{\"name\":\"edit_file\",\"args\":{\"Path\":\"src/Mascot.cs\"}}]}",
                    "{\"type\":\"GENERIC\",\"status\":\"DONE\",\"content\":\"Made 1 replacement in src/Mascot.cs\"}",
                    "{\"type\":\"SYSTEM_MESSAGE\",\"status\":\"DONE\",\"content\":\"Reminder\"}"
                });
                AssertEq(MascotMood.Working, info2.Mood);
                AssertEq("Editing Mascot.cs", info2.ActionLabel);

                var info3 = ActivityMonitor.ParseTranscriptLines(new[]
                {
                    "{\"type\":\"PLANNER_RESPONSE\",\"tool_calls\":[{\"name\":\"read_file\",\"args\":{\"Path\":\"src/PetWindow.cs\"}}]}",
                    "{\"type\":\"GENERIC\",\"status\":\"DONE\",\"content\":\"Showing lines 1-100\"}"
                });
                AssertEq(MascotMood.Reading, info3.Mood);
                AssertEq("Reading PetWindow.cs", info3.ActionLabel);
            });

            Run("Task.md fallback computes exact done and left percentages", () =>
            {
                string tmp = Path.GetTempFileName();
                try
                {
                    File.WriteAllText(tmp, "# Tasks\n- [x] One\n- [x] Two\n- [ ] Three\n- [ ] Four\n");
                    var info = new ActivityMonitor.TranscriptInfo();
                    ActivityMonitor.ParseTaskMarkdown(tmp, info);
                    AssertTrue(info.HasProgress, "Expected task.md progress");
                    AssertEq(50, info.PercentDone);
                    AssertEq(50, info.PercentLeft);
                    AssertEq(2, info.StepsDone);
                    AssertEq(4, info.StepsTotal);
                }
                finally { try { File.Delete(tmp); } catch { } }
            });

            Run("Tool-to-mood mapping covers terminal, browsing, reading, searching, asking, and working", () =>
            {
                AssertEq(MascotMood.Terminal, ActivityMonitor.MoodForTool("run_command"));
                AssertEq(MascotMood.Browsing, ActivityMonitor.MoodForTool("browser"));
                AssertEq(MascotMood.Reading, ActivityMonitor.MoodForTool("read_file"));
                AssertEq(MascotMood.Searching, ActivityMonitor.MoodForTool("search_web"));
                AssertEq(MascotMood.Question, ActivityMonitor.MoodForTool("ask_question"));
                AssertEq(MascotMood.Working, ActivityMonitor.MoodForTool("edit_file"));
                AssertEq(MascotMood.Delegating, ActivityMonitor.MoodForTool("invoke_subagent"));
                AssertEq(MascotMood.Delegating, ActivityMonitor.MoodForTool("run_workflow"));
            });

            Run("CLI terminal and placement detection identify terminals cleanly without false positives", () =>
            {
                AssertEq("bottom-right", PetSettings.NormalizeCliPlacement(null));
                AssertEq("bottom-center", PetSettings.NormalizeCliPlacement("bottom-center"));
                AssertEq("off", PetSettings.NormalizeCliPlacement("off"));

                AssertTrue(WindowTracker.IsCliProcessName("agy"), "agy.exe must match CLI process");
                AssertTrue(!WindowTracker.IsCliProcessName("chrome"), "chrome must not match CLI");
                AssertTrue(WindowTracker.IsTerminalProcessName("WindowsTerminal"), "WindowsTerminal must match terminal hosts");
                AssertTrue(WindowTracker.IsTerminalProcessName("pwsh.exe"), "pwsh.exe must match terminal hosts");
                AssertTrue(!WindowTracker.IsTerminalProcessName("Antigravity"), "Antigravity GUI must not match terminal filter");

                var win = new System.Windows.Rect(160, 120, 960, 620);
                var work = new System.Windows.Rect(0, 0, 1920, 1032);
                foreach (double px in new[] { 3.2, 4.2, 5.2 })
                {
                    double sw = 11.0 * px, sh = 9.0 * px;
                    var br = PetWindow.PlaceOnCliWindow("bottom-right", win, work, sw, sh, 32, 24);
                    var bc = PetWindow.PlaceOnCliWindow("bottom-center", win, work, sw, sh, 32, 24);
                    var bl = PetWindow.PlaceOnCliWindow("bottom-left", win, work, sw, sh, 32, 24);
                    var tr = PetWindow.PlaceOnCliWindow("top-right", win, work, sw, sh, 32, 24);
                    var tl = PetWindow.PlaceOnCliWindow("top-left", win, work, sw, sh, 32, 24);

                    AssertTrue(Math.Abs((br.X + 32 + sw) - (win.Right - 22.0)) < 0.01, "CLI bottom-right X aligns right inset");
                    AssertTrue(Math.Abs((br.Y + 24 + sh) - (win.Bottom - 20.0)) < 0.01, "CLI bottom-right rests above prompt");
                    AssertTrue(Math.Abs((bc.X + 32 + sw * 0.5) - (win.Left + win.Width * 0.5)) < 0.01, "CLI bottom-center centers horizontally");
                    AssertTrue(Math.Abs((bl.X + 32) - (win.Left + 22.0)) < 0.01, "CLI bottom-left aligns left inset");
                    AssertTrue(Math.Abs((tr.Y + 24 + sh) - (win.Top + 2.0)) < 0.01, "CLI top-right rests cleanly on window top edge");
                    AssertTrue(Math.Abs(tl.X - bl.X) < 0.01, "CLI top-left X aligns with bottom-left X");
                }
            });

            Run("Window title parser and Antigravity process filter reject browsers and unrelated apps", () =>
            {
                AssertEq("Build AgyPet", WindowTracker.ParseWindowTitle("Build AgyPet - AgyDock - Antigravity"));
                AssertEq("Quick Fix", WindowTracker.ParseWindowTitle("Quick Fix - Antigravity"));
                AssertEq((string)null, WindowTracker.ParseWindowTitle("Antigravity"));

                var cands = WindowTracker.ParseWindowTitleCandidates("PetWindow.cs - AgyDock - Antigravity");
                AssertEq(2, cands.Length);
                AssertEq("PetWindow.cs", cands[0]);
                AssertEq("AgyDock", cands[1]);

                AssertTrue(WindowTracker.IsAntigravityProcessName("Antigravity"), "Antigravity.exe must match");
                AssertTrue(WindowTracker.IsAntigravityProcessName("Antigravity IDE"), "Antigravity IDE must match");
                AssertTrue(!WindowTracker.IsAntigravityProcessName("chrome"), "Chrome must never match");
                AssertTrue(!WindowTracker.IsAntigravityProcessName("msedge"), "Edge must never match");
                AssertTrue(!WindowTracker.IsAntigravityProcessName("firefox"), "Firefox must never match");
                AssertTrue(!WindowTracker.IsAntigravityProcessName("AgyPet"), "Self must never match");
                AssertTrue(!WindowTracker.IsAntigravityProcessName("hp-one-agent-service"), "Unrelated agent service must never match");
            });

            Run("Per-chat matching tracks focused chat across truncated UIA headers, CLI isolation, and New Chat", () =>
            {
                string[] titles = { "Anti-Gravity Mascot Add-on Implementation", "Brag Video", "CLI Session" };
                string[] sources = { "Antigravity", "Antigravity", "Antigravity CLI" };

                AssertEq("s0", ActivityMonitor.MatchSessionIdForTest(titles, sources, new[] { "Anti-Gravity Mascot Add-on Imp…", "PetWindow.cs" }, "", true));
                AssertEq("s1", ActivityMonitor.MatchSessionIdForTest(titles, sources, new[] { "Brag Video" }, "", true));
                AssertEq("s2", ActivityMonitor.MatchSessionIdForTest(titles, sources, new[] { "Unknown Terminal" }, "Antigravity CLI", false));
                // Exact match on a later candidate must beat an earlier generic substring hit
                AssertEq("s1", ActivityMonitor.MatchSessionIdForTest(titles, sources, new[] { "Mascot", "Brag Video" }, "", true));
                AssertTrue(ActivityMonitor.IsExplicitNewChat(new[] { "New conversation" }), "Explicit New conversation header should stay Idle");
                AssertTrue(!ActivityMonitor.IsExplicitNewChat(new[] { "Brag Video" }), "Named chat should not match New Chat");

                var actives = new[]
                {
                    new ActivitySnapshot { SessionId = "s0", Mood = MascotMood.Thinking, IsBusy = true },
                    new ActivitySnapshot { SessionId = "s1", Mood = MascotMood.Terminal, IsBusy = true },
                };
                AssertEq(MascotMood.Idle, PetWindow.ResolveMood(false, MascotMood.Idle, true, false, true, false, false, false, false, new ActivitySnapshot { SessionId = "s2", Mood = MascotMood.Idle }, actives, actives[0]));
                AssertEq(MascotMood.Terminal, PetWindow.ResolveMood(false, MascotMood.Idle, true, false, true, false, false, false, false, actives[1], actives, actives[0]));
                AssertEq(MascotMood.Multitasking, PetWindow.ResolveMood(false, MascotMood.Idle, true, true, true, false, false, false, false, actives[1], actives, actives[0]));
                AssertEq(MascotMood.Multitasking, PetWindow.ResolveMood(false, MascotMood.Idle, true, false, false, false, false, false, false, actives[0], actives, actives[0]));
                AssertEq(MascotMood.Multitasking, PetWindow.ResolveMood(false, MascotMood.Idle, false, false, true, false, false, false, false, actives[0], actives, actives[0]));
            });

            Run("Chatbox placement adapts visual right & feet cleanly across Small, Medium, and Large", () =>
            {
                var box = new System.Windows.Rect(400, 700, 620, 140);
                foreach (double px in new[] { 3.2, 4.2, 5.2 })
                {
                    double sw = 11.0 * px, sh = 9.0 * px;
                    var pt = PetWindow.PlaceAboveChatBox(box, sw, sh, 32, 24);
                    double visualRight = pt.X + 32 + sw;
                    double visualBottom = pt.Y + 24 + sh;
                    AssertTrue(Math.Abs(visualRight - (box.Right - 28.0)) < 0.01, "Right foot should stay inset 28px clear of rounded top-right chatbox corner");
                    AssertTrue(Math.Abs(visualBottom - (box.Top + 1.0)) < 0.01, "Feet should rest cleanly on top border of chatbox");
                }
            });

            Run("Away placement supports top/bottom corners and left/middle/right taskbar locations across all sizes", () =>
            {
                AssertEq("top-right", PetSettings.NormalizeCorner(null));
                AssertEq("top-left", PetSettings.NormalizeCorner("top-left"));
                AssertEq("bottom-right", PetSettings.NormalizeCorner("bottom-right"));
                AssertEq("bottom-center", PetSettings.NormalizeCorner("bottom-center"));
                AssertEq("bottom-left", PetSettings.NormalizeCorner("bottom-left"));
                AssertEq("taskbar-left", PetSettings.NormalizeCorner("taskbar-left"));
                AssertEq("taskbar-center", PetSettings.NormalizeCorner("taskbar-center"));
                AssertEq("taskbar-right", PetSettings.NormalizeCorner("taskbar-right"));

                var work = new System.Windows.Rect(0, 0, 1920, 1032);
                var screen = new System.Windows.Rect(0, 0, 1920, 1080);
                foreach (double px in new[] { 3.2, 4.2, 5.2 })
                {
                    double sw = 11.0 * px, sh = 9.0 * px;
                    var br = PetWindow.PlaceInCorner("bottom-right", work, screen, sw, sh, 32, 24);
                    var bc = PetWindow.PlaceInCorner("bottom-center", work, screen, sw, sh, 32, 24);
                    var bl = PetWindow.PlaceInCorner("bottom-left", work, screen, sw, sh, 32, 24);
                    var tl = PetWindow.PlaceInCorner("top-left", work, screen, sw, sh, 32, 24);
                    var tr = PetWindow.PlaceInCorner("top-right", work, screen, sw, sh, 32, 24);

                    var tbl = PetWindow.PlaceInCorner("taskbar-left", work, screen, sw, sh, 32, 24);
                    var tbc = PetWindow.PlaceInCorner("taskbar-center", work, screen, sw, sh, 32, 24);
                    var tbr = PetWindow.PlaceInCorner("taskbar-right", work, screen, sw, sh, 32, 24);

                    AssertTrue(Math.Abs((br.Y + 24 + sh) - work.Bottom) < 0.01, "Bottom-right feet should rest directly above taskbar");
                    AssertTrue(Math.Abs((bc.Y + 24 + sh) - work.Bottom) < 0.01, "Bottom-middle feet should rest directly above taskbar");
                    AssertTrue(Math.Abs((bl.Y + 24 + sh) - work.Bottom) < 0.01, "Bottom-left feet should rest directly above taskbar");
                    AssertTrue(Math.Abs(br.X - tr.X) < 0.01, "Bottom-right X should align with Top-Right X");
                    AssertTrue(Math.Abs(bl.X - tl.X) < 0.01, "Bottom-left X should align with Top-Left X");
                    AssertTrue(Math.Abs((bc.X + 32 + sw * 0.5) - (work.Left + work.Width * 0.5)) < 0.01, "Bottom-middle should center horizontally");

                    // On-taskbar placements sit centered vertically inside [work.Bottom .. screen.Bottom]
                    double expectedCenterY = work.Bottom + (screen.Bottom - work.Bottom) * 0.5;
                    AssertTrue(Math.Abs((tbl.Y + 24 + sh * 0.5) - expectedCenterY) < 0.01, "Taskbar-left should center vertically on taskbar");
                    AssertTrue(Math.Abs((tbc.Y + 24 + sh * 0.5) - expectedCenterY) < 0.01, "Taskbar-center should center vertically on taskbar");
                    AssertTrue(Math.Abs((tbr.Y + 24 + sh * 0.5) - expectedCenterY) < 0.01, "Taskbar-right should center vertically on taskbar");
                    AssertTrue(Math.Abs(tbc.X - bc.X) < 0.01, "Taskbar-center X should match bottom-center X");
                }
            });

            Run("Single press squishes normally, 3+ rapid clicks dance in Idle or wince in Working, then reset cleanly", () =>
            {
                var m = new Mascot(4.0, Mascot.ClassicSkin) { Mood = MascotMood.Idle };
                m.Poke();
                AssertTrue(m.IsHurt, "Mascot should enter hurt state immediately when poked");
                AssertEq(MascotMood.Idle, m.Mood);
                m.CancelHurt();
                AssertTrue(!m.IsHurt, "CancelHurt should clear hurt state on drag");

                var t0 = new DateTime(2026, 11, 27, 1, 0, 0, DateTimeKind.Utc);
                m.RegisterClickAt(t0);
                AssertTrue(m.IsPressed && !m.IsDancing && !m.IsHurt, "1st click should play normal press squish");
                m.RegisterClickAt(t0.AddMilliseconds(250));
                AssertTrue(m.IsPressed && !m.IsDancing && !m.IsHurt, "2nd rapid click still plays normal press squish");
                m.RegisterClickAt(t0.AddMilliseconds(500));
                AssertTrue(m.IsDancing && !m.IsHurt && !m.IsPressed, "3rd continuous rapid click in Idle triggers leg-hop dance");
                // Very next single click immediately after multi-press must play normal Press, NOT re-trigger multi-press
                m.RegisterClickAt(t0.AddMilliseconds(800));
                AssertTrue(m.IsPressed && !m.IsHurt, "Single click right after multi-press resets to normal single-press squish");

                // While Working: 1-2 clicks play subtle press squish, 3+ rapid clicks trigger annoyed wince, then reset cleanly
                m.Mood = MascotMood.Working;
                m.Snap(1);
                AssertTrue(!m.IsDancing, "Transitioning to Working clears active leg-hop dance");
                m.RegisterClickAt(t0.AddSeconds(3));
                AssertTrue(m.IsPressed && !m.IsDancing && !m.IsHurt, "Single click while Working plays subtle press squish");
                m.RegisterClickAt(t0.AddSeconds(3.2));
                AssertTrue(m.IsPressed && !m.IsDancing && !m.IsHurt, "Second click while Working stays calm press squish");
                m.RegisterClickAt(t0.AddSeconds(3.4));
                AssertTrue(m.IsHurt && !m.IsDancing, "3rd rapid click while Working winces");
                m.RegisterClickAt(t0.AddSeconds(3.7));
                AssertTrue(m.IsPressed && !m.IsHurt, "Single click right after Working multi-press plays normal press, not stuck wince");
                m.CancelHurt();
                m.Dance();
                AssertTrue(!m.IsDancing, "Dance remains ignored outside Idle");

                var leftArmSample = m.BodyColorAt(1.5, 4.8);
                AssertEq(Mascot.OfficialArchPixelColor((1.5 - 0.5) / 9.5, 4.8 / 8.5, false, false, false), leftArmSample);

                double nx, ny;
                Mascot.NormalizeLookOffset(0, 0, out nx, out ny);
                AssertEq(0.0, nx);
                AssertEq(0.0, ny);
                Mascot.NormalizeLookOffset(5000, -5000, out nx, out ny);
                AssertTrue(nx > 0.95 && nx <= 1.0 && ny < -0.95 && ny >= -1.0, "Gaze should normalize cleanly within [-1, 1]");

                // Cursor gaze in Idle keeps outer eye sockets fixed while shifting pupils smoothly inside them
                m.Mood = MascotMood.Idle;
                m.SetLookOffset(-1.0, 0.0);
                for (int i = 0; i < 12; i++) m.Snap(1);
                double sockLeftL = System.Windows.Controls.Canvas.GetLeft(m.GearLayer.Children[0]);
                double pupilLeftL = System.Windows.Controls.Canvas.GetLeft(m.GearLayer.Children[2]);
                m.SetLookOffset(1.0, 0.0);
                for (int i = 0; i < 12; i++) m.Snap(1);
                double sockLeftR = System.Windows.Controls.Canvas.GetLeft(m.GearLayer.Children[0]);
                double pupilLeftR = System.Windows.Controls.Canvas.GetLeft(m.GearLayer.Children[2]);
                AssertTrue(Math.Abs(sockLeftL - sockLeftR) < 0.001, "Idle eye socket must stay anchored instead of sliding across face");
                AssertTrue(pupilLeftR > pupilLeftL + 0.5, "Idle pupil must shift right inside eye socket when cursor moves right");

                AssertEq(3, Mascot.ResolveOrbCount(0));
                AssertEq(2, Mascot.ResolveOrbCount(2));
                AssertEq(4, Mascot.ResolveOrbCount(4));
                AssertEq(8, Mascot.ResolveOrbCount(12));
            });

            Run("Dark skin shares identical multi-session, hover dot, normal-press, and multi-press logic with Classic", () =>
            {
                var baseTime = new DateTime(2026, 11, 27, 2, 0, 0, DateTimeKind.Utc);
                foreach (string skin in new[] { Mascot.ClassicSkin, Mascot.DarkSkin })
                {
                    var pet = new Mascot(4.2, skin)
                    {
                        Mood = MascotMood.Idle,
                        ActiveSessionCount = 5,
                    };
                    pet.Snap(1);

                    // Idle: 1-2 single presses -> normal press; 3 continuous rapid presses -> dance; next click -> normal press
                    pet.RegisterClickAt(baseTime);
                    AssertTrue(pet.IsPressed && !pet.IsDancing && !pet.IsHurt, skin + ": 1st click in Idle should press");
                    pet.RegisterClickAt(baseTime.AddMilliseconds(250));
                    AssertTrue(pet.IsPressed && !pet.IsDancing && !pet.IsHurt, skin + ": 2nd click in Idle should press");
                    pet.RegisterClickAt(baseTime.AddMilliseconds(500));
                    AssertTrue(pet.IsDancing && !pet.IsHurt, skin + ": 3rd rapid click in Idle should dance");
                    pet.RegisterClickAt(baseTime.AddMilliseconds(750));
                    AssertTrue(pet.IsPressed && !pet.IsHurt, skin + ": click after dance trigger resets cleanly to normal press");

                    // Multitasking: 1-2 clicks -> normal press; 3 continuous rapid clicks -> annoyed wince; next click -> normal press
                    pet.CancelHurt();
                    pet.Mood = MascotMood.Multitasking;
                    pet.Snap(2);
                    pet.RegisterClickAt(baseTime.AddSeconds(4));
                    AssertTrue(pet.IsPressed && !pet.IsDancing && !pet.IsHurt, skin + ": single click while Multitasking should normal-press");
                    pet.RegisterClickAt(baseTime.AddSeconds(4.2));
                    AssertTrue(pet.IsPressed && !pet.IsDancing && !pet.IsHurt, skin + ": two clicks while Multitasking should normal-press");
                    pet.RegisterClickAt(baseTime.AddSeconds(4.4));
                    AssertTrue(pet.IsHurt && !pet.IsDancing, skin + ": 3rd rapid click while Multitasking should wince");
                    pet.RegisterClickAt(baseTime.AddSeconds(4.6));
                    AssertTrue(pet.IsPressed && !pet.IsHurt, skin + ": single click after wince resets cleanly to normal press");

                    // Switching skin mid-session preserves mood and session orb count
                    string other = skin == Mascot.DarkSkin ? Mascot.ClassicSkin : Mascot.DarkSkin;
                    pet.SetSkin(other);
                    AssertEq(other, pet.SkinName);
                    AssertEq(MascotMood.Multitasking, pet.Mood);
                    AssertEq(5, pet.ActiveSessionCount);
                }

                var darkPet = new Mascot(4.2, Mascot.DarkSkin);
                var darkArm = darkPet.BodyColorAt(1.5, 4.8);
                AssertEq(Mascot.DarkArchPixelColor((1.5 - 0.5) / 9.5, 4.8 / 8.5, false, false, true, false), darkArm);

                var darkBusyDot = PetWindow.DotBrushForMood(MascotMood.Multitasking, true);
                var darkIdleDot = PetWindow.DotBrushForMood(MascotMood.Idle, true);
                AssertTrue(darkBusyDot != darkIdleDot, "Dark hover card must visually separate active sessions from idle");
            });

            Run("Nudge wakes a sleeping mascot and resets the idle sleep clock", () =>
            {
                var now = new DateTime(2026, 11, 26, 12, 0, 0);
                var oldActivity = now.AddMinutes(-10);
                AssertTrue(ActivityMonitor.ShouldSleep(oldActivity, DateTime.MinValue, now), "Should sleep after >6 minutes idle without nudge");
                AssertTrue(!ActivityMonitor.ShouldSleep(oldActivity, now.AddSeconds(-30), now), "Recent nudge should keep mascot awake");
                AssertTrue(ActivityMonitor.ShouldSleep(oldActivity, now.AddMinutes(-7), now), "Should return to sleep >6 minutes after last nudge");
                AssertTrue(!ActivityMonitor.ShouldSleep(DateTime.MinValue, DateTime.MinValue, now), "Undated activity should stay awake");

                var sleepingSnap = new ActivitySnapshot { Mood = MascotMood.Sleeping, ActionLabel = "Sleeping · Quiet" };
                var awakeSnap = ActivityMonitor.WakeSnapshot(sleepingSnap, now);
                AssertEq(MascotMood.Idle, awakeSnap.Mood);
                AssertEq("At rest · Ready", awakeSnap.ActionLabel);

                var m = new Mascot(4.0, Mascot.ClassicSkin) { Mood = MascotMood.Sleeping };
                var mon = new ActivityMonitor();
                mon.WakeUpAt(now);
                m.Mood = awakeSnap.Mood;
                m.Poke();
                AssertEq(MascotMood.Idle, m.Mood);
                AssertTrue(m.IsHurt, "Waking nudge should give brief tactile feedback while staying awake");
            });

            Run("Updater parses GitHub latest release, redirect fallback, hourly schedule, and auto-install rules", () =>
            {
                string json = "{\"tag_name\":\"v0.2.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"AgyPet.exe\",\"browser_download_url\":\"https://github.com/yvs1n/agypet/releases/download/v0.2.0/AgyPet.exe\",\"digest\":\"sha256:abc123\"}]}";
                var rel = Updater.ParseRelease(json);
                AssertTrue(rel != null, "Expected valid release");
                AssertEq("v0.2.0", rel.Tag);
                AssertEq("abc123", rel.Sha256);
                AssertTrue(Updater.IsNewer("v0.2.0", new Version(0, 1, 0, 0)), "0.2.0 should be newer than 0.1.0");
                AssertTrue(!Updater.IsNewer("v0.1.0", new Version(0, 1, 0, 0)), "0.1.0 should not be newer than 0.1.0");

                AssertEq(TimeSpan.FromHours(1), Updater.CheckInterval);
                AssertTrue(Updater.ShouldAutoInstall(false, true, false), "Windows/Linux background checks auto-install when AutoUpdate is on");
                AssertTrue(!Updater.ShouldAutoInstall(false, false, false), "Background checks do not auto-install when AutoUpdate is off");
                AssertTrue(!Updater.ShouldAutoInstall(false, true, true), "macOS background checks stage DMG without popping Finder");
                AssertTrue(Updater.ShouldAutoInstall(true, false, true), "Manual checks always apply update");

                var fallback = Updater.ParseReleaseFromRedirectUrl("https://github.com/yvs1n/agypet/releases/tag/v1.0.5");
                AssertTrue(fallback != null, "Redirect URL should resolve release");
                AssertEq("v1.0.5", fallback.Tag);
                AssertEq("https://github.com/yvs1n/agypet/releases/download/v1.0.5/AgyPet.exe", fallback.Url);
                AssertTrue(Updater.ParseReleaseFromRedirectUrl("https://evil.example.com/yvs1n/agypet/releases/tag/v1.0.5") == null, "Reject non-GitHub redirect URLs");
            });

            Run("Auto-hide visibility handles inactive, minimized, CLI fallback, preview, and active menus", () =>
            {
                var defaults = new PetSettings();
                AssertTrue(!defaults.HideWhenInactive, "HideWhenInactive should default to false");
                AssertTrue(!defaults.HideWhenMinimized, "HideWhenMinimized should default to false");

                AssertTrue(!PetWindow.ShouldHideMascot(false, false, false, false, false, false, false, false, false), "Stay visible when both options are off");
                AssertTrue(PetWindow.ShouldHideMascot(true, false, false, false, false, false, false, false, false), "Hide when inactive and neither app nor CLI is running");
                AssertTrue(!PetWindow.ShouldHideMascot(true, false, true, false, false, false, false, false, false), "Stay visible when Antigravity app is open");
                AssertTrue(!PetWindow.ShouldHideMascot(true, false, false, false, true, false, false, false, false), "Stay visible when agy CLI is running");

                AssertTrue(PetWindow.ShouldHideMascot(false, true, true, true, false, false, false, false, false), "Hide when app is minimized and no CLI terminal is visible");
                AssertTrue(!PetWindow.ShouldHideMascot(false, true, true, true, true, true, false, false, false), "Stay visible when app is minimized but CLI terminal is visible");
                AssertTrue(!PetWindow.ShouldHideMascot(false, true, true, false, false, false, false, false, false), "Stay visible when app is open and unminimized");
                AssertTrue(PetWindow.ShouldHideMascot(false, true, false, false, true, false, true, false, false), "Hide when only CLI terminal exists and it is minimized");

                AssertTrue(!PetWindow.ShouldHideMascot(true, true, false, true, false, false, false, true, false), "Preview mode must keep mascot visible");
                AssertTrue(!PetWindow.ShouldHideMascot(true, true, false, true, false, false, false, false, true), "Open menu must keep mascot visible");
            });

            Run("Pin above taskbar and lock position settings resolve corners and custom coords cleanly", () =>
            {
                var defaults = new PetSettings();
                AssertTrue(!defaults.PinAboveTaskbar, "PinAboveTaskbar should default to false");
                AssertTrue(!defaults.LockPosition, "LockPosition should default to false");

                AssertTrue(!PetSettings.IsBottomOrTaskbarCorner("top-right"), "top-right is not above taskbar");
                AssertTrue(PetSettings.IsBottomOrTaskbarCorner("bottom-right"), "bottom-right is above taskbar");
                AssertTrue(PetSettings.IsBottomOrTaskbarCorner("bottom-center"), "bottom-center is above taskbar");
                AssertTrue(PetSettings.IsBottomOrTaskbarCorner("taskbar-right"), "taskbar-right is a taskbar placement");

                AssertEq("bottom-right", PetSettings.ResolvePinnedCorner("top-right", true));
                AssertEq("bottom-left", PetSettings.ResolvePinnedCorner("bottom-left", true));
                AssertEq("taskbar-center", PetSettings.ResolvePinnedCorner("taskbar-center", true));
                AssertEq("top-right", PetSettings.ResolvePinnedCorner("top-right", false));

                var work = new System.Windows.Rect(0, 0, 1920, 1032);
                var screen = new System.Windows.Rect(0, 0, 1920, 1080);
                double sw = 11.0 * 4.2, sh = 9.0 * 4.2;

                var pinnedDefault = PetWindow.ComputePinnedAwayPosition("top-right", true, false, 0, 0, work, screen, sw, sh, 32, 24);
                var expectedBottomRight = PetWindow.PlaceInCorner("bottom-right", work, screen, sw, sh, 32, 24);
                AssertEq(expectedBottomRight.X, pinnedDefault.X);
                AssertEq(expectedBottomRight.Y, pinnedDefault.Y);

                var pinnedCustom = PetWindow.ComputePinnedAwayPosition("bottom-right", true, true, 1234.5, 950.0, work, screen, sw, sh, 32, 24);
                AssertEq(1234.5, pinnedCustom.X);
                AssertEq(950.0, pinnedCustom.Y);
            });

            Run("Composer header detection excludes project tab while keeping attachments inside box", () =>
            {
                AssertTrue(WindowTracker.IsExplicitProjectLabel("No Project"), "No Project label must be recognized");
                AssertTrue(WindowTracker.IsExplicitProjectLabel("No Project v"), "No Project dropdown text must be recognized");
                AssertTrue(!WindowTracker.IsExplicitProjectLabel("PetWindow.cs"), "File name must not be treated as project tab");

                AssertTrue(WindowTracker.IsAttachmentLabel("Remove screenshot.png"), "Remove button must be treated as attachment");
                AssertTrue(WindowTracker.IsAttachmentLabel("image.png"), "Image file must be treated as attachment");
                AssertTrue(!WindowTracker.IsAttachmentLabel("No Project"), "No Project must not be treated as attachment");

                var input = new System.Windows.Rect(420, 760, 560, 42);
                var inner = new System.Windows.Rect(404, 738, 592, 114); // wraps input + bottom toolbar (bottom=852 >= 760+16)
                var outer = new System.Windows.Rect(400, 696, 600, 160); // adds 42px project bar on top
                var band = new System.Windows.Rect(404, 698, 592, 38);

                AssertTrue(WindowTracker.IsProjectHeaderBand(band, inner, outer, input, false, true, true),
                    "Should exclude explicit No Project header bar above inner composer");
                AssertTrue(WindowTracker.IsProjectHeaderBand(band, inner, outer, input, false, false, true),
                    "Should exclude compact interactive project bar above inner composer with bottom toolbar");
                AssertTrue(!WindowTracker.IsProjectHeaderBand(band, inner, outer, input, true, false, true),
                    "Must keep band when attachment signal (thumbnail/remove/file) is present");
            });

            Run("Taskbar placement auto-sizes mascot with buffer space, picks empty gaps, and keeps hover box in taskbar", () =>
            {
                var screen = new System.Windows.Rect(0, 0, 1920, 1080);
                var tallBarWork = new System.Windows.Rect(0, 0, 1920, 1024); // 56 DIP tall taskbar (large + buffer)
                var win11Work = new System.Windows.Rect(0, 0, 1920, 1032);   // 48 DIP taskbar (medium + buffer)
                var win10Work = new System.Windows.Rect(0, 0, 1920, 1040);   // 40 DIP taskbar (small + buffer)

                // Tall taskbar (56 DIP): big enough for large with >= 6 DIP buffer, only outside app
                AssertEq("large", PetWindow.ResolveEffectiveSize("small", "taskbar-right", false, false, true, false, tallBarWork, screen));
                AssertEq("small", PetWindow.ResolveEffectiveSize("small", "taskbar-right", false, false, false, false, tallBarWork, screen));

                // Continuous slider sizing clamps [2.4..7.2], formats cleanly, and respects taskbar buffer
                AssertEq(2.4, PetSettings.ClampPixelSize(1.0));
                AssertEq(7.2, PetSettings.ClampPixelSize(12.0));
                AssertEq(4.7, PetSettings.ClampPixelSize(4.74));
                var customSettings = new PetSettings();
                customSettings.SetPixelSize(6.3);
                AssertEq(6.3, customSettings.PixelSize);
                AssertEq("large", customSettings.Size);
                AssertEq("150% (6.3 px)", PetSettings.FormatSizeLabel(6.3));
                AssertEq(6.3, PetWindow.ResolveEffectivePixelSize(6.3, "taskbar-right", false, false, false, false, win11Work, screen));
                AssertTrue(PetWindow.ResolveEffectivePixelSize(6.3, "taskbar-right", false, false, true, false, win11Work, screen) <= 4.61,
                    "Oversized slider value should smoothly scale to keep 6 DIP buffer inside 48 DIP taskbar");
                AssertEq(
                    PetWindow.ResolveEffectivePixelSize(6.3, "taskbar-right", false, false, true, false, win11Work, screen),
                    PetWindow.ResolveEffectivePixelSize(6.3, "taskbar-right", false, false, true, true, win11Work, screen));
                AssertEq("medium", PetWindow.ResolveEffectiveSize("large", "taskbar-right", false, false, true, true, win11Work, screen));

                // Standard 48 DIP Win11 taskbar: avoids edge-to-edge large, uses medium with comfortable buffer outside app
                AssertEq("medium", PetWindow.ResolveEffectiveSize("small", "taskbar-right", false, false, true, false, win11Work, screen));
                AssertEq("medium", PetWindow.ResolveEffectiveSize("large", "taskbar-center", false, false, true, false, win11Work, screen));
                AssertEq("large", PetWindow.ResolveEffectiveSize("large", "taskbar-center", false, false, false, false, win11Work, screen));
                AssertEq("small", PetWindow.ResolveEffectiveSize("small", "taskbar-right", true, false, false, false, win11Work, screen));

                // 40 DIP Win10 taskbar: uses small so vertical buffer isn't edge-to-edge, restores user size inside app
                AssertEq("small", PetWindow.ResolveEffectiveSize("large", "taskbar-left", false, false, true, false, win10Work, screen));
                AssertEq("large", PetWindow.ResolveEffectiveSize("large", "taskbar-left", false, false, false, false, win10Work, screen));

                // Non-taskbar placements and custom dragged positions keep user selection
                AssertEq("small", PetWindow.ResolveEffectiveSize("small", "bottom-right", false, false, true, false, tallBarWork, screen));
                AssertEq("small", PetWindow.ResolveEffectiveSize("small", "taskbar-right", false, true, true, false, tallBarWork, screen));

                double spriteW = 11.0 * 4.2;
                double spriteH = 9.0 * 4.2;

                // Centered Win11 taskbar: Widgets [0..140], Centered Apps [700..1220], Clock/Tray [1660..1920]
                var centeredItems = new[]
                {
                    new TaskbarSpan(0, 140),
                    new TaskbarSpan(700, 1220),
                    new TaskbarSpan(1660, 1920),
                };
                TaskbarSpan gapL, gapR, gapC;
                double xL = PetWindow.ResolveTaskbarVisualLeft("taskbar-left", win11Work, centeredItems, spriteW, out gapL);
                double xR = PetWindow.ResolveTaskbarVisualLeft("taskbar-right", win11Work, centeredItems, spriteW, out gapR);
                double xC = PetWindow.ResolveTaskbarVisualLeft("taskbar-center", win11Work, centeredItems, spriteW, out gapC);

                AssertTrue(xL >= 148.0 && xL + spriteW <= 692.0, "taskbar-left must sit in empty gap after Widgets and clear of centered apps");
                AssertTrue(xR >= 1228.0 && xR + spriteW <= 1652.0, "taskbar-right must sit in empty gap clear of centered apps and clock/tray");
                AssertTrue(xC + spriteW <= 692.0 || xC >= 1228.0, "taskbar-center must dodge centered app cluster instead of overlapping icons");

                // Left-aligned taskbar: Start + App Icons [0..480], Clock/Tray [1660..1920]
                var leftItems = new[]
                {
                    new TaskbarSpan(0, 480),
                    new TaskbarSpan(1660, 1920),
                };
                TaskbarSpan gapLeftAlignedL, gapLeftAlignedR;
                double lxL = PetWindow.ResolveTaskbarVisualLeft("taskbar-left", win11Work, leftItems, spriteW, out gapLeftAlignedL);
                double lxR = PetWindow.ResolveTaskbarVisualLeft("taskbar-right", win11Work, leftItems, spriteW, out gapLeftAlignedR);
                AssertTrue(lxL >= 488.0 && lxL < 540.0, "Left-aligned taskbar-left should sit immediately after app icons");
                AssertTrue(lxR + spriteW <= 1652.0 && lxR + spriteW > 1600.0, "Left-aligned taskbar-right should sit just clear of clock/tray");

                // Hover popup centers horizontally over mascot's visual midpoint in taskbar & bottom corners
                var tbRightPt = PetWindow.PlaceInTaskbar("taskbar-right", win11Work, screen, centeredItems, spriteW, spriteH, 32, 24, out gapR);
                var cardPos = PetWindow.ComputePopupScreenPos(tbRightPt.X, tbRightPt.Y, 32, 24, spriteW, spriteH, 280.0, 108.0, win11Work, true, false);
                double popupCenterX = cardPos.X + 140.0;
                double mascotCenterX = (tbRightPt.X + 32.0) + spriteW * 0.5;
                AssertTrue(Math.Abs(popupCenterX - mascotCenterX) < 0.01, "Hover card should sit dead center over taskbar mascot");
                AssertTrue(Math.Abs((cardPos.Y + 108.0) - (tbRightPt.Y + 24.0)) < 0.01, "Hover card bottom should sit right above mascot head");

                // Near screen edges clamps cleanly inside workArea without overflowing
                var cardEdge = PetWindow.ComputePopupScreenPos(-24.0, tbRightPt.Y, 32, 24, spriteW, spriteH, 280.0, 108.0, win11Work, true, false);
                AssertTrue(cardEdge.X >= win11Work.Left + 4.0 - 0.01, "Centered hover card should clamp cleanly inside left work area");

                // WPF size slider ControlTemplate must seal and apply cleanly without FrameworkElementFactory Track errors
                Exception staErr = null;
                var t = new System.Threading.Thread(() =>
                {
                    try
                    {
                        var slider = new System.Windows.Controls.Slider
                        {
                            Minimum = PetSettings.MinPixelSize,
                            Maximum = PetSettings.MaxPixelSize,
                            Value = PetSettings.DefaultPixelSize,
                            Template = PetWindow.CreateWebsiteSliderTemplate(),
                        };
                        if (!slider.ApplyTemplate())
                            throw new Exception("Slider.ApplyTemplate returned false");
                    }
                    catch (Exception ex) { staErr = ex; }
                });
                t.SetApartmentState(System.Threading.ApartmentState.STA);
                t.Start();
                t.Join();
                if (staErr != null) throw staErr;
            });

            Run("Startup registry helper detects path changes and formats quoted command", () =>
            {
                string exeA = @"C:\Users\User\Downloads\AgyPet.exe";
                string exeB = @"C:\Apps\AgyPet\AgyPet.exe";
                AssertEq("\"" + exeA + "\"", PetSettings.FormatStartupCommand(exeA));
                AssertTrue(!PetSettings.ShouldUpdateStartupValue("\"" + exeA + "\"", exeA), "Identical path should not require registry update");
                AssertTrue(!PetSettings.ShouldUpdateStartupValue("\"" + exeA.ToLowerInvariant() + "\"", exeA), "Case-only difference on Windows should match");
                AssertTrue(PetSettings.ShouldUpdateStartupValue("\"" + exeA + "\"", exeB), "Launching from a new exe path should trigger startup update");
                AssertTrue(PetSettings.ShouldUpdateStartupValue(null, exeB), "Missing startup value should trigger update");
                AssertTrue(!PetSettings.ShouldUpdateStartupValue(null, ""), "Empty exe path must not update startup");
            });

            Run("Headphones option draws headgear and music detector smooths playback with floating notes", () =>
            {
                var defaults = new PetSettings();
                AssertTrue(!defaults.Headphones, "Headphones should default to false");

                DateTime first = DateTime.MinValue, last = DateTime.MinValue;
                bool playing = false;
                var t0 = new DateTime(2026, 11, 27, 17, 0, 0, DateTimeKind.Utc);

                // Active output audio (> 0.0004) and quiet playback stay active immediately
                AssertTrue(WindowTracker.UpdateMusicPlaybackState(0.25f, false, t0, ref first, ref last, ref playing),
                    "Active audio output should immediately enable headphones and music notes");
                AssertTrue(WindowTracker.UpdateMusicPlaybackState(0.0008f, false, t0.AddMilliseconds(500), ref first, ref last, ref playing),
                    "Quiet audio playback should remain active without dropping headphones");
                // Holds smoothly across quiet gaps & track transitions (<= 2.8s)
                AssertTrue(WindowTracker.UpdateMusicPlaybackState(0.0001f, false, t0.AddSeconds(2.2), ref first, ref last, ref playing),
                    "Should hold music state through brief quiet passages and track transitions");
                // Turns off cleanly after sustained silence (> 2.8s)
                AssertTrue(!WindowTracker.UpdateMusicPlaybackState(0.0f, false, t0.AddSeconds(3.6), ref first, ref last, ref playing),
                    "Should turn off music notes after sustained silence");
                // Suppressed while Voice Mode is active
                WindowTracker.UpdateMusicPlaybackState(0.3f, false, t0.AddSeconds(4.0), ref first, ref last, ref playing);
                AssertTrue(!WindowTracker.UpdateMusicPlaybackState(0.3f, true, t0.AddSeconds(4.3), ref first, ref last, ref playing),
                    "Voice Mode must suppress music notes");

                foreach (string skin in new[] { Mascot.ClassicSkin, Mascot.DarkSkin, Mascot.LightSkin })
                {
                    var m = new Mascot(4.2, skin) { Mood = MascotMood.Idle, ShowHeadphones = true, IsPlayingMusic = false };
                    m.Snap(1);
                    int baseGear = m.GearLayer.Children.Count;
                    int baseAir = m.AirLayer.Children.Count;

                    m.ShowHeadphones = true;
                    m.Snap(2);
                    AssertEq(baseGear, m.GearLayer.Children.Count);
                    AssertEq(baseAir, m.AirLayer.Children.Count);

                    m.IsPlayingMusic = true;
                    m.Snap(3);
                    AssertTrue(m.GearLayer.Children.Count > baseGear, skin + ": headphones should render on gear layer when music plays");
                    AssertTrue(m.AirLayer.Children.Count > baseAir, skin + ": Idle music playback should draw floating notes in air layer");

                    // Busy working posture keeps headphones cleanly, WITHOUT floating notes
                    m.Mood = MascotMood.Working;
                    m.Snap(4);
                    AssertTrue(m.GearLayer.Children.Count > baseGear, skin + ": Working mood keeps headphones when music plays");
                    AssertTrue(m.AirLayer.Children.Count > 0 && !MascotCore.ShouldShowMusicNotes(MascotMood.Working, false),
                        skin + ": Working mood suppresses floating music notes while keeping headphones");

                    // Sleeping compact posture also keeps headphones + compact music notes
                    m.Mood = MascotMood.Sleeping;
                    m.Snap(5);
                    AssertTrue(m.GearLayer.Children.Count > 4, skin + ": sleeping compact posture should still draw headphones");
                    AssertTrue(MascotCore.ShouldShowMusicNotes(MascotMood.Sleeping, false),
                        skin + ": Sleeping mood allows floating music notes");
                }

                // Transcript progress estimation without checklist + NowPlaying cleaner + Light skin check
                var estInfo = ActivityMonitor.ParseTranscriptLines(new[]
                {
                    "{\"type\":\"USER_INPUT\",\"content\":\"Implement fix\"}",
                    "{\"type\":\"PLANNER_RESPONSE\",\"tool_calls\":[{\"name\":\"read_file\",\"args\":{\"Path\":\"a.cs\"}},{\"name\":\"edit_file\",\"args\":{\"Path\":\"a.cs\"}}]}"
                });
                AssertTrue(estInfo.HasProgress, "Turn without checklist should still estimate progress percentage");
                AssertTrue(estInfo.PercentDone > 20 && estInfo.PercentDone < 100, "Estimated progress should be mid-turn %");
                AssertEq(100 - estInfo.PercentDone, estInfo.PercentLeft);
                AssertEq(0, estInfo.StepsTotal);

                AssertEq("Midnight Lo-Fi", MascotCore.CleanNowPlayingTitle("Midnight Lo-Fi - YouTube - Google Chrome"));
                AssertEq("", MascotCore.CleanNowPlayingTitle("New Tab - Google Chrome"));
                AssertEq("light", Mascot.NormalizeSkin("light"));
                var lightBody = MascotCore.LightArchPixel(0.5, 0.2, false, false, false, false);
                AssertTrue(lightBody.R > 160 && lightBody.G > 160 && lightBody.B > 160, "Inverted Light skin body should stay bright silver/white");
            });

            Run("Z-order spot visibility keeps Agy perched when tray or non-overlapping windows are open", () =>
            {
                var chatBox = new System.Windows.Rect(1000, 740, 820, 140);
                var appSpot = WindowTracker.ComputeAppSpotPx(chatBox);

                // Taskbar at bottom and a browser on the left do NOT cover the chatbox perch spot
                var nonCovering = new[]
                {
                    new System.Windows.Rect(0, 1032, 1920, 48),   // Windows taskbar
                    new System.Windows.Rect(1620, 860, 280, 168), // System tray popup in bottom-right corner below chatbox
                    new System.Windows.Rect(0, 0, 960, 1032),     // Side-by-side window on left half
                };
                AssertTrue(!WindowTracker.IsSpotOccludedByWindows(appSpot, nonCovering),
                    "Taskbar, non-covering tray popup, and left-half window must not occlude right-side chatbox spot");

                // A window covering the chatbox spot DOES occlude it
                var covering = new[]
                {
                    new System.Windows.Rect(900, 620, 950, 300),
                };
                AssertTrue(WindowTracker.IsSpotOccludedByWindows(appSpot, covering),
                    "Window covering the chatbox perch spot must occlude it");
            });

            Run("Clicking/petting squishes mascot from bottom-center feet anchor without moving legs", () =>
            {
                var m = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Idle };
                m.Snap(1);
                AssertEq(11.0 * 4.2, m.SpriteLayer.Width);
                AssertEq(9.0 * 4.2, m.SpriteLayer.Height);
                AssertEq(5.5 * 4.2, m.RecoilTransform.CenterX);
                AssertEq(9.0 * 4.2, m.RecoilTransform.CenterY);

                m.Press();
                AssertTrue(m.IsPressed, "Press should activate press state");
                AssertTrue(m.AirLayer.Children.Count > 0, "Pressing should render joyful petting sparkle & heart on air layer");
                AssertTrue(m.RecoilTransform.ScaleY < 1.0 && m.RecoilTransform.ScaleX > 1.0,
                    "Press should squish vertically and widen slightly horizontally");
                AssertTrue(Math.Abs(System.Windows.Controls.Canvas.GetTop(m.SpriteLayer)) < 0.001,
                    "Idle Press must not shift sprite Canvas Top vertically");

                var feetBefore = new System.Windows.Point(5.5 * 4.2, 9.0 * 4.2);
                var feetAfter = m.RecoilTransform.Transform(feetBefore);
                var headAfter = m.RecoilTransform.Transform(new System.Windows.Point(5.5 * 4.2, 0.0));
                AssertTrue(Math.Abs(feetAfter.Y - feetBefore.Y) < 0.001,
                    "Feet bottom pivot must stay fixed at 0 vertical shift during squish");
                AssertTrue(headAfter.Y > 0.3 * 4.2,
                    "Head top must dip downward when petting squish is active");

                // Dance uses the two 3-rect eighth-notes (6 air children total) just like speaker active notes
                m.Dance();
                AssertTrue(m.IsDancing, "Dance should activate dancing state in Idle");
                AssertEq(6, m.AirLayer.Children.Count);
            });

            Run("Fullscreen logic hides during other fullscreen apps, spares Antigravity fullscreen, and skips shells", () =>
            {
                var defaults = new PetSettings();
                AssertTrue(defaults.HideInFullscreen, "HideInFullscreen should default to true");

                AssertTrue(PetWindow.ShouldHideMascot(false, false, true, false, false, false, false, false, false, true, true),
                    "Should hide when another app is fullscreen and HideInFullscreen is enabled");
                AssertTrue(!PetWindow.ShouldHideMascot(false, false, true, false, false, false, false, false, false, false, true),
                    "Should stay visible when HideInFullscreen is disabled");
                AssertTrue(!PetWindow.ShouldHideMascot(false, false, true, false, false, false, false, false, false, true, false),
                    "Should stay visible when Antigravity itself is fullscreen (otherAppFullscreen=false)");
                AssertTrue(!PetWindow.ShouldHideMascot(false, false, false, false, false, false, false, true, false, true, true),
                    "Preview mode must keep mascot visible during fullscreen");
                AssertTrue(!PetWindow.ShouldHideMascot(false, false, false, false, false, false, false, false, true, true, true),
                    "Open menu must keep mascot visible during fullscreen");

                var mon = new System.Windows.Rect(0, 0, 1920, 1080);
                var work = new System.Windows.Rect(0, 0, 1920, 1032);
                AssertTrue(WindowTracker.IsWindowFullscreenOnMonitor(mon, mon, work, false, false),
                    "Borderless fullscreen window covering monitor must trigger fullscreen");
                AssertTrue(!WindowTracker.IsWindowFullscreenOnMonitor(work, mon, work, true, false),
                    "Normal maximized window stopping at taskbar must not trigger fullscreen");
                AssertTrue(!WindowTracker.IsWindowFullscreenOnMonitor(mon, mon, work, false, true),
                    "Desktop shell window (Progman/WorkerW) must never trigger fullscreen");
                AssertTrue(!WindowTracker.IsWindowFullscreenOnMonitor(mon, mon, mon, true, false),
                    "Maximized caption window when taskbar auto-hides must not falsely trigger fullscreen");
                AssertTrue(WindowTracker.IsWindowFullscreenOnMonitor(mon, mon, mon, false, false),
                    "Borderless fullscreen with auto-hidden taskbar must trigger fullscreen");
            });

            Run("Audio track name stays stable across quiet beats and clears when stopped", () =>
            {
                string cached = "";
                DateTime seen = DateTime.MinValue;
                DateTime t0 = DateTime.UtcNow;

                string s1 = MascotCore.ResolveStableNowPlayingTrack(true, "Chill Mix", t0, ref cached, ref seen);
                AssertEq("Chill Mix", s1);

                // Momentary empty probe during soft beat while IsMusicPlaying remains true must NOT clear or flicker
                string s2 = MascotCore.ResolveStableNowPlayingTrack(true, "", t0.AddMilliseconds(300), ref cached, ref seen);
                AssertEq("Chill Mix", s2);

                // Changing track replaces cleanly
                string s3 = MascotCore.ResolveStableNowPlayingTrack(true, "New Song", t0.AddSeconds(2), ref cached, ref seen);
                AssertEq("New Song", s3);

                // Playback stops -> clears immediately
                string s4 = MascotCore.ResolveStableNowPlayingTrack(false, "", t0.AddSeconds(5), ref cached, ref seen);
                AssertEq("", s4);
            });

            Run("Quota signal parser extracts 5h/weekly scopes, model, reset timer, and renders LowUsage & QuotaExhausted", () =>
            {
                bool ex, low;
                QuotaLimitScope sc;
                string reset;

                AssertTrue(MascotCore.ParseQuotaSignal("RESOURCE_EXHAUSTED (code 429): Weekly and 5-hour quota reached. Resets in 2h 15m.", out ex, out low, out sc, out reset),
                    "Exhausted 429 message should parse");
                AssertTrue(ex && !low, "429 should classify as exhausted");
                AssertEq(QuotaLimitScope.Both, sc);
                AssertEq("Resets in 2h 15m", reset);

                AssertTrue(MascotCore.ParseQuotaSignal("Approaching 5-hour usage limit (remaining 12%)", out ex, out low, out sc, out reset),
                    "Low 5h warning should parse");
                AssertTrue(!ex && low, "Warning should classify as low usage");
                AssertEq(QuotaLimitScope.FiveHour, sc);

                var tr = ActivityMonitor.ParseTranscriptLines(new[]
                {
                    "{\"type\":\"USER_INPUT\",\"content\":\"hi\"}",
                    "{\"type\":\"PLANNER_RESPONSE\",\"model\":\"gemini-4-hydrogen-high\",\"status\":\"ERROR\",\"error\":\"RESOURCE_EXHAUSTED (code 429): Weekly quota reached. Resets in 1d 4h.\"}"
                });
                AssertTrue(tr.IsQuotaExhausted, "Transcript error should set IsQuotaExhausted");
                AssertEq(QuotaLimitScope.Weekly, tr.LimitScope);
                AssertEq("Resets in 1d 4h", tr.QuotaResetText);
                AssertEq("Gemini (High)", MascotCore.FormatModelDisplayName(tr.LastModelId));

                foreach (string skin in new[] { Mascot.ClassicSkin, Mascot.DarkSkin, Mascot.LightSkin })
                {
                    var lm = new Mascot(4.2, skin) { Mood = MascotMood.LowUsage, LimitScope = QuotaLimitScope.Both };
                    lm.Snap(2);
                    AssertTrue(lm.AirLayer.Children.Count > 10, skin + ": LowUsage should draw battery, sweat, and scope tag");
                    AssertTrue(PetWindow.DotBrushForMood(MascotMood.LowUsage, skin) != null, skin + ": DotBrushForMood supports LowUsage");

                    var qm = new Mascot(4.2, skin) { Mood = MascotMood.QuotaExhausted, LimitScope = QuotaLimitScope.Weekly };
                    qm.Snap(2);
                    AssertTrue(qm.AirLayer.Children.Count > 10, skin + ": QuotaExhausted should draw empty battery and hourglass");
                    AssertTrue(qm.RecoilTransform.ScaleY < 1.0, skin + ": QuotaExhausted should apply calm slumped posture");

                    var wLow = new Mascot(4.2, skin) { Mood = MascotMood.Working, IsLowUsage = true, LimitScope = QuotaLimitScope.FiveHour };
                    wLow.Snap(2);
                    int gearLow = wLow.GearLayer.Children.Count;
                    int airLow = wLow.AirLayer.Children.Count;
                    var wNorm = new Mascot(4.2, skin) { Mood = MascotMood.Working, IsLowUsage = false };
                    wNorm.Snap(2);
                    AssertTrue(airLow == wNorm.AirLayer.Children.Count + 2, skin + ": IsLowUsage adds 2-rect temple sweat drop on Working");
                    AssertTrue(gearLow == wNorm.GearLayer.Children.Count + 1, skin + ": IsLowUsage replaces normal eyes with tired eyes + flat mouth");
                }

                // Taskbar / outside-app LowUsage & QuotaExhausted replacement + eye tracking
                var idleLatest = new ActivitySnapshot { Mood = MascotMood.Idle };
                var lowFocused = new ActivitySnapshot { Mood = MascotMood.LowUsage, IsLowQuota = true, LimitScope = QuotaLimitScope.FiveHour };
                var exFocused = new ActivitySnapshot { Mood = MascotMood.QuotaExhausted, IsQuotaExhausted = true, LimitScope = QuotaLimitScope.Both };
                AssertEq(MascotMood.LowUsage, PetWindow.ResolveMood(false, MascotMood.Idle, false, true, false, false, false, false, false, lowFocused, null, idleLatest));
                AssertEq(MascotMood.QuotaExhausted, PetWindow.ResolveMood(false, MascotMood.Idle, false, true, false, false, false, false, false, exFocused, null, idleLatest));
                AssertEq(MascotMood.Working, PetWindow.ResolveMood(false, MascotMood.Idle, false, true, false, false, false, false, false, lowFocused, new[] { new ActivitySnapshot { Mood = MascotMood.Working, IsLowQuota = true } }, idleLatest));

                var eyeLeft = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.LowUsage };
                eyeLeft.SetLookOffset(-1.0, 0.0);
                eyeLeft.Snap(1);
                var eyeRight = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.LowUsage };
                eyeRight.SetLookOffset(1.0, 0.0);
                eyeRight.Snap(1);
                double lx0 = System.Windows.Controls.Canvas.GetLeft(eyeLeft.GearLayer.Children[6]);
                double rx0 = System.Windows.Controls.Canvas.GetLeft(eyeRight.GearLayer.Children[6]);
                AssertTrue(rx0 > lx0 + 0.1, "LowUsage eyes should track cursor LookAt horizontally");

                // Sleeping + music only renders left note (Zzz + 5 left-note rects; no right note overlap)
                var sleepNoMusic = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Sleeping, ShowHeadphones = true, IsPlayingMusic = false };
                sleepNoMusic.Snap(25);
                var sleepMusic = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Sleeping, ShowHeadphones = true, IsPlayingMusic = true };
                sleepMusic.Snap(25);
                AssertEq(sleepNoMusic.AirLayer.Children.Count + 5, sleepMusic.AirLayer.Children.Count);

                // Progress bubble estimation & significant milestone gating + settings default
                AssertTrue(new PetSettings().ShowProgressBubble, "ShowProgressBubble should default to true");
                AssertTrue(ActivityMonitor.IsSignificantChecklistStep(1, 3, "Inspect setup"), "1/3 step is significant (>= 25%)");
                AssertTrue(!ActivityMonitor.IsSignificantChecklistStep(1, 10, "Open file"), "Minor 1/10 read step should stay quiet");
                AssertTrue(ActivityMonitor.IsSignificantChecklistStep(1, 10, "Implement auth middleware"), "Major keyword step in 10-step list should trigger bubble");

                var estSmall = new ActivityMonitor.TranscriptInfo { HasTurnActivity = true, TurnToolCount = 1, Mood = MascotMood.Reading };
                ActivityMonitor.ApplyEstimatedTurnProgress(estSmall);
                AssertTrue(estSmall.IsEstimatedProgress && !estSmall.IsSignificantMilestone, "Small estimated read must not pop bubble");

                var estBig = new ActivityMonitor.TranscriptInfo { HasTurnActivity = true, TurnToolCount = 4, TurnHasEdits = true, Mood = MascotMood.Working };
                ActivityMonitor.ApplyEstimatedTurnProgress(estBig);
                AssertTrue(estBig.IsEstimatedProgress && estBig.IsSignificantMilestone, "Major edit milestone estimation triggers bubble");

                string bh, bb, bk;
                AssertTrue(PetWindow.BuildProgressBubbleContent(new ActivitySnapshot
                {
                    SessionId = "s1",
                    HasProgress = true,
                    IsSignificantMilestone = true,
                    StepsDone = 1,
                    StepsTotal = 3,
                    PercentDone = 33,
                    PercentLeft = 67,
                    LastCompletedStepTitle = "Build API",
                    CurrentStepTitle = "Write tests",
                }, out bh, out bb, out bk), "1/3 checklist builds progress bubble copy");
                AssertTrue(bh.Contains("1/3") && bb.Contains("Done: Build API") && bb.Contains("Next: Write tests"), "Bubble includes done & remaining info");
            });

            Run("Gemini Sparkle skin, 1.55x masks, inverted light eyes, and banner-style low-usage signals work cleanly", () =>
            {
                AssertEq(MascotCore.GeminiSkin, MascotCore.NormalizeSkin("gemini"));
                AssertEq(MascotCore.GeminiSkin, MascotCore.NormalizeSkin("sparkle"));
                AssertEq(27, MascotCore.AgyArchMask.Length);
                AssertEq(30, MascotCore.AgyArchMask[0].Length);
                AssertEq(28, MascotCore.GeminiSparkleMask.Length);
                AssertEq(28, MascotCore.GeminiSparkleMask[0].Length);

                var classicM = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Idle };
                classicM.Snap(0);
                var lightM = new Mascot(4.2, Mascot.LightSkin) { Mood = MascotMood.Idle };
                lightM.Snap(0);
                var gemMascot = new Mascot(4.2, Mascot.GeminiSkin);
                gemMascot.Mood = MascotMood.Thinking;
                gemMascot.Snap(4);
                AssertTrue(gemMascot.Children.Count > 0, "Gemini mascot renders sprite and air layers");

                // Classic uses white eyeball (#F8FAFC) + black pupil; Light Frost inverts (black eyeball + white pupil)
                bool classicHasWhiteEye = false, lightHasDarkEye = false, lightHasWhitePupil = false;
                foreach (var child in classicM.GearLayer.Children)
                {
                    var rect = child as System.Windows.Shapes.Rectangle;
                    var scb = rect != null ? rect.Fill as System.Windows.Media.SolidColorBrush : null;
                    if (scb != null && scb.Color.R == 0xF8 && scb.Color.G == 0xFA && scb.Color.B == 0xFC) classicHasWhiteEye = true;
                }
                foreach (var child in lightM.GearLayer.Children)
                {
                    var rect = child as System.Windows.Shapes.Rectangle;
                    var scb = rect != null ? rect.Fill as System.Windows.Media.SolidColorBrush : null;
                    if (scb == null) continue;
                    if (scb.Color.R == 0x0B && scb.Color.G == 0x12 && scb.Color.B == 0x20) lightHasDarkEye = true;
                    if (scb.Color.R == 0xF8 && scb.Color.G == 0xFA && scb.Color.B == 0xFC) lightHasWhitePupil = true;
                }
                AssertTrue(classicHasWhiteEye, "Classic renders white eyeballs");
                AssertTrue(lightHasDarkEye && lightHasWhitePupil, "Light Frost inverts eyeball and pupil colors");

                // Verify vivid SVG Classic gradient (bright coral/gold crown, green left, pure blue lower arch - not darkened!)
                var crownPx = MascotCore.OfficialArchPixel(0.48, 0.06, false, true, false);
                var centerArchPx = MascotCore.OfficialArchPixel(0.50, 0.62, false, false, true);
                AssertTrue(crownPx.R > 200 && crownPx.G > 110, "Classic SVG crown is bright vibrant warm gold/coral");
                AssertTrue(centerArchPx.B > 220 && centerArchPx.R < 90, "Classic inner arch stays luminous Google Blue");

                bool ex, low;
                QuotaLimitScope scope;
                string reset;
                AssertTrue(MascotCore.ParseQuotaSignal("Low usage · 5-hour limit resets in 1h 20m", out ex, out low, out scope, out reset), "Detects 5-hour low usage banner");
                AssertTrue(!ex && low && scope == QuotaLimitScope.FiveHour && reset.Contains("1h 20m"), "Parses 5h low-usage banner details");

                AssertTrue(MascotCore.ParseQuotaSignal("85% used on weekly usage", out ex, out low, out scope, out reset), "Detects high percentage weekly usage");
                AssertTrue(!ex && low && scope == QuotaLimitScope.Weekly, "Parses weekly percentage low-usage");

                AssertTrue(!MascotCore.ParseQuotaSignal("Quota: 92% remaining", out ex, out low, out scope, out reset), "Healthy quota remaining must not trigger LowUsage");
                AssertTrue(!MascotCore.ParseQuotaSignal("Workflow credits info", out ex, out low, out scope, out reset), "Substring 'low' in 'workflow' must not trigger LowUsage");
                AssertTrue(!MascotCore.ParseQuotaSignal("Allow 5-hour usage", out ex, out low, out scope, out reset), "Substring 'low' in 'allow' must not trigger LowUsage");
            });

            Run("Placement transition curves and Gemini desktop classification work cleanly", () =>
            {
                AssertEq(MascotCore.SpringTransition, MascotCore.NormalizeTransitionStyle("spring"));
                AssertEq(MascotCore.HopTransition, MascotCore.NormalizeTransitionStyle("arc"));
                AssertEq(MascotCore.InstantTransition, MascotCore.NormalizeTransitionStyle("snap"));

                // Hop launches immediately into its slow parabolic arc (zero crouch delay, same speed)
                var hst = new MascotCore.TransitionState { BaseX = 0, BaseY = 0, ScaleX = 1, ScaleY = 1 };
                double dx, dy;
                AssertTrue(MascotCore.StepPlacementTransition(MascotCore.HopTransition, 400, 0, 0.05, ref hst, out dx, out dy), "Hop launches immediately");
                AssertTrue(dx > 0 && dy < 0, "Hop starts airborne arc without crouch delay");

                // Hop Phase 2: Slow airborne parabolic arc + linear size adjustment
                var hstSize = new MascotCore.TransitionState { BaseX = 0, BaseY = 0, ScaleX = 1, ScaleY = 1, DisplayPx = 6.0 };
                double hdx = 0, hdy = 0;
                for (int i = 0; i < 6; i++)
                    MascotCore.StepPlacementTransition(MascotCore.HopTransition, 400, 0, 3.6, 0.05, ref hstSize, out hdx, out hdy);
                AssertTrue(hdx > 10 && hdx < 390 && hdy < -15.0, "Hop launches in a visible parabolic arc");
                double expectedLinearPx = 6.0 + (3.6 - 6.0) * (hstSize.BaseX / 400.0);
                AssertTrue(Math.Abs(hstSize.DisplayPx - expectedLinearPx) < 0.08, "Pixel size adjusts linearly with progress toward final position");

                // Switching back mid-hop reverses smoothly along the EXACT same trajectory & scales size back
                double peakX = hdx, peakY = hdy;
                MascotCore.StepPlacementTransition(MascotCore.HopTransition, 0, 0, 6.0, 0.05, ref hstSize, out hdx, out hdy);
                AssertTrue(hstSize.HopDir == -1 && hdx < peakX && hdy < -10.0, "Switching back mid-hop reverses along the same airborne arc");
                AssertTrue(hstSize.DisplayPx > 3.6 && hstSize.DisplayPx <= 6.0, "Reversing linearly restores pixel size toward origin size");

                // Glide size linearly tracks travel progress toward destination
                var gst = new MascotCore.TransitionState { BaseX = 0, BaseY = 0, ScaleX = 1, ScaleY = 1, DisplayPx = 6.0 };
                double gdx, gdy;
                for (int i = 0; i < 4; i++)
                    MascotCore.StepPlacementTransition(MascotCore.GlideTransition, 500, 0, 3.5, 0.025, ref gst, out gdx, out gdy);
                double gExpPx = 6.0 + (3.5 - 6.0) * (gst.BaseX / 500.0);
                AssertTrue(gst.BaseX > 50 && gst.BaseX < 450 && Math.Abs(gst.DisplayPx - gExpPx) < 0.05, "Glide interpolates size linearly with position");

                // Verify authentic colors sampled directly from oglogo/google-gemini.svg (Top=Red, Left=Yellow, Bottom=Green, Right=Blue)
                var topPx = MascotCore.GeminiPixel(0.50, 0.05, false, false, false, false);
                var leftPx = MascotCore.GeminiPixel(0.05, 0.50, false, false, false, false);
                var botPx = MascotCore.GeminiPixel(0.50, 0.95, false, false, false, false);
                var rightPx = MascotCore.GeminiPixel(0.95, 0.50, false, false, false, false);
                AssertTrue(topPx.R > 200 && topPx.G < 130, "Gemini top tip matches SVG Coral Red");
                AssertTrue(leftPx.R > 200 && leftPx.G > 140 && leftPx.B < 90, "Gemini left tip matches SVG Gold Yellow");
                AssertTrue(botPx.G > 150 && botPx.G > botPx.R, "Gemini bottom tip matches SVG Emerald Green");
                AssertTrue(rightPx.B > rightPx.R && rightPx.B > 210, "Gemini right half matches SVG Vivid Blue");

                AssertEq("", WindowTracker.TryMatchQuotaText("PASS  Quota signal parser & QuotaExhausted work cleanly"));
                AssertEq("", WindowTracker.TryMatchQuotaText("`QuotaExhausted` = 100%"));

                double ix = 10, iy = 10, ivx = 0, ivy = 0, ihop = 0, idx, idy;
                AssertTrue(MascotCore.StepPlacementTransition(MascotCore.InstantTransition, 400, 220, 0.016, ref ix, ref iy, ref ivx, ref ivy, ref ihop, out idx, out idy), "Instant transition moves");
                AssertEq(400.0, idx);
                AssertEq(220.0, idy);

                AssertTrue(WindowTracker.IsGeminiProcessName("Gemini.exe"), "Matches Gemini.exe desktop process");
                AssertTrue(!WindowTracker.IsGeminiProcessName("chrome.exe"), "Excludes Chrome browser");
                AssertTrue(WindowTracker.IsStartOrShellPopupProcessName("StartMenuExperienceHost.exe"), "Matches Windows 11 Start Menu host");
                AssertTrue(WindowTracker.IsStartOrShellPopupProcessName("SearchHost"), "Matches Windows Search host");
                AssertTrue(!WindowTracker.IsStartOrShellPopupProcessName("Antigravity"), "Must not treat Antigravity as Start popup");

                var multi = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Multitasking, ActiveSessionCount = 6 };
                multi.Snap(6);
                AssertTrue(multi.BehindLayer.Children.Count >= 1 && multi.AirLayer.Children.Count >= 1,
                    "Multitasking juggles orbs across both BehindLayer and AirLayer for 3D depth");

                var creative = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Idle };
                creative.Snap(72); // phase 0 shooting star overhead
                AssertTrue(creative.GearLayer.Children.Count >= 4 && creative.AirLayer.Children.Count >= 2,
                    "Creative Idle show renders shooting star micro-animation smoothly");
                creative.Snap(100); // phase 1 wink + spinner (zero resting arms in Idle)
                AssertTrue(creative.GearLayer.Children.Count == 3 && creative.AirLayer.Children.Count >= 5,
                    "Creative Idle phase 1 renders playful wink and spinning star");

                MascotMood gm;
                string glabel;
                AssertTrue(MascotCore.ClassifyGeminiUiSignal(true, false, false, false, false, false, false, 0.5, out gm, out glabel), "Early streaming classifies as Thinking");
                AssertEq(MascotMood.Thinking, gm);

                AssertTrue(MascotCore.ClassifyGeminiUiSignal(true, false, false, false, false, false, false, 4.0, out gm, out glabel), "Sustained streaming falls back cleanly to Working");
                AssertEq(MascotMood.Working, gm);

                AssertTrue(MascotCore.ClassifyGeminiUiSignal(true, false, false, true, false, false, false, 3.0, out gm, out glabel), "Web search banner maps to Searching");
                AssertEq(MascotMood.Searching, gm);
            });

            Run("Zero-glitch landing continuity, creative transitions, and polished mood scenes", () =>
            {
                string[] styles =
                {
                    MascotCore.HopTransition,
                    MascotCore.SwoopTransition,
                    MascotCore.SkipTransition,
                    MascotCore.DashTransition,
                    MascotCore.WarpTransition,
                    MascotCore.GlideTransition,
                    MascotCore.SpringTransition,
                    MascotCore.FloatTransition,
                };
                foreach (string st in styles)
                {
                    var ts = new MascotCore.TransitionState { BaseX = 100, BaseY = 200, ScaleX = 1.0, ScaleY = 1.0, DisplayPx = 4.2 };
                    double prevSx = 1.0, prevSy = 1.0, maxJump = 0.0;
                    double lx = 100, ly = 200;
                    bool settled = false;
                    for (int step = 0; step < 160; step++)
                    {
                        bool moving = MascotCore.StepPlacementTransition(st, 680, 520, 3.2, 0.016, ref ts, out lx, out ly);
                        // Warp intentionally shrinks quickly cleanly over multiple frames; all styles never jump > 0.16 in one 16ms frame
                        double dsx = Math.Abs(ts.ScaleX - prevSx);
                        double dsy = Math.Abs(ts.ScaleY - prevSy);
                        maxJump = Math.Max(maxJump, Math.Max(dsx, dsy));
                        prevSx = ts.ScaleX;
                        prevSy = ts.ScaleY;
                        if (!moving)
                        {
                            settled = true;
                            break;
                        }
                    }
                    AssertTrue(settled, st + ": settles cleanly within frame budget");
                    AssertTrue(maxJump < 0.16, st + ": frame-to-frame scale stays smooth without landing glitch snap (max=" + maxJump.ToString("F3") + ")");
                    AssertTrue(Math.Abs(lx - 680) < 0.2 && Math.Abs(ly - 520) < 0.2, st + ": lands on exact target");
                    AssertTrue(Math.Abs(ts.ScaleX - 1.0) < 0.005 && Math.Abs(ts.ScaleY - 1.0) < 0.005, st + ": rests at neutral 1.0 scale");
                    AssertTrue(Math.Abs(ts.DisplayPx - 3.2) < 0.02, st + ": settles cleanly to target pixel size");
                }

                AssertEq(MascotCore.SwoopTransition, MascotCore.NormalizeTransitionStyle("sky"));
                AssertEq(MascotCore.SkipTransition, MascotCore.NormalizeTransitionStyle("skips"));
                AssertEq(MascotCore.DashTransition, MascotCore.NormalizeTransitionStyle("sonic"));
                AssertEq(MascotCore.WarpTransition, MascotCore.NormalizeTransitionStyle("portal"));

                // Verify O(1) SetTransitionScale & state-preserving CopyAnimationStateFrom
                var srcM = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Reading };
                srcM.Snap(20);
                var prevFirstChild = srcM.GearLayer.Children[0];
                srcM.SetTransitionScale(1.08, 0.92);
                AssertTrue(ReferenceEquals(prevFirstChild, srcM.GearLayer.Children[0]), "SetTransitionScale updates transform without rebuilding visual layers");
                AssertTrue(Math.Abs(srcM.RecoilTransform.ScaleX - 1.08) < 0.005, "SetTransitionScale applies ScaleX");
                var dstM = new Mascot(3.2, Mascot.ClassicSkin) { Mood = MascotMood.Reading };
                dstM.CopyAnimationStateFrom(srcM);
                AssertTrue(Math.Abs(dstM.RecoilTransform.ScaleX - 1.08) < 0.005, "CopyAnimationStateFrom preserves scale & animation continuity across rebuild");

                // Verify Reading open book + Terminal + Error clean mark + Thinking clean cloud + Done
                srcM.Snap(4);
                AssertTrue(srcM.GearLayer.Children.Count >= 18, "Reading renders detailed open hardcover book with gripping paws, text, spine & bookmark");
                var errM = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Error };
                errM.Snap(0); // sin(0)=0 -> mark visible, zero side lightning bolts
                AssertEq(2, errM.AirLayer.Children.Count);
                var thinkM = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Thinking };
                thinkM.Snap(0);
                AssertEq(7, thinkM.AirLayer.Children.Count);
                var termM = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Terminal };
                termM.Snap(16);
                AssertTrue(termM.AirLayer.Children.Count >= 14, "Terminal renders animated scrolling shell prompt & typing lines");

                foreach (string sk in new[] { Mascot.ClassicSkin, Mascot.DarkSkin, Mascot.LightSkin, Mascot.GeminiSkin })
                {
                    var idleM = new Mascot(4.2, sk) { Mood = MascotMood.Idle };
                    idleM.Snap(2);
                    AssertEq(4, idleM.GearLayer.Children.Count); // only 2 sockets + 2 pupils, zero detached resting arms
                }
                var doneM = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Done };
                doneM.Snap(2);
                AssertEq(14, doneM.AirLayer.Children.Count); // shadow + classic 13 celebration confetti pieces

                var darkEyeM = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Idle, DarkEyes = true };
                darkEyeM.Snap(2);
                var eyeBg = ((System.Windows.Shapes.Rectangle)darkEyeM.GearLayer.Children[0]).Fill as System.Windows.Media.SolidColorBrush;
                var eyeGlint = ((System.Windows.Shapes.Rectangle)darkEyeM.GearLayer.Children[2]).Fill as System.Windows.Media.SolidColorBrush;
                AssertTrue(eyeBg != null && eyeBg.Color.R == 0x0B && eyeBg.Color.G == 0x12 && eyeBg.Color.B == 0x20, "DarkEyes renders dark eye background");
                AssertTrue(eyeGlint != null && eyeGlint.Color.R == 0xF8 && eyeGlint.Color.G == 0xFA && eyeGlint.Color.B == 0xFC, "DarkEyes renders white center glint");

                // LowUsage vs QuotaExhausted isolation: Done/Error/Sleeping must never be overwritten by tired sweat/face,
                // and LowUsage/QuotaExhausted props stay cleanly outside body bounds without collision
                var doneLow = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Done, IsLowUsage = true };
                doneLow.Snap(2);
                AssertEq(14, doneLow.AirLayer.Children.Count); // zero temple sweat added on Done celebration

                var lowBat = new Mascot(10.0, Mascot.ClassicSkin) { Mood = MascotMood.LowUsage };
                lowBat.Snap(2);
                // Children[0..1] in AirLayer are sweat drop (~74.5); Children[2] is battery shell (>= 97.5 clear of body & headphones)
                double sweatX = System.Windows.Controls.Canvas.GetLeft(lowBat.AirLayer.Children[0]);
                double batLeft = System.Windows.Controls.Canvas.GetLeft(lowBat.AirLayer.Children[2]);
                AssertTrue(sweatX >= 72.0 && sweatX <= 76.0, "LowUsage temple sweat sits cleanly beside right eye");
                AssertTrue(batLeft >= 97.5, "LowUsage battery floats clear to the right of Agy body & headphones");

                var exHour = new Mascot(10.0, Mascot.ClassicSkin) { Mood = MascotMood.QuotaExhausted };
                exHour.Snap(2);
                double shadowOrBat = System.Windows.Controls.Canvas.GetLeft(exHour.AirLayer.Children[1]);
                AssertTrue(shadowOrBat >= 97.5, "QuotaExhausted battery floats clear of slumped body & headphones");

                var mixedErr = ActivityMonitor.ParseTranscriptLines(new[]
                {
                    "{\"type\":\"PLANNER_RESPONSE\",\"status\":\"ERROR\",\"error\":\"Low usage warning; RESOURCE_EXHAUSTED 429 rate limit exceeded\"}"
                });
                AssertTrue(mixedErr.IsQuotaExhausted && !mixedErr.IsLowQuota, "QuotaExhausted supersedes IsLowQuota so tired & limit-reached never overlap");
            });

            Run("New Year's cap and Idle snowfall render smoothly across all skins and moods", () =>
            {
                var def = new PetSettings();
                AssertTrue(!def.NewYearsCap && !def.IdleSnow, "NewYearsCap and IdleSnow should default to false");
                AssertTrue(MascotCore.NewYearsCapMask.Length == 7 && MascotCore.NewYearsCapMask[0].Length == 22, "NewYearsCapMask stays 22x7");

                foreach (string sk in new[] { Mascot.ClassicSkin, Mascot.DarkSkin, Mascot.LightSkin, Mascot.GeminiSkin })
                {
                    foreach (var md in new[] { MascotMood.Idle, MascotMood.Sleeping, MascotMood.Working, MascotMood.Done, MascotMood.Error, MascotMood.Alert, MascotMood.Question })
                    {
                        var bare = new Mascot(4.2, sk) { Mood = md, ShowHeadphones = true, IsPlayingMusic = true };
                        bare.Snap(6);
                        int bareGear = bare.GearLayer.Children.Count;

                        var capped = new Mascot(4.2, sk) { Mood = md, ShowHeadphones = true, IsPlayingMusic = true, ShowNewYearsCap = true };
                        capped.Snap(6);
                        AssertTrue(capped.GearLayer.Children.Count > bareGear, sk + "/" + md + ": NewYearsCap renders cleanly onto GearLayer with headphones");
                    }
                }

                var snowIdle = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Idle, ShowIdleSnow = true };
                snowIdle.Snap(10);
                AssertTrue(snowIdle.BehindLayer.Children.Count >= 4 && snowIdle.AirLayer.Children.Count >= 4,
                    "Falling snow renders parallax snowflakes in BehindLayer and AirLayer during Idle");

                snowIdle.Mood = MascotMood.Working;
                snowIdle.Snap(10);
                AssertTrue(snowIdle.BehindLayer.Children.Count >= 4, "Falling snow continues seamlessly across active animations");

                snowIdle.ShowIdleSnow = false;
                snowIdle.Snap(10);
                AssertEq(0, snowIdle.BehindLayer.Children.Count);

                AssertEq(MascotMood.Reading, ActivityMonitor.MoodForTool("view_file"));
                AssertEq(MascotMood.Searching, ActivityMonitor.MoodForTool("find_by_name"));
                AssertEq(MascotMood.Terminal, ActivityMonitor.MoodForTool("command_status"));
                AssertEq(MascotMood.Working, ActivityMonitor.MoodForTool("replace_file_content"));
            });

            Run("LyricsEngine computes Chrome GSMTC effectivePos, parses Hinglish/Devanagari packs, and applies offsetMs", () =>
            {
                DateTime baseUtc = new DateTime(2027, 1, 1, 15, 0, 0, DateTimeKind.Utc);
                var snap = new MediaSnapshot
                {
                    IsPlaying = true,
                    Title = "Victory Lap x Seedhe Maut (Official Edit) - YouTube",
                    Artist = "Kbhumbri",
                    PositionSec = 208.20,
                    DurationSec = 240.0,
                    LastUpdatedUtc = new DateTimeOffset(baseUtc, TimeSpan.Zero),
                    CapturedUtc = baseUtc,
                };
                double eff = LyricsEngine.ComputeEffectivePositionSec(snap, baseUtc.AddSeconds(2.04));
                AssertTrue(Math.Abs(eff - 210.24) < 0.01, "Chrome effectivePos should advance by (UtcNow - LastUpdatedTime)");
                snap.IsPlaying = false;
                AssertTrue(Math.Abs(LyricsEngine.ComputeEffectivePositionSec(snap, baseUtc.AddSeconds(5.0)) - 208.20) < 0.01, "Paused position stays frozen");
                snap.IsPlaying = true;
                AssertTrue(Math.Abs(LyricsEngine.ComputeEffectivePositionSec(snap, baseUtc.AddSeconds(80.0)) - 240.0) < 0.01, "Position clamps to DurationSec");

                string json = @"{
                  ""titleMatch"": [""Victory Lap x Seedhe Maut"", ""Kbhumbri edit""],
                  ""artist"": ""Kbhumbri"",
                  ""durationSec"": 240,
                  ""offsetMs"": 300,
                  ""source"": ""gemini-pack"",
                  ""cues"": [
                    { ""t"": 10.0, ""end"": 11.4, ""text"": ""teri yaad mein"", ""style"": ""hinglish"" },
                    { ""t"": 11.2, ""end"": 12.6, ""text"": ""आग लगा दे"", ""style"": ""drop"" }
                  ]
                }";
                var pack = LyricsEngine.ParsePackJson(json, "victory-lap.json");
                AssertTrue(pack != null && pack.Cues.Length == 2, "Pack should parse 2 cues");
                AssertTrue(pack.Cues[0].EndSec < pack.Cues[1].StartSec, "Overlapping cue should be trimmed cleanly");
                AssertTrue(!pack.Cues[0].IsDrop && pack.Cues[1].IsDrop, "Drop style flag should parse");
                AssertTrue(LyricsEngine.ContainsDevanagari(pack.Cues[1].Text), "Devanagari detector should match Hindi drop text");
                AssertTrue(!LyricsEngine.ContainsDevanagari(pack.Cues[0].Text), "Devanagari detector should reject pure Latin");

                var idx = new System.Collections.Generic.List<LyricPackEntry>
                {
                    new LyricPackEntry { FilePath = "victory-lap.json", TitleMatches = pack.TitleMatches, DurationSec = 240, OffsetMs = 300 }
                };
                AssertTrue(LyricsEngine.MatchPack(idx, "Victory Lap x Seedhe Maut (Fred again X Skepta X Seedhe Maut X Krsna) - Kbhumbri edit", "Kbhumbri", 240) != null, "Should match mashup title");
                AssertTrue(LyricsEngine.MatchPack(idx, "Bohemian Rhapsody", "Queen", 355) == null, "Should reject unrelated track");

                var mashupIdx = new System.Collections.Generic.List<LyricPackEntry>
                {
                    new LyricPackEntry { FilePath = "14-smoke.json", TitleMatches = new[] { "SMOKE - KHATTA FLOW/LUKA CHIPPI REMIX | SEEDHE MAUT, KRSNA, BANDZO3rd | 2023", "SMOKE - KHATTA FLOW/LUKA CHIPPI REMIX" }, Artist = "Smoke", DurationSec = 112 },
                    new LyricPackEntry { FilePath = "13-opium.json", TitleMatches = new[] { "\"NAMASTUTE\" by Seedhe Maut but it's Opium | Playboi Carti", "Namastute but it's Opium" }, Artist = "The TANWR's Vault", DurationSec = 132 },
                    new LyricPackEntry { FilePath = "09-bigdawgs.json", TitleMatches = new[] { "BIG DAWGS MASHUP | Hanumankind x Seedhe Maut", "BIG DAWGS MASHUP" }, Artist = "Nir Visuals", DurationSec = 191 },
                };
                AssertTrue(LyricsEngine.MatchPack(mashupIdx, "Luka Chippi", "Seedhe Maut & Bandzo3rd", 142) == null,
                    "Official Luka Chippi must NOT be hijacked by Smoke remix pack");
                AssertTrue(LyricsEngine.MatchPack(mashupIdx, "Namastute", "Seedhe Maut", 120) == null,
                    "Official Namastute must NOT be hijacked by Opium remix pack");
                AssertTrue(LyricsEngine.MatchPack(mashupIdx, "Big Dawgs", "Hanumankind", 190) == null,
                    "Official Big Dawgs must NOT be hijacked by mashup pack even at matching duration");
                AssertTrue(LyricsEngine.MatchPack(mashupIdx, "SMOKE - KHATTA FLOW/LUKA CHIPPI REMIX | SEEDHE MAUT, KRSNA", "Smoke", 112) != null,
                    "Actual Smoke remix must still match pack 14");
                AssertTrue(LyricsEngine.MatchPack(mashupIdx, "BIG DAWGS MASHUP | Hanumankind x Seedhe Maut", "Nir Visuals", 191) != null,
                    "Actual Big Dawgs mashup must still match pack 09");

                var boundaryIdx = new System.Collections.Generic.List<LyricPackEntry>
                {
                    new LyricPackEntry { FilePath = "13-opium.json", TitleMatches = new[] { "Namastute but it's Opium", "Evil Jordan" }, Artist = "The TANWR's Vault", DurationSec = 132, MatchMode = "strict" },
                    new LyricPackEntry { FilePath = "07-kbhumbri.json", TitleMatches = new[] { "Victory Lap x Seedhe Maut - Kbhumbri edit", "Kbhumbri edit" }, Artist = "KBhumbri", DurationSec = 157, MatchMode = "strict" },
                    new LyricPackEntry { FilePath = "01-mukt.json", TitleMatches = new[] { "Victory Lap x Seedhe Maut (MUKT flip)", "MUKT flip" }, Artist = "MuktMusic", DurationSec = 129, MatchMode = "strict" },
                    new LyricPackEntry { FilePath = "studio-clash.json", TitleMatches = new[] { "Dreams" }, Artist = "Fleetwood Mac", DurationSec = 257, MatchMode = "strict" },
                };
                AssertTrue(LyricsEngine.MatchPack(boundaryIdx, "Evil Jordan", "Playboi Carti", 183) == null,
                    "Hard duration + artist gate must block bare alias Evil Jordan on official song (51s diff)");
                AssertTrue(LyricsEngine.MatchPack(boundaryIdx, "Evil Jordan", "Playboi Carti", 132) == null,
                    "Artist gate must block bare non-mashup alias Evil Jordan even at identical duration");
                AssertTrue(LyricsEngine.MatchPack(boundaryIdx, "Dreams", "NF", 257) == null,
                    "Same-duration, exact-title pack must NOT hijack another artist's song");
                AssertTrue(LyricsEngine.MatchPack(boundaryIdx, "Dreams", "Fleetwood Mac", 257) != null,
                    "Same-artist, same-duration exact match should still work");
                AssertTrue(LyricsEngine.MatchPack(boundaryIdx, "Victory Lap x Seedhe Maut (Fred again X Skepta) - Kbhumbri edit", "Fred again..", 159) != null,
                    "Unique mashup edit tag should still match reupload with different channel/artist within 6s");
                AssertTrue(LyricsEngine.MatchPack(boundaryIdx, "Victory Lap x Seedhe Maut (MUKT flip)", "MuktMusic - Topic", 129) != null,
                    "Mashup with ' - Topic' suffix should still match");
                AssertTrue(LyricsEngine.MatchPack(boundaryIdx, "Victory Lap x Seedhe Maut (MUKT flip)", "MuktMusic", 220) == null,
                    "Hard duration gate (>12s) must reject drastically different cut even on exact title");
                AssertEq("Source: Studio (LRCLIB) · Luka Chippi", LyricsEngine.FormatLyricsSourceStatus(true, true, "Luka Chippi", "lrclib", "Luka Chippi - Seedhe Maut"));
                AssertEq("Source: Offline Pack · 14-smoke.json", LyricsEngine.FormatLyricsSourceStatus(true, true, "SMOKE REMIX", "pack:gemini-web", "14-smoke.json"));
                AssertEq("Source: None (no clean sync) · BUZZ", LyricsEngine.FormatLyricsSourceStatus(true, true, "BUZZ", "none", ""));
                AssertEq("Source: Idle (no media)", LyricsEngine.FormatLyricsSourceStatus(true, false, "", "", ""));

                LyricCue cue;
                int cueIdx;
                // offsetMs = +300 delays lyrics: at 10.1s adjusted=9.8s (not yet visible), at 10.4s adjusted=10.1s (visible)
                AssertTrue(!LyricsEngine.FindActiveCue(pack.Cues, 10.1, 300, out cue, out cueIdx), "Positive offsetMs should delay cue start");
                AssertTrue(LyricsEngine.FindActiveCue(pack.Cues, 10.4, 300, out cue, out cueIdx) && cueIdx == 0, "Should activate first cue after offset delay");
                AssertTrue(LyricsEngine.FindActiveCue(pack.Cues, 12.0, 300, out cue, out cueIdx) && cue.IsDrop, "Should activate drop cue");
                AssertTrue(!LyricsEngine.FindActiveCue(pack.Cues, 25.0, 300, out cue, out cueIdx), "Instrumental gap returns false");
            });

            Run("LyricsEngine splits synced LRC into 2-3 word edit bursts, picks best LRCLIB result, and suppresses notes cleanly", () =>
            {
                var fourWords = LyricsEngine.SplitIntoEditChunks("ek do teen chaar", 3);
                AssertEq(2, fourWords.Count);
                AssertEq("ek do", fourWords[0]);
                AssertEq("teen chaar", fourWords[1]);

                string lrc = "[offset:0]\n[00:10.00] we got the city on lock tonight\n[00:14.00] no sleep\n[00:30.00] outro line";
                var cues = LyricsEngine.ParseLrcToEditCues(lrc, 35.0);
                AssertTrue(cues.Length >= 4, "LRC line should be split into multiple 2-3 word edit bursts");
                AssertTrue(cues[cues.Length - 2].EndSec < 19.0, "Long instrumental gap should cap line duration so notes reappear");

                string searchJson = @"[
                  {""trackName"":""Asal G"",""artistName"":""Wrong Artist"",""duration"":300,""syncedLyrics"":""[00:01.00] wrong""},
                  {""trackName"":""Asal G"",""artistName"":""Seedhe Maut"",""duration"":196,""syncedLyrics"":""[00:05.00] asal g""}
                ]";
                string meta;
                string picked = LyricsEngine.SelectBestLrclibSynced(searchJson, "Asal G (Official Audio)", "Seedhe Maut - Topic", 195, out meta);
                AssertTrue(picked != null && picked.Contains("asal g"), "Should choose closest artist + duration synced lyrics");

                string untitledJson = @"[
                  {""trackName"":""Untitled"",""artistName"":""Simple Plan"",""duration"":233,""syncedLyrics"":""[00:55.00] out of your way""}
                ]";
                AssertTrue(LyricsEngine.SelectBestLrclibSynced(untitledJson, "Untitled", "Raga, Seedhe Maut & Hurricane", 233, out meta) == null,
                    "Must reject wrong artist on namesake track like Untitled");
                AssertTrue(LyricsEngine.SelectBestLrclibSynced(untitledJson, "Untitled", "", 233, out meta) == null,
                    "Must reject ambiguous 1-word title when artist is unknown");

                string sparseLrc = "[00:07.10] line1\n[00:09.20] line2\n[00:10.80] line3\n[00:28.70] line4\n[00:30.10] line5\n[01:06.70] line6\n[01:57.59] line7";
                AssertTrue(LyricsEngine.IsSparseOrBrokenLrc(sparseLrc, 232.0), "Should flag 7-line upload for 232s track as sparse/broken");
                AssertTrue(!LyricsEngine.IsSparseOrBrokenLrc(sparseLrc, 35.0), "Should not flag short <60s fixture as sparse");
                string sparseSearchJson = @"[
                  {""trackName"":""BUZZ"",""artistName"":""KR$NA, Seedhe Maut"",""duration"":232,""syncedLyrics"":""[00:07.10] a\n[00:28.70] b\n[01:57.59] c""}
                ]";
                AssertTrue(LyricsEngine.SelectBestLrclibSynced(sparseSearchJson, "BUZZ", "KR$NA & Seedhe Maut", 231, out meta, true) == null,
                    "rejectSparse must reject broken low-density LRCLIB search hits");

                var mWithNotes = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Idle, ShowHeadphones = true, IsPlayingMusic = true, SuppressMusicNotes = false };
                mWithNotes.Snap(4);
                int airWithNotes = mWithNotes.AirLayer.Children.Count;
                int gearWithNotes = mWithNotes.GearLayer.Children.Count;

                var mLyrics = new Mascot(4.2, Mascot.ClassicSkin) { Mood = MascotMood.Idle, ShowHeadphones = true, IsPlayingMusic = true, SuppressMusicNotes = true };
                mLyrics.Snap(4);
                AssertEq(gearWithNotes, mLyrics.GearLayer.Children.Count);
                AssertTrue(mLyrics.AirLayer.Children.Count < airWithNotes, "SuppressMusicNotes should hide floating notes while keeping headphones on");

                var defaults = new PetSettings();
                AssertTrue(defaults.LiveLyrics, "LiveLyrics should default to true");
            });

            Run("Transliterator converts Devanagari to street Hinglish while keeping original Hindi for live bass drops", () =>
            {
                AssertEq("tera bhai seedhe maut", LyricsEngine.TransliterateDevanagariToHinglish("तेरा भाई सीधे मौत"));
                AssertEq("aag laga de", LyricsEngine.TransliterateDevanagariToHinglish("आग लगा दे"));
                AssertEq("namaste", LyricsEngine.TransliterateDevanagariToHinglish("नमस्ते"));
                AssertEq("main hoon zindagi", LyricsEngine.TransliterateDevanagariToHinglish("मैं हूँ ज़िंदगी"));
                AssertEq("khel vs city", LyricsEngine.TransliterateDevanagariToHinglish("खेल vs city"));

                string hindiLrc = "[00:05.00] तेरा भाई सीधे मौत\n[00:08.00] आग लगा दे";
                var cues = LyricsEngine.ParseLrcToEditCues(hindiLrc, 12.0);
                AssertTrue(cues.Length >= 2, "Hindi LRC should parse into cues");
                AssertTrue(!LyricsEngine.ContainsDevanagari(cues[0].Text), "Normal cue Text must be Hinglish Roman script: " + cues[0].Text);
                AssertTrue(LyricsEngine.ContainsDevanagari(cues[0].OriginalText), "OriginalText must preserve Hindi Devanagari for drops");
                AssertEq(cues[0].OriginalText, cues[0].GetDisplayText(true));
                AssertEq(cues[0].Text, cues[0].GetDisplayText(false));

                var bass = new BassDropTracker(48000);
                bool fired = false;
                // 2.0s quiet 440 Hz
                for (int i = 0; i < 48000 * 2; i++)
                    bass.PushSample(0.05 * Math.Sin(2.0 * Math.PI * 440.0 * i / 48000.0));
                // 0.6s heavy 80 Hz drop
                for (int i = 0; i < (int)(48000 * 0.6); i++)
                    if (bass.PushSample(0.90 * Math.Sin(2.0 * Math.PI * 80.0 * i / 48000.0)))
                        fired = true;
                AssertTrue(fired && bass.IsDropActiveNow, "Real-time 40-140 Hz BassDropTracker should detect 80 Hz drop");
            });

            Run("Exact-sync hardening: TT/Shutdown stitcher, strict /api/get & tail-dropout gates, caching, PlaybackRate, and LRC parser", () =>
            {
                // 1) PlaybackRate extrapolation & clamping
                DateTime t0 = new DateTime(2027, 1, 2, 8, 0, 0, DateTimeKind.Utc);
                var rSnap = new MediaSnapshot
                {
                    IsPlaying = true,
                    Title = "Rate Test",
                    PositionSec = 10.0,
                    DurationSec = 200.0,
                    PlaybackRate = 1.25,
                    LastUpdatedUtc = new DateTimeOffset(t0, TimeSpan.Zero),
                    CapturedUtc = t0,
                };
                AssertTrue(Math.Abs(LyricsEngine.ComputeEffectivePositionSec(rSnap, t0.AddSeconds(4.0)) - 15.0) < 0.01, "1.25x PlaybackRate should advance 5s in 4s");
                rSnap.PlaybackRate = 0.85;
                AssertTrue(Math.Abs(LyricsEngine.ComputeEffectivePositionSec(rSnap, t0.AddSeconds(10.0)) - 18.5) < 0.01, "0.85x PlaybackRate should advance 8.5s in 10s");
                AssertEq(1.0, LyricsEngine.ClampPlaybackRate(0.0));
                AssertEq(0.25, LyricsEngine.ClampPlaybackRate(0.1));
                AssertEq(4.0, LyricsEngine.ClampPlaybackRate(9.0));

                // 2) Normalization: ExtractPrimaryArtist, Artist - Track, unbracketed trailing noise, word boundary
                AssertEq("Florence and the Machine", LyricsEngine.ExtractPrimaryArtist("Florence and the Machine"));
                AssertEq("KR$NA", LyricsEngine.ExtractPrimaryArtist("KR$NA, Seedhe Maut"));
                AssertEq("Hanumankind", LyricsEngine.ExtractPrimaryArtist("Hanumankind x Seedhe Maut"));
                AssertEq("Seedhe Maut", LyricsEngine.ExtractPrimaryArtist("Seedhe Maut & Bandzo3rd"));
                string pArtist, pTitle;
                AssertTrue(LyricsEngine.TryParseArtistTitle("Seedhe Maut - TT (Official Visualizer)", out pArtist, out pTitle), "Parses Artist - Track");
                AssertEq("Seedhe Maut", pArtist);
                AssertEq("TT", pTitle);
                AssertEq("Track Name", LyricsEngine.CleanQueryTitle("Track Name Official Visualizer"));
                AssertEq("Track Name", LyricsEngine.CleanQueryTitle("Track Name M/V"));
                AssertEq("Track Name", LyricsEngine.CleanQueryTitle("Track Name - Prod. by Sez"));

                string wordBoundaryJson = @"[
                  {""trackName"":""Redwood"",""artistName"":""Artist"",""duration"":180,""syncedLyrics"":""[00:10.00] a""}
                ]";
                string wbMeta;
                AssertTrue(LyricsEngine.SelectBestLrclibSynced(wordBoundaryJson, "Red", "Artist", 180, out wbMeta, false) == null,
                    "Word-boundary matching must reject substring Redwood for Red");

                // 3) LRC parser: two-pass [offset:] at bottom, inline <mm:ss.xx>, credit filtering, fast-rap non-overlap
                string enhancedLrc =
                    "[00:00.00] Synced by CoolUser\n" +
                    "[00:01.00] Lyrics by Writer\n" +
                    "[00:02.00] LRC by Tester\n" +
                    "[00:03.00] 作词：张三\n" +
                    "[00:04.00] 作曲：李四\n" +
                    "[00:10.00] <00:10.00>hello <00:10.20>world <00:10.40>tonight\n" +
                    "[00:10.08] <00:10.08>fast <00:10.10>rap <00:10.12>bar\n" +
                    "[00:10.16] next line here\n" +
                    "[offset:1000]\n";
                var eCues = LyricsEngine.ParseLrcToEditCues(enhancedLrc, 20.0);
                AssertTrue(eCues.Length >= 3, "Enhanced LRC should produce lyric cues");
                AssertTrue(Math.Abs(eCues[0].StartSec - 9.0) < 0.01, "Two-pass [offset:1000] at end of file must shift earlier lines by -1.0s");
                foreach (var c in eCues)
                {
                    AssertTrue(!c.Text.Contains("<") && !c.Text.Contains(">"), "Inline <mm:ss.xx> tags must be stripped: " + c.Text);
                    AssertTrue(!c.Text.ToLowerInvariant().Contains("synced by") && !c.Text.ToLowerInvariant().Contains("lyrics by") &&
                               !c.Text.ToLowerInvariant().Contains("lrc by") && !c.Text.Contains("作词") && !c.Text.Contains("作曲"),
                               "Credit line leaked into cues: " + c.Text);
                }
                for (int i = 0; i < eCues.Length; i++)
                {
                    AssertTrue(eCues[i].EndSec > eCues[i].StartSec, "Cues must have positive duration");
                    if (i + 1 < eCues.Length)
                    {
                        AssertTrue(eCues[i].StartSec <= eCues[i + 1].StartSec, "Cues must stay sorted by StartSec");
                        AssertTrue(eCues[i].EndSec <= eCues[i + 1].StartSec + 0.0001, "Fast-rap cues must never overlap");
                    }
                }

                // [offset:-500] shifts timestamps +0.5s later
                var negOffCues = LyricsEngine.ParseLrcToEditCues("[00:10.00] late line\n[offset:-500]\n", 15.0);
                AssertTrue(negOffCues.Length == 1 && Math.Abs(negOffCues[0].StartSec - 10.5) < 0.01, "[offset:-500] must delay cues by +0.5s");

                // 4+ word colliding/overlapping timestamps stay stably sorted with no zero-duration cues
                string collide4 =
                    "[00:05.00] one two three four five six\n" +
                    "[00:05.00] alpha beta gamma delta\n" +
                    "[00:05.04] rapid bar one two three four\n" +
                    "[00:12.00] after gap line\n";
                var colCues = LyricsEngine.ParseLrcToEditCues(collide4, 18.0);
                AssertTrue(colCues.Length >= 2, "Colliding 4+ word lines still yield valid cues");
                for (int i = 0; i < colCues.Length; i++)
                {
                    AssertTrue(colCues[i].EndSec > colCues[i].StartSec, "No zero/negative duration cue allowed after clamp");
                    if (i + 1 < colCues.Length)
                    {
                        AssertTrue(colCues[i].StartSec <= colCues[i + 1].StartSec, "Colliding cues must remain sorted");
                        AssertTrue(colCues[i].EndSec <= colCues[i + 1].StartSec + 0.0001, "Colliding cues must not overlap");
                    }
                }

                // Exact GetGapToNextCueSec & GetNextCueInfo assertions
                var gapCues = new[]
                {
                    new LyricCue { StartSec = 10.0, EndSec = 12.0, Text = "first" },
                    new LyricCue { StartSec = 13.5, EndSec = 15.0, Text = "second" },
                };
                int nxtIdx;
                double nxtGap;
                LyricsEngine.GetNextCueInfo(gapCues, 7.5, 0.0, out nxtIdx, out nxtGap);
                AssertEq(0, nxtIdx);
                AssertTrue(Math.Abs(nxtGap - 2.5) < 0.001, "Before cues[0] gap must equal 2.5s");
                LyricsEngine.GetNextCueInfo(gapCues, 12.4, 0.0, out nxtIdx, out nxtGap);
                AssertEq(1, nxtIdx);
                AssertTrue(Math.Abs(nxtGap - 1.1) < 0.001, "Mid-gap must equal 1.1s");
                LyricsEngine.GetNextCueInfo(gapCues, 10.5, 0.0, out nxtIdx, out nxtGap);
                AssertEq(1, nxtIdx);
                AssertTrue(Math.Abs(nxtGap - 3.0) < 0.001, "Inside cue 0 gap to cue 1 must equal 3.0s");
                LyricsEngine.GetNextCueInfo(gapCues, 16.0, 0.0, out nxtIdx, out nxtGap);
                AssertEq(-1, nxtIdx);
                AssertTrue(double.IsPositiveInfinity(nxtGap), "Past last cue gap must be +Infinity");

                // 4) Strict validation: tail dropout (32029722: 366s ending at 106.5s), timestamp collisions, /api/get mismatch & instrumental
                var sb320 = new System.Text.StringBuilder();
                for (int i = 0; i < 62; i++)
                    sb320.AppendFormat("[0{0}:{1:00}.00] line {2}\n", (11 + (int)(i * 1.54)) / 60, (11 + (int)(i * 1.54)) % 60, i);
                string lrc320 = sb320.ToString();
                AssertTrue(LyricsEngine.IsSparseOrBrokenLrc(lrc320, 366.0), "Must reject 32029722-style tail-dropout (366s ending ~106s)");
                AssertTrue(!LyricsEngine.IsSparseOrBrokenLrc(lrc320, 116.0), "Same complete 116s SHUTDOWN LRC must pass at 116s");

                var sbColl = new System.Text.StringBuilder();
                for (int i = 0; i < 20; i++)
                    sbColl.AppendFormat("[00:10.00] dup {0}\n", i);
                AssertTrue(LyricsEngine.IsSparseOrBrokenLrc(sbColl.ToString(), 120.0), "Must reject >30% zero-delta timestamp collisions");

                string getMismatch = "{\"trackName\":\"TT / Shutdown\",\"artistName\":\"Seedhe Maut\",\"duration\":116.0,\"instrumental\":false,\"syncedLyrics\":\"" + EscapeJson(lrc320) + "\"}";
                string gSync, gMeta;
                double gDur;
                AssertTrue(!LyricsEngine.ValidateLrclibGetJson(getMismatch, 237.0, out gSync, out gMeta, out gDur),
                    "/api/get must hard-reject 116s upload when target is 237s");
                string getInstr = "{\"trackName\":\"TT\",\"artistName\":\"Seedhe Maut\",\"duration\":237.0,\"instrumental\":true,\"syncedLyrics\":\"" + EscapeJson(BuildSyntheticLrc(20, 1.0, 222.0, "tt")) + "\"}";
                AssertTrue(!LyricsEngine.ValidateLrclibGetJson(getInstr, 237.0, out gSync, out gMeta, out gDur),
                    "/api/get must reject instrumental == true");

                // 5) TT / Shutdown medley routing: 116s -> SHUTDOWN, 237s -> TT, 353s/357s -> stitched (offsetB=237s), 366s (+13s) -> rejected
                string ttLrc = BuildSyntheticLrc(30, 1.1, 222.0, "ttline");
                string sdLrc = BuildSyntheticLrc(20, 11.88, 105.75, "sdline");
                string ttArr = "[{\"trackName\":\"TT\",\"artistName\":\"Seedhe Maut\",\"duration\":237.0,\"instrumental\":false,\"syncedLyrics\":\"" + EscapeJson(ttLrc) + "\"}]";
                string sdArr = "[{\"trackName\":\"SHUTDOWN\",\"artistName\":\"Seedhe Maut\",\"duration\":116.0,\"instrumental\":false,\"syncedLyrics\":\"" + EscapeJson(sdLrc) + "\"}," +
                               "{\"trackName\":\"SHUTDOWN\",\"artistName\":\"Seedhe Maut\",\"duration\":366.0,\"instrumental\":false,\"syncedLyrics\":\"" + EscapeJson(lrc320) + "\"}]";
                string badGet = getMismatch;

                var fakeClient = new LrclibClient((url, ct) =>
                {
                    if (url.Contains("/api/get?")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = badGet };
                    if (url.Contains("track_name=TT%20%2F%20Shutdown")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = "[]" };
                    if (url.Contains("track_name=TT&")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = ttArr };
                    if (url.Contains("track_name=Shutdown&")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = sdArr };
                    return new HttpResult { Outcome = HttpOutcome.Ok, Body = "[]" };
                });

                LyricCue[] c116, c237, c353, c357, c366;
                string m116, m237, m353, m357, m366;
                bool s116, s237, s353;
                AssertTrue(fakeClient.TryLookup("TT / Shutdown", "Seedhe Maut", 116.0, System.Threading.CancellationToken.None, out c116, out m116, out s116), "116s lookup succeeds");
                AssertTrue(!s116 && m116 == "TT / Shutdown - Seedhe Maut" && c116[0].Text.StartsWith("line"), "116s accepts matching 116s /api/get SHUTDOWN upload");

                AssertTrue(fakeClient.TryLookup("TT / Shutdown", "Seedhe Maut", 237.0, System.Threading.CancellationToken.None, out c237, out m237, out s237), "237s lookup succeeds");
                AssertTrue(!s237 && m237.StartsWith("TT") && c237[0].Text.Contains("ttline"), "237s rejects 116s /api/get mismatch and resolves TT");

                AssertTrue(fakeClient.TryLookup("TT / Shutdown", "Seedhe Maut", 353.0, System.Threading.CancellationToken.None, out c353, out m353, out s353), "353s lookup succeeds");
                AssertTrue(s353 && m353.Contains("TT") && m353.Contains("SHUTDOWN"), "353s stitches TT + SHUTDOWN");
                AssertEq("Source: Studio (LRCLIB · Stitched) · TT / Shutdown", LyricsEngine.FormatLyricsSourceStatus(true, true, "TT / Shutdown", "lrclib-stitched", m353));
                bool foundShiftedSd = false;
                for (int i = 0; i < c353.Length; i++)
                {
                    if (c353[i].Text.Contains("sdline") && c353[i].StartSec >= 237.0 + 11.8 && c353[i].StartSec <= 237.0 + 12.1)
                        foundShiftedSd = true;
                    if (i + 1 < c353.Length)
                        AssertTrue(c353[i].EndSec <= c353[i + 1].StartSec + 0.0001, "Stitched cues stay strictly non-overlapping");
                }
                AssertTrue(foundShiftedSd, "Stitched partB (SHUTDOWN) at 353s exact back-to-back must use offsetB = 237.0s");

                AssertTrue(LyricsEngine.TrySelectStitchedMedley(ttArr, sdArr, "TT", "Shutdown", "Seedhe Maut", 357.0, out c357, out m357), "357s (+4s diff) stitches TT + SHUTDOWN within +-6s");
                AssertTrue(m357.Contains("TT") && m357.Contains("SHUTDOWN"), "357s stitch meta names TT + SHUTDOWN");
                bool foundSd357 = false;
                for (int i = 0; i < c357.Length; i++)
                {
                    if (c357[i].Text.Contains("sdline") && c357[i].StartSec >= 237.0 + 11.8 && c357[i].StartSec <= 237.0 + 12.1)
                        foundSd357 = true;
                    if (i + 1 < c357.Length)
                        AssertTrue(c357[i].EndSec <= c357[i + 1].StartSec + 0.0001, "357s stitched cues stay strictly non-overlapping");
                }
                AssertTrue(foundSd357, "Stitched partB (SHUTDOWN) at 357s (+4s diff) must use offsetB = bestA.DurationSec = 237.0s");

                AssertTrue(!LyricsEngine.TrySelectStitchedMedley(ttArr, sdArr, "TT", "Shutdown", "Seedhe Maut", 366.0, out c366, out m366),
                    "366s (+13s split interlude/outro) must be rejected instead of drifting partB");

                // 6) Non-caching of |0 (durationSec < 15) and transient errors (429 / 5xx / timeout)
                int zeroCalls = 0;
                var zeroClient = new LrclibClient((url, ct) =>
                {
                    zeroCalls++;
                    return new HttpResult { Outcome = HttpOutcome.NotFound };
                });
                LyricCue[] dummyCues; string dummyMeta; bool dummyStitched;
                AssertTrue(!zeroClient.TryLookup("NoDurTrack", "Artist", 0.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "First 0s lookup misses");
                int callsAfterFirst = zeroCalls;
                AssertTrue(!zeroClient.TryLookup("NoDurTrack", "Artist", 0.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Second 0s lookup hits network again (not cached under |0)");
                AssertTrue(zeroCalls > callsAfterFirst, "durationSec < 15 must NOT cache under |0");
                AssertTrue(!zeroClient.HasCachedEntry("NoDurTrack", "Artist", 0.0), "LRU miss cache must not store |0 entries");

                int transientCalls = 0;
                var transientClient = new LrclibClient((url, ct) =>
                {
                    transientCalls++;
                    return new HttpResult { Outcome = HttpOutcome.TransientError };
                });
                AssertTrue(!transientClient.TryLookup("FlakySong", "Artist", 200.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Transient error returns false");
                int afterTransient1 = transientCalls;
                AssertTrue(!transientClient.TryLookup("FlakySong", "Artist", 200.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Immediate retry respects 20s cooldown");
                AssertEq(afterTransient1, transientCalls);
                AssertTrue(!transientClient.HasCachedEntry("FlakySong", "Artist", 200.0), "Transient error must NOT enter permanent LRU miss cache");
                AssertTrue(transientClient.HasTransientCooldown("FlakySong", "Artist", 200.0), "Transient error must set short cooldown");

                // Recovery after 0s -> 237s duration arrival succeeds with real duration
                bool allowMatch = false;
                var recClient = new LrclibClient((url, ct) =>
                {
                    if (!allowMatch) return new HttpResult { Outcome = HttpOutcome.NotFound };
                    if (url.Contains("duration=237") || url.Contains("track_name=TT&"))
                        return new HttpResult { Outcome = HttpOutcome.Ok, Body = ttArr };
                    return new HttpResult { Outcome = HttpOutcome.NotFound };
                });
                AssertTrue(!recClient.TryLookup("TT", "Seedhe Maut", 0.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Initial 0s miss");
                AssertTrue(!recClient.HasCachedEntry("TT", "Seedhe Maut", 0.0), "Initial 0s miss is not cached");
                allowMatch = true;
                AssertTrue(recClient.TryLookup("TT", "Seedhe Maut", 237.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Recovers immediately once real 237s duration arrives");

                // Artist - Track fallback when channel is generic YouTube
                var chClient = new LrclibClient((url, ct) =>
                {
                    if (url.Contains("track_name=TT&artist_name=Seedhe%20Maut"))
                        return new HttpResult { Outcome = HttpOutcome.Ok, Body = ttArr };
                    return new HttpResult { Outcome = HttpOutcome.NotFound };
                });
                AssertTrue(chClient.TryLookup("Seedhe Maut - TT", "YouTube", 237.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Artist - Track fallback resolves when artist is generic YouTube");
                AssertTrue(dummyMeta.StartsWith("TT"), "Resolved TT via Artist - Track split");

                // TT / Shutdown at 116s also resolves partB SHUTDOWN when /api/get returns 404
                var slash404Client = new LrclibClient((url, ct) =>
                {
                    if (url.Contains("/api/get?")) return new HttpResult { Outcome = HttpOutcome.NotFound };
                    if (url.Contains("track_name=TT&")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = ttArr };
                    if (url.Contains("track_name=Shutdown&")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = sdArr };
                    return new HttpResult { Outcome = HttpOutcome.Ok, Body = "[]" };
                });
                AssertTrue(slash404Client.TryLookup("TT / Shutdown", "Seedhe Maut", 116.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "116s fallback finds SHUTDOWN");
                AssertTrue(!dummyStitched && dummyMeta == "SHUTDOWN - Seedhe Maut" && dummyCues[0].Text.StartsWith("sdline"), "116s resolves SHUTDOWN (not stitched)");

                // Cancelled lookup and cancel-after-transient leave zero cooldown & zero LRU cache
                var cancelClient = new LrclibClient((url, ct) => new HttpResult { Outcome = HttpOutcome.Cancelled });
                AssertTrue(!cancelClient.TryLookup("CancelSong", "Artist", 200.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Cancelled lookup returns false");
                AssertTrue(!cancelClient.HasCachedEntry("CancelSong", "Artist", 200.0), "Cancelled lookup must not cache");
                AssertTrue(!cancelClient.HasTransientCooldown("CancelSong", "Artist", 200.0), "Cancelled lookup must not set cooldown");

                int catCalls = 0;
                var ctsCancel = new System.Threading.CancellationTokenSource();
                var cancelAfterTransClient = new LrclibClient((url, ct) =>
                {
                    catCalls++;
                    if (catCalls == 1)
                    {
                        ctsCancel.Cancel();
                        return new HttpResult { Outcome = HttpOutcome.TransientError };
                    }
                    return new HttpResult { Outcome = HttpOutcome.Cancelled };
                });
                AssertTrue(!cancelAfterTransClient.TryLookup("CatSong", "Artist", 200.0, ctsCancel.Token, out dummyCues, out dummyMeta, out dummyStitched), "Cancel after transient returns false");
                AssertEq(1, catCalls);
                AssertTrue(!cancelAfterTransClient.HasCachedEntry("CatSong", "Artist", 200.0), "Cancel after transient must not cache");
                AssertTrue(!cancelAfterTransClient.HasTransientCooldown("CatSong", "Artist", 200.0), "Cancel after transient must not set cooldown");
                ctsCancel.Dispose();

                // Transient error short-circuits remaining fallback queries inside one lookup
                int scCalls = 0;
                var scClient = new LrclibClient((url, ct) =>
                {
                    scCalls++;
                    return new HttpResult { Outcome = HttpOutcome.TransientError };
                });
                AssertTrue(!scClient.TryLookup("TT / Shutdown", "Seedhe Maut & KR$NA", 353.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Transient medley fails fast");
                AssertEq(1, scCalls);

                // Duplicate-track & cross-artist / generic-artist stitch rejections
                LyricCue[] badStitch; string badStitchMeta;
                string dupIdA = "[{\"id\":42,\"trackName\":\"Part A\",\"artistName\":\"Same\",\"duration\":120.0,\"syncedLyrics\":\"" + EscapeJson(BuildSyntheticLrc(20, 1.0, 110.0, "a")) + "\"}]";
                string dupIdB = "[{\"id\":42,\"trackName\":\"Part B\",\"artistName\":\"Same\",\"duration\":120.0,\"syncedLyrics\":\"" + EscapeJson(BuildSyntheticLrc(20, 1.0, 110.0, "b")) + "\"}]";
                AssertTrue(!LyricsEngine.TrySelectStitchedMedley(dupIdA, dupIdB, "Part A", "Part B", "Same", 240.0, out badStitch, out badStitchMeta), "Same LRCLIB id must not stitch");

                string sameSync = EscapeJson(BuildSyntheticLrc(20, 1.0, 110.0, "dup"));
                string dupSyncA = "[{\"id\":1,\"trackName\":\"Part A\",\"artistName\":\"Same\",\"duration\":120.0,\"syncedLyrics\":\"" + sameSync + "\"}]";
                string dupSyncB = "[{\"id\":2,\"trackName\":\"Part B\",\"artistName\":\"Same\",\"duration\":120.0,\"syncedLyrics\":\"" + sameSync + "\"}]";
                AssertTrue(!LyricsEngine.TrySelectStitchedMedley(dupSyncA, dupSyncB, "Part A", "Part B", "Same", 240.0, out badStitch, out badStitchMeta), "Identical syncedLyrics must not stitch");

                string dupMetaA = "[{\"id\":1,\"trackName\":\"Same Track\",\"artistName\":\"Same\",\"duration\":120.0,\"syncedLyrics\":\"" + EscapeJson(BuildSyntheticLrc(20, 1.0, 110.0, "aa")) + "\"}]";
                string dupMetaB = "[{\"id\":2,\"trackName\":\"Same Track\",\"artistName\":\"Same\",\"duration\":121.0,\"syncedLyrics\":\"" + EscapeJson(BuildSyntheticLrc(20, 1.0, 110.0, "bb")) + "\"}]";
                AssertTrue(!LyricsEngine.TrySelectStitchedMedley(dupMetaA, dupMetaB, "Same Track", "Same Track", "Same", 241.0, out badStitch, out badStitchMeta), "Same normalized title/artist within 2s must not stitch");

                string crossA = "[{\"id\":1,\"trackName\":\"Alpha\",\"artistName\":\"Artist One\",\"duration\":120.0,\"syncedLyrics\":\"" + EscapeJson(BuildSyntheticLrc(20, 1.0, 110.0, "aa")) + "\"}]";
                string crossB = "[{\"id\":2,\"trackName\":\"Beta\",\"artistName\":\"Artist Two\",\"duration\":120.0,\"syncedLyrics\":\"" + EscapeJson(BuildSyntheticLrc(20, 1.0, 110.0, "bb")) + "\"}]";
                AssertTrue(!LyricsEngine.TrySelectStitchedMedley(crossA, crossB, "Alpha", "Beta", "", 240.0, out badStitch, out badStitchMeta), "Generic/empty targetArtist must reject cross-artist stitch");
                AssertTrue(!LyricsEngine.TrySelectStitchedMedley(crossA, crossB, "Alpha", "Beta", "YouTube", 240.0, out badStitch, out badStitchMeta), "YouTube targetArtist must reject cross-artist stitch");

                // Real slash titles: "911 / Mr. Lonely" full match wins; "24/7" is not split
                string spA, spB;
                AssertTrue(!LyricsEngine.TrySplitSlashTitle("24/7", out spA, out spB), "Unspaced 24/7 must not split");
                string realSlashLrc = BuildSyntheticLrc(24, 2.0, 240.0, "lonely");
                string realSlashGet = "{\"id\":911,\"trackName\":\"911 / Mr. Lonely\",\"artistName\":\"Tyler\",\"duration\":255.0,\"instrumental\":false,\"syncedLyrics\":\"" + EscapeJson(realSlashLrc) + "\"}";
                var slashClient = new LrclibClient((url, ct) =>
                {
                    if (url.Contains("/api/get?")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = realSlashGet };
                    throw new Exception("Should not fall back to split search when full slash title matches");
                });
                AssertTrue(slashClient.TryLookup("911 / Mr. Lonely", "Tyler", 255.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Full slash title matches directly");
                AssertTrue(!dummyStitched && dummyMeta == "911 / Mr. Lonely - Tyler", "Full slash title must not be stitched");

                // LookupSearchOnlySynced merges q= JSON even when structured search returns non-empty junk
                string junkArr = "[{\"id\":999,\"trackName\":\"Wrong Song\",\"artistName\":\"Seedhe Maut\",\"duration\":237.0,\"syncedLyrics\":\"" + EscapeJson(ttLrc) + "\"}]";
                var mergeClient = new LrclibClient((url, ct) =>
                {
                    if (url.Contains("/api/get?")) return new HttpResult { Outcome = HttpOutcome.NotFound };
                    if (url.Contains("track_name=TT%20%2F%20Shutdown")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = "[]" };
                    if (url.Contains("search?track_name=TT&")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = junkArr };
                    if (url.Contains("search?q=TT")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = ttArr };
                    if (url.Contains("search?track_name=Shutdown&")) return new HttpResult { Outcome = HttpOutcome.Ok, Body = sdArr };
                    return new HttpResult { Outcome = HttpOutcome.Ok, Body = "[]" };
                });
                AssertTrue(mergeClient.TryLookup("TT / Shutdown", "Seedhe Maut", 353.0, System.Threading.CancellationToken.None, out dummyCues, out dummyMeta, out dummyStitched), "Merged search JSON finds TT from q= fallback");
                AssertTrue(dummyStitched && dummyMeta.Contains("TT") && dummyMeta.Contains("SHUTDOWN"), "Stitched medley used merged q= candidate");

                // LyricsService DurationResolveState: 0s single-shot fallback, durShifted stability debounce + max 2 cap, DVR suppression
                var ds = new LyricsService.DurationResolveState();
                bool waitFlag;
                DateTime baseT = new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc);
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 0.0, baseT, true, out waitFlag) && waitFlag, "0s track change waits");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 0.0, baseT.AddMilliseconds(1000), false, out waitFlag) && waitFlag, "Still waiting before 2.0s");
                AssertTrue(LyricsService.EvaluateDurationResolve(ref ds, 0.0, baseT.AddMilliseconds(2100), false, out waitFlag), "Fires single-shot fallback past 2.0s");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 0.0, baseT.AddMilliseconds(5000), false, out waitFlag), "Never re-fires while stuck at 0s");
                AssertTrue(LyricsService.EvaluateDurationResolve(ref ds, 237.0, baseT.AddMilliseconds(5500), false, out waitFlag), "Initial 0s -> 237s arrival fires immediately");

                // Shift #1 requires +-2s stability for >= 1.6s
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 260.0, baseT.AddSeconds(10), false, out waitFlag) && waitFlag, "Shift starts debounce");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 261.0, baseT.AddSeconds(11), false, out waitFlag) && waitFlag, "Shift still debouncing at 1.0s");
                AssertTrue(LyricsService.EvaluateDurationResolve(ref ds, 260.5, baseT.AddSeconds(11.7), false, out waitFlag), "Shift #1 fires after 1.7s stability");

                // Shift #2 succeeds after stability
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 290.0, baseT.AddSeconds(20), false, out waitFlag) && waitFlag, "Shift #2 starts debounce");
                AssertTrue(LyricsService.EvaluateDurationResolve(ref ds, 290.0, baseT.AddSeconds(21.7), false, out waitFlag), "Shift #2 fires");

                // Shift #3 capped at max 2
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 340.0, baseT.AddSeconds(30), false, out waitFlag), "Shift #3 blocked by cap");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref ds, 340.0, baseT.AddSeconds(35), false, out waitFlag), "Shift #3 stays blocked");

                // Live-stream steady monotonic positive DVR growth suppressed
                var dvr = new LyricsService.DurationResolveState();
                AssertTrue(LyricsService.EvaluateDurationResolve(ref dvr, 3600.0, baseT, true, out waitFlag), "Live DVR initial resolve");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref dvr, 3602.0, baseT.AddSeconds(1), false, out waitFlag), "DVR +2s tick 1");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref dvr, 3604.0, baseT.AddSeconds(2), false, out waitFlag), "DVR +2s tick 2");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref dvr, 3606.0, baseT.AddSeconds(3), false, out waitFlag), "DVR +2s tick 3 marks live DVR");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref dvr, 3620.0, baseT.AddSeconds(20), false, out waitFlag) || dvr.SuppressLiveDvr == false, "DVR suppresses steady growth");
                // Step up by +3s several times past +10s delta -> never triggers re-resolve even if held
                var dvr2 = new LyricsService.DurationResolveState();
                AssertTrue(LyricsService.EvaluateDurationResolve(ref dvr2, 3600.0, baseT, true, out waitFlag), "Live DVR2 initial");
                for (int k = 1; k <= 6; k++)
                    AssertTrue(!LyricsService.EvaluateDurationResolve(ref dvr2, 3600.0 + k * 3.0, baseT.AddSeconds(k * 2.0), false, out waitFlag), "DVR2 monotonic growth suppressed at step " + k);
                AssertTrue(dvr2.SuppressLiveDvr, "DVR2 marked live stream");
                AssertTrue(!LyricsService.EvaluateDurationResolve(ref dvr2, 3618.0, baseT.AddSeconds(20.0), false, out waitFlag), "DVR2 stays suppressed even after holding");
            });

            Console.WriteLine("Tests complete: " + passed + " passed, " + failed + " failed.");
            return failed == 0 ? 0 : 1;
        }

        static void Run(string name, Action body)
        {
            try { body(); passed++; Console.WriteLine("  PASS  " + name); }
            catch (Exception e) { failed++; Console.WriteLine("  FAIL  " + name + " -> " + e.Message); }
        }

        static void AssertEq<T>(T expected, T actual)
        {
            if (!Equals(expected, actual))
                throw new Exception("Expected '" + expected + "' but got '" + actual + "'");
        }

        static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        static string BuildSyntheticLrc(int lineCount, double firstSec, double lastSec, string prefix)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < lineCount; i++)
            {
                double t = lineCount > 1 ? firstSec + (lastSec - firstSec) * i / (lineCount - 1) : firstSec;
                int mm = (int)(t / 60.0);
                double ss = t - mm * 60.0;
                sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "[{0:00}:{1:00.00}] {2}{3}\n", mm, ss, prefix, i);
            }
            return sb.ToString();
        }

        static string EscapeJson(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
        }
    }
}
