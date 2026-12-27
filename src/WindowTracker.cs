using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using Microsoft.Win32;

namespace AgyPet
{
    public struct TaskbarSpan
    {
        public readonly double Start, End;
        public TaskbarSpan(double start, double end) { Start = start; End = end; }
    }

    // Tracks Antigravity App and Antigravity IDE windows, active chat title,
    // outer composer card bounds, user typing state, dictation, and voice mode (listening vs speaking).
    class WindowTracker
    {
        const string MicStore = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
        const string MicOnButton = "Turn off microphone";
        const string MicOffButton = "Turn on microphone";

        public bool IsOpen { get; private set; }
        public bool IsMinimized { get; private set; }
        public bool IsAppOpen { get; private set; }
        public bool IsAppMinimized { get; private set; }
        public bool IsGeminiOpen { get; private set; }
        public bool IsGeminiInFront { get; private set; }
        public bool IsGeminiBusy { get; private set; }
        public MascotMood GeminiMood { get; private set; }
        public string GeminiActionLabel { get; private set; }
        public bool HasActiveCli { get; private set; }
        public bool HasVisibleCli { get; private set; }
        public bool IsCliMinimized { get; private set; }
        public bool IsInFront { get; private set; }
        public bool IsTargetVisible { get; private set; }
        public bool IsCliInFront { get; private set; }
        public bool IsTargetFullscreen { get; private set; }
        public bool IsOtherAppFullscreen { get; private set; }
        public bool IsStartOrShellPopupOpen { get; private set; }
        public Rect FullscreenMonitorBoundsPx { get; private set; }
        public Rect TargetMonitorBoundsPx { get; private set; }
        public bool TrackCliWindows { get; set; }
        public string CliPlacementMode { get; set; }
        public volatile bool TrackTaskbarItems;
        public volatile bool TrackMusicAudio;
        public Rect WindowBoundsPx { get; private set; }
        public Rect ChatBoxBoundsPx { get; private set; }
        public IntPtr WindowHandle { get; private set; }
        public string ActiveChatTitle { get; private set; }
        public string[] ActiveChatCandidates { get; private set; }

        public bool IsUserTyping { get; private set; }
        public bool InDictation { get; private set; }
        public bool InVoiceMode { get; private set; }
        public bool VoiceAgentSpeaking { get; private set; }
        public bool IsMusicPlaying { get; private set; }
        public string NowPlayingTrack { get; private set; }
        public string VisibleQuotaText { get; private set; }

        string lastObservedQuotaText = "";
        volatile HashSet<uint> targetPids = new HashSet<uint>();
        HashSet<uint> geminiPids = new HashSet<uint>();
        HashSet<uint> cliHostPids = new HashSet<uint>();
        HashSet<uint> terminalPids = new HashSet<uint>();
        HashSet<uint> shellPopupPids = new HashSet<uint>();
        volatile bool startOrShellPopupOpen;
        bool hasActiveCliProcess;
        DateTime pidsRefreshed = DateTime.MinValue;
        readonly uint selfPid = (uint)Process.GetCurrentProcess().Id;

        volatile IntPtr probeHwnd = IntPtr.Zero;
        volatile bool probeActive;
        volatile bool probeIsGemini;
        volatile bool probedVoice, probedDictation, probedAgentSpeaking, probedMusicPlaying;
        volatile bool probedGeminiBusy;
        volatile MascotMood probedGeminiMood = MascotMood.Idle;
        volatile string probedGeminiAction = "";
        volatile string probedNowPlaying = "";
        volatile string probedQuotaText = "";
        bool wasGeminiStreaming;
        DateTime geminiStreamStartUtc = DateTime.MinValue;
        DateTime geminiDoneUntilUtc = DateTime.MinValue;
        IntPtr lastGeminiMiniHwnd = IntPtr.Zero;
        int geminiSettleCount;
        DateTime geminiGraceUntilUtc = DateTime.MinValue;
        IntPtr lastGeminiGraceHwnd = IntPtr.Zero;
        Rect lastGeminiGraceWindow = Rect.Empty;
        Rect lastGeminiGraceChat = Rect.Empty;
        DateTime audioFirstSeenUtc = DateTime.MinValue;
        DateTime lastAudioActiveUtc = DateTime.MinValue;
        DateTime lastNowPlayingSeenUtc = DateTime.MinValue;
        string cachedNowPlayingTrack = "";
        bool musicPlayingState;
        Rect probedChatBox = Rect.Empty;
        string[] probedChatCandidates = new string[0];
        TaskbarSpan[] probedTaskbarSpansPx = new TaskbarSpan[0];
        DateTime lastTaskbarProbeUtc = DateTime.MinValue;
        int emptyTaskbarScanStreak;
        readonly object chatLock = new object();
        bool uiaStarted;

        AutomationElement cachedInputEl;
        AutomationElement cachedCardEl;
        AutomationElement cachedPaneRoot;
        IntPtr cachedInputHwnd = IntPtr.Zero;
        double cachedCardTopTrim;
        Rect lastComposerWinRect = Rect.Empty;
        Rect lastFastCardRect = Rect.Empty;
        DateTime lastCardResolveUtc = DateTime.MinValue;
        DateTime lastWinRectChangeUtc = DateTime.MinValue;
        DateTime lastVoiceProbeUtc = DateTime.MinValue;
        DateTime lastMicRegProbeUtc = DateTime.MinValue;
        bool cachedMicInUse;
        DateTime lastChatTitleProbeUtc = DateTime.MinValue;
        DateTime lastChromeQuotaProbeUtc = DateTime.MinValue;
        DateTime lastGeminiProbeUtc = DateTime.MinValue;
        IntPtr lastTitleProbeHwnd = IntPtr.Zero;
        string lastOuterWinTitle = "";
        int loopTick;
        DateTime lastKeystrokeAt = DateTime.MinValue;

        public void ClearCachedQuota()
        {
            lastObservedQuotaText = "";
            probedQuotaText = "";
            VisibleQuotaText = "";
            lastChatTitleProbeUtc = DateTime.MinValue;
            lastChromeQuotaProbeUtc = DateTime.MinValue;
            loopTick = 0;
        }

        public void Start()
        {
            if (uiaStarted) return;
            uiaStarted = true;
            new Thread(ProbeLoop)
            {
                IsBackground = true,
                Name = "AgyPet UIA Probe",
                Priority = ThreadPriority.BelowNormal
            }.Start();
            new Thread(AudioProbeLoop)
            {
                IsBackground = true,
                Name = "AgyPet Audio Probe",
                Priority = ThreadPriority.BelowNormal
            }.Start();
        }

        public static bool IsAntigravityProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            string n = StripExe(processName);
            return n.Equals("Antigravity", StringComparison.OrdinalIgnoreCase)
                || n.Equals("GoogleAntigravity", StringComparison.OrdinalIgnoreCase)
                || n.Equals("Google Antigravity", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Antigravity ", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Antigravity-", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsGeminiProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            string n = StripExe(processName);
            return n.Equals("Gemini", StringComparison.OrdinalIgnoreCase)
                || n.Equals("GoogleGemini", StringComparison.OrdinalIgnoreCase)
                || n.Equals("Google Gemini", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsCliProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            return StripExe(processName).Equals("agy", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsStartOrShellPopupProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            switch (StripExe(processName).ToLowerInvariant())
            {
                case "startmenuexperiencehost":
                case "searchhost":
                case "searchapp":
                case "shellexperiencehost":
                case "lockapp":
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsTerminalProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            switch (StripExe(processName).ToLowerInvariant())
            {
                case "windowsterminal":
                case "powershell":
                case "pwsh":
                case "cmd":
                case "conhost":
                case "openconsole":
                case "wezterm-gui":
                case "alacritty":
                case "mintty":
                case "hyper":
                case "tabby":
                case "warp":
                    return true;
                default:
                    return false;
            }
        }

        static string StripExe(string name)
        {
            string n = name.Trim();
            return n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n.Substring(0, n.Length - 4) : n;
        }

        void RefreshProcessSets()
        {
            var appPids = new HashSet<uint>();
            var gemPids = new HashSet<uint>();
            var agyPids = new HashSet<uint>();
            var termPids = new HashSet<uint>();
            var popupPids = new HashSet<uint>();
            var parentMap = new Dictionary<uint, uint>();

            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap != IntPtr.Zero && snap != INVALID_HANDLE_VALUE)
            {
                try
                {
                    var pe = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
                    if (Process32First(snap, ref pe))
                    {
                        do
                        {
                            uint pid = pe.th32ProcessID;
                            if (pid == 0 || pid == selfPid) continue;
                            parentMap[pid] = pe.th32ParentProcessID;
                            string exe = pe.szExeFile ?? "";
                            if (IsAntigravityProcessName(exe)) appPids.Add(pid);
                            else if (IsGeminiProcessName(exe)) gemPids.Add(pid);
                            else if (IsCliProcessName(exe)) agyPids.Add(pid);
                            else if (IsTerminalProcessName(exe)) termPids.Add(pid);
                            else if (IsStartOrShellPopupProcessName(exe)) popupPids.Add(pid);
                        }
                        while (Process32Next(snap, ref pe));
                    }
                }
                finally { CloseHandle(snap); }
            }

            var cliHosts = new HashSet<uint>();
            foreach (uint agyPid in agyPids)
            {
                uint cur = agyPid;
                for (int hop = 0; hop < 12; hop++)
                {
                    cliHosts.Add(cur);
                    uint parent;
                    if (!parentMap.TryGetValue(cur, out parent) || parent == 0 || parent == cur) break;
                    cur = parent;
                }
            }

            targetPids = appPids;
            geminiPids = gemPids;
            cliHostPids = cliHosts;
            terminalPids = termPids;
            shellPopupPids = popupPids;
            hasActiveCliProcess = agyPids.Count > 0;
            pidsRefreshed = DateTime.Now;
        }

        public void Poll()
        {
            if ((DateTime.Now - pidsRefreshed).TotalSeconds > 1.2)
                RefreshProcessSets();

            IntPtr visibleApp = IntPtr.Zero, minApp = IntPtr.Zero;
            IntPtr visibleGem = IntPtr.Zero, minGem = IntPtr.Zero;
            IntPtr visibleCli = IntPtr.Zero, minCli = IntPtr.Zero;
            IntPtr fg = GetForegroundWindow();
            uint fgPid = 0;
            if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid);
            bool popupOpen = fgPid != 0 && shellPopupPids.Contains(fgPid);
            IsStartOrShellPopupOpen = popupOpen;
            startOrShellPopupOpen = popupOpen;

            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;

                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == selfPid) return true;

                if (geminiPids.Contains(pid))
                {
                    RECT gr;
                    if (GetWindowRect(h, out gr) && (gr.Right - gr.Left) >= 240 && (gr.Bottom - gr.Top) >= 48 &&
                        gr.Left > -10000 && gr.Top > -10000 && !IsWindowCloaked(h))
                    {
                        if (IsIconic(h)) { if (minGem == IntPtr.Zero) minGem = h; }
                        else if (h == fg || visibleGem == IntPtr.Zero) visibleGem = h;
                    }
                    return true;
                }

                int len = GetWindowTextLength(h);
                if (len <= 0) return true;

                if (targetPids.Contains(pid))
                {
                    if (IsIconic(h))
                    {
                        if (minApp == IntPtr.Zero) minApp = h;
                    }
                    else
                    {
                        RECT ar;
                        if (GetWindowRect(h, out ar) && (ar.Right - ar.Left) >= 240 && (ar.Bottom - ar.Top) >= 48 &&
                            ar.Left > -10000 && ar.Top > -10000 && !IsWindowCloaked(h) &&
                            (h == fg || visibleApp == IntPtr.Zero))
                            visibleApp = h;
                    }
                    return true;
                }

                if (TrackCliWindows && hasActiveCliProcess)
                {
                    bool isCliHost = cliHostPids.Contains(pid);
                    bool isFgTerminalFallback = false;
                    if (!isCliHost && terminalPids.Contains(pid))
                    {
                        var sb = new StringBuilder(192);
                        GetWindowText(h, sb, sb.Capacity);
                        string t = sb.ToString();
                        if (h == fg || t.IndexOf("agy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            t.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0)
                            isFgTerminalFallback = true;
                    }
                    if (isCliHost || isFgTerminalFallback)
                    {
                        if (IsIconic(h)) { if (minCli == IntPtr.Zero) minCli = h; }
                        else if (h == fg || visibleCli == IntPtr.Zero) visibleCli = h;
                    }
                }
                return true;
            }, IntPtr.Zero);

            bool fgIsGem = visibleGem != IntPtr.Zero && (visibleGem == fg || (fgPid != 0 && geminiPids.Contains(fgPid) && !IsIconic(fg)));
            bool fgIsAgyApp = visibleApp != IntPtr.Zero && (visibleApp == fg || (fgPid != 0 && targetPids.Contains(fgPid) && !IsIconic(fg)));
            bool fgIsCli = visibleCli != IntPtr.Zero && (visibleCli == fg || (fgPid != 0 && (cliHostPids.Contains(fgPid) || (hasActiveCliProcess && terminalPids.Contains(fgPid)))));

            bool preferCli = !fgIsGem && visibleCli != IntPtr.Zero && (visibleCli == fg || (visibleApp == IntPtr.Zero && visibleGem == IntPtr.Zero));
            bool preferGem = fgIsGem || (!fgIsAgyApp && !fgIsCli && visibleApp == IntPtr.Zero && visibleCli == IntPtr.Zero && visibleGem != IntPtr.Zero);
            IntPtr visible = preferCli ? visibleCli : (preferGem ? visibleGem : visibleApp);
            IntPtr minimized = (visible != IntPtr.Zero) ? IntPtr.Zero : (minApp != IntPtr.Zero ? minApp : (minGem != IntPtr.Zero ? minGem : minCli));

            IsGeminiOpen = geminiPids.Count > 0 || visibleGem != IntPtr.Zero || minGem != IntPtr.Zero;
            IsOpen = visible != IntPtr.Zero || minimized != IntPtr.Zero || IsGeminiOpen;
            IsMinimized = IsOpen && visible == IntPtr.Zero;
            IsAppOpen = visibleApp != IntPtr.Zero || minApp != IntPtr.Zero || IsGeminiOpen;
            IsAppMinimized = (minApp != IntPtr.Zero && visibleApp == IntPtr.Zero) || (!IsGeminiInFront && minGem != IntPtr.Zero && visibleGem == IntPtr.Zero);
            HasActiveCli = hasActiveCliProcess;
            HasVisibleCli = visibleCli != IntPtr.Zero;
            IsCliMinimized = minCli != IntPtr.Zero && visibleCli == IntPtr.Zero;
            WindowHandle = visible != IntPtr.Zero ? visible : minimized;

            bool fgTransient = fg == IntPtr.Zero;
            bool fgIsSelf = fgPid == selfPid;
            bool fgIsApp = fgIsAgyApp || fgIsGem;

            bool wasCli = IsCliInFront;
            bool wasGem = IsGeminiInFront;
            bool wasTargetVisible = IsTargetVisible;
            bool fgInTarget = visible != IntPtr.Zero && (fgIsApp || fgIsCli || ((fgIsSelf || fgTransient) && IsInFront));

            // Keep sticky target preference when neither App nor CLI holds foreground (e.g. tray open or side-by-side app)
            IntPtr candidateTarget = visible;
            bool candidateIsCli = preferCli;
            bool candidateIsGem = preferGem;
            if (!fgInTarget && ((visibleApp != IntPtr.Zero ? 1 : 0) + (visibleCli != IntPtr.Zero ? 1 : 0) + (visibleGem != IntPtr.Zero ? 1 : 0)) >= 2)
            {
                if (wasCli && wasTargetVisible && visibleCli != IntPtr.Zero)
                {
                    candidateTarget = visibleCli;
                    candidateIsCli = true;
                    candidateIsGem = false;
                }
                else if (wasGem && wasTargetVisible && visibleGem != IntPtr.Zero)
                {
                    candidateTarget = visibleGem;
                    candidateIsCli = false;
                    candidateIsGem = true;
                }
                else if (visibleApp != IntPtr.Zero)
                {
                    candidateTarget = visibleApp;
                    candidateIsCli = false;
                    candidateIsGem = false;
                }
            }

            bool spotVisible = false;
            if (candidateTarget != IntPtr.Zero)
            {
                if (fgInTarget)
                {
                    spotVisible = true;
                }
                else
                {
                    RECT tr;
                    if (GetVisualWindowRect(candidateTarget, out tr) && tr.Right > tr.Left && tr.Bottom > tr.Top)
                    {
                        Rect targetBounds = new Rect(tr.Left, tr.Top, tr.Right - tr.Left, tr.Bottom - tr.Top);
                        if (candidateIsCli)
                        {
                            Rect cliSpot = ComputeCliSpotPx(targetBounds, CliPlacementMode);
                            spotVisible = IsSpotUncoveredInZOrder(candidateTarget, cliSpot);
                        }
                        else
                        {
                            Rect chatBoxSnapshot;
                            lock (chatLock) { chatBoxSnapshot = probedChatBox; }
                            Rect appSpot = !chatBoxSnapshot.IsEmpty
                                ? ComputeAppSpotPx(chatBoxSnapshot)
                                : new Rect(targetBounds.Left + targetBounds.Width * 0.35, targetBounds.Top + targetBounds.Height * 0.45, Math.Max(40, targetBounds.Width * 0.55), Math.Max(40, targetBounds.Height * 0.45));
                            spotVisible = IsSpotUncoveredInZOrder(candidateTarget, appSpot);
                        }
                    }
                }
            }

            // Anti-flash stabilization for Gemini mini-chat summons & transient Electron focus switches
            DateTime nowUtc = DateTime.UtcNow;
            if (candidateTarget != IntPtr.Zero && candidateIsGem)
            {
                RECT gr;
                if (GetWindowRect(candidateTarget, out gr))
                {
                    double gh = gr.Bottom - gr.Top;
                    if (gh < 280)
                    {
                        if (candidateTarget != lastGeminiMiniHwnd)
                        {
                            lastGeminiMiniHwnd = candidateTarget;
                            geminiSettleCount = 0;
                        }
                        geminiSettleCount++;
                    }
                    else
                    {
                        lastGeminiMiniHwnd = IntPtr.Zero;
                        geminiSettleCount = 2;
                    }
                }
            }
            else if (wasGem && candidateTarget == IntPtr.Zero && nowUtc < geminiGraceUntilUtc && lastGeminiGraceHwnd != IntPtr.Zero)
            {
                candidateTarget = lastGeminiGraceHwnd;
                candidateIsGem = true;
                spotVisible = true;
            }
            else if (!candidateIsGem)
            {
                lastGeminiMiniHwnd = IntPtr.Zero;
                geminiSettleCount = 0;
            }

            IsInFront = fgInTarget;
            IsTargetVisible = candidateTarget != IntPtr.Zero && (fgInTarget || spotVisible);
            IsCliInFront = IsTargetVisible && (fgInTarget ? (preferCli || fgIsCli || ((fgIsSelf || fgTransient) && wasCli)) : candidateIsCli);
            IsGeminiInFront = IsTargetVisible && !IsCliInFront && (candidateIsGem || ((fgIsSelf || fgTransient) && wasGem && candidateTarget == visibleGem));
            visible = candidateTarget;
            if (IsTargetVisible) WindowHandle = candidateTarget;

            bool targetFs, otherFs;
            Rect fsMon, targetMon;
            DetectFullscreenState(fg, visible, fgIsSelf, fgIsApp, fgIsCli, out targetFs, out otherFs, out fsMon, out targetMon);
            IsTargetFullscreen = targetFs;
            IsOtherAppFullscreen = otherFs;
            FullscreenMonitorBoundsPx = fsMon;
            TargetMonitorBoundsPx = targetMon;

            if (visible != IntPtr.Zero)
            {
                RECT r;
                if (GetWindowRect(visible, out r) && r.Right > r.Left && r.Bottom > r.Top)
                    WindowBoundsPx = new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);

                string rawTitle = RawWindowTitle(visible);
                var cands = new List<string>();
                if (IsGeminiInFront)
                {
                    if (!string.IsNullOrWhiteSpace(rawTitle) && !rawTitle.Equals("Gemini", StringComparison.OrdinalIgnoreCase))
                        AddUniqueCandidate(cands, rawTitle.Replace(" - Gemini", "").Trim());
                }
                else
                {
                    if (!IsCliInFront)
                    {
                        string[] uiaCands;
                        lock (chatLock) { uiaCands = probedChatCandidates; }
                        if (uiaCands != null)
                            foreach (var c in uiaCands)
                                AddUniqueCandidate(cands, c);
                    }
                    foreach (var wt in ParseWindowTitleCandidates(rawTitle))
                        AddUniqueCandidate(cands, wt);
                }

                ActiveChatCandidates = cands.ToArray();
                ActiveChatTitle = cands.Count > 0 ? cands[0] : (IsGeminiInFront ? "Google Gemini" : "");
            }
            else
            {
                WindowBoundsPx = Rect.Empty;
                ActiveChatCandidates = new string[0];
                ActiveChatTitle = "";
            }

            // UIA Electron composer probe runs while Antigravity or Gemini is focused OR uncovered on screen
            bool shouldProbeApp = IsTargetVisible && !IsCliInFront && visible != IntPtr.Zero;
            probeIsGemini = IsGeminiInFront;
            probeHwnd = shouldProbeApp ? visible : IntPtr.Zero;
            probeActive = shouldProbeApp;

            lock (chatLock)
            {
                Rect box = shouldProbeApp ? probedChatBox : Rect.Empty;
                if (IsGeminiInFront && !WindowBoundsPx.IsEmpty && WindowBoundsPx.Height < 280)
                {
                    if (box.IsEmpty && geminiSettleCount >= 2)
                        box = new Rect(WindowBoundsPx.Left + 8, WindowBoundsPx.Top + 6, Math.Max(120, WindowBoundsPx.Width - 16), Math.Max(32, WindowBoundsPx.Height - 12));
                    if (!box.IsEmpty)
                    {
                        lastGeminiGraceHwnd = visible;
                        lastGeminiGraceWindow = WindowBoundsPx;
                        lastGeminiGraceChat = box;
                        geminiGraceUntilUtc = nowUtc.AddMilliseconds(280);
                    }
                    else if (!lastGeminiGraceChat.IsEmpty && nowUtc < geminiGraceUntilUtc)
                    {
                        box = lastGeminiGraceChat;
                    }
                }
                else if (IsGeminiInFront)
                {
                    lastGeminiGraceHwnd = visible;
                    lastGeminiGraceWindow = WindowBoundsPx;
                    lastGeminiGraceChat = box;
                    geminiGraceUntilUtc = nowUtc.AddMilliseconds(240);
                }
                ChatBoxBoundsPx = box;
            }

            // Detect live user typing strictly while App chatbox OR active CLI terminal is focused
            bool typingSurfaceActive = IsInFront && (IsCliInFront ? !WindowBoundsPx.IsEmpty : !ChatBoxBoundsPx.IsEmpty);
            if (typingSurfaceActive && AnyTypingKeyPressed())
                lastKeystrokeAt = DateTime.UtcNow;

            IsUserTyping = typingSurfaceActive && (DateTime.UtcNow - lastKeystrokeAt).TotalSeconds < 1.6;
            InVoiceMode = IsInFront && !IsCliInFront && probedVoice;
            InDictation = IsInFront && !IsCliInFront && !probedVoice && probedDictation;
            VoiceAgentSpeaking = InVoiceMode && probedAgentSpeaking;
            IsGeminiBusy = IsGeminiInFront && probedGeminiBusy;
            if (IsGeminiInFront)
            {
                if (probedGeminiBusy)
                {
                    GeminiMood = probedGeminiMood;
                    GeminiActionLabel = probedGeminiAction;
                }
                else if (nowUtc < geminiDoneUntilUtc)
                {
                    GeminiMood = MascotMood.Done;
                    GeminiActionLabel = "Finished responding";
                }
                else
                {
                    GeminiMood = MascotMood.Idle;
                    GeminiActionLabel = "At rest · Gemini ready";
                }
            }
            else
            {
                GeminiMood = MascotMood.Idle;
                GeminiActionLabel = "";
            }
            IsMusicPlaying = TrackMusicAudio && !InVoiceMode && probedMusicPlaying;
            NowPlayingTrack = IsMusicPlaying ? (probedNowPlaying ?? "") : "";
            if (shouldProbeApp && !IsGeminiInFront)
                lastObservedQuotaText = probedQuotaText ?? "";
            else if (!IsOpen && !IsAppOpen && !HasActiveCli)
                lastObservedQuotaText = "";
            VisibleQuotaText = (shouldProbeApp && !IsGeminiInFront)
                ? (probedQuotaText ?? "")
                : (((IsOpen || IsAppOpen || HasActiveCli) && !IsGeminiInFront) ? lastObservedQuotaText : "");
        }

        internal static bool UpdateMusicPlaybackState(
            float peak,
            bool inVoiceMode,
            DateTime nowUtc,
            ref DateTime audioFirstSeenUtc,
            ref DateTime lastAudioActiveUtc,
            ref bool wasPlaying)
        {
            return MascotCore.UpdateMusicPlaybackState(
                peak, inVoiceMode, nowUtc, ref audioFirstSeenUtc, ref lastAudioActiveUtc, ref wasPlaying);
        }

        // Checks whether a typing key is currently down without installing any global keyboard hook.
        static bool AnyTypingKeyPressed()
        {
            // Ignore shortcut chords (Ctrl / Alt / Win held) and read key-down strictly without clearing transition bit 0x0001
            if ((GetAsyncKeyState(0x11) & 0x8000) != 0 || (GetAsyncKeyState(0x12) & 0x8000) != 0 ||
                (GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0)
                return false;

            for (int vk = 0x41; vk <= 0x5A; vk++)
                if ((GetAsyncKeyState(vk) & 0x8000) != 0) return true;
            for (int vk = 0x30; vk <= 0x39; vk++)
                if ((GetAsyncKeyState(vk) & 0x8000) != 0) return true;
            if ((GetAsyncKeyState(0x20) & 0x8000) != 0 || (GetAsyncKeyState(0x08) & 0x8000) != 0)
                return true;
            return false;
        }

        public static string[] ParseWindowTitleCandidates(string full)
        {
            if (string.IsNullOrWhiteSpace(full)) return new string[0];
            string s = full.Trim();
            const string suffix = " - Antigravity";
            if (s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - suffix.Length).Trim();
            else if (s.Equals("Antigravity", StringComparison.OrdinalIgnoreCase))
                return new string[0];

            var list = new List<string>();
            string[] parts = s.Split(new[] { " - ", " — ", " | " }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawPart in parts)
            {
                string part = rawPart.Trim();
                if (part.Length == 0 ||
                    part.Equals("Antigravity", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("Antigravity IDE", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("Visual Studio Code", StringComparison.OrdinalIgnoreCase))
                    continue;
                AddUniqueCandidate(list, part);
            }
            return list.ToArray();
        }

        public static string ParseWindowTitle(string full)
        {
            string[] cands = ParseWindowTitleCandidates(full);
            return cands.Length > 0 ? cands[0] : null;
        }

        static string RawWindowTitle(IntPtr hwnd)
        {
            try
            {
                var sb = new StringBuilder(512);
                return GetWindowText(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : null;
            }
            catch { return null; }
        }

        static void AddUniqueCandidate(List<string> list, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            string clean = value.Trim();
            if (clean.Length < 2) return;
            foreach (string existing in list)
                if (string.Equals(existing, clean, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(clean);
        }

        void ProbeLoop()
        {
            var inputCond = new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));

            var voiceCond = new OrCondition(
                new PropertyCondition(AutomationElement.NameProperty, MicOnButton),
                new PropertyCondition(AutomationElement.NameProperty, MicOffButton),
                new PropertyCondition(AutomationElement.NameProperty, "End Voice mode"),
                new PropertyCondition(AutomationElement.NameProperty, "End Live chat"));

            var dictationCond = new OrCondition(
                new PropertyCondition(AutomationElement.NameProperty, "Stop dictation"),
                new PropertyCondition(AutomationElement.NameProperty, "Stop recording"),
                new PropertyCondition(AutomationElement.NameProperty, "Dictating"));

            var voiceOrDictationCond = new OrCondition(voiceCond, dictationCond);

            var taskbarItemCond = new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.SplitButton));

            while (true)
            {
                bool activeHighRate = false;
                try
                {
                    DateTime nowUtc = DateTime.UtcNow;
                    IntPtr h = probeHwnd;
                    bool isGem = probeIsGemini;
                    if (probeActive && h != IntPtr.Zero)
                    {
                        Rect found = FindComposerCardRect(h, inputCond, isGem, nowUtc);
                        lock (chatLock) { probedChatBox = found; }
                        activeHighRate = IsUserTyping || (nowUtc - lastWinRectChangeUtc).TotalMilliseconds < 1500;

                        // Voice & dictation: fast registry check first; run combined single UIA scan only when mic is live,
                        // voice/dictation is active, or on a 3s background cadence for muted voice state.
                        if ((nowUtc - lastMicRegProbeUtc).TotalMilliseconds >= 600)
                        {
                            lastMicRegProbeUtc = nowUtc;
                            cachedMicInUse = MicInUseByAntigravity();
                        }
                        int voiceIntervalMs = (cachedMicInUse || probedVoice || probedDictation) ? 600 : 3000;
                        if ((nowUtc - lastVoiceProbeUtc).TotalMilliseconds >= voiceIntervalMs)
                        {
                            lastVoiceProbeUtc = nowUtc;
                            ProbeVoiceAndDictation(h, voiceOrDictationCond, cachedMicInUse);
                        }

                        if (isGem)
                        {
                            int gemIntervalMs = wasGeminiStreaming ? 450 : 900;
                            if ((nowUtc - lastGeminiProbeUtc).TotalMilliseconds >= gemIntervalMs)
                            {
                                lastGeminiProbeUtc = nowUtc;
                                ProbeGeminiActivity(h);
                            }
                            probedQuotaText = "";
                            lock (chatLock) { probedChatCandidates = new string[0]; }
                        }
                        else
                        {
                            probedGeminiBusy = false;
                            wasGeminiStreaming = false;
                            string outerTitle = RawWindowTitle(h) ?? "";
                            bool titleChanged = h != lastTitleProbeHwnd || !string.Equals(outerTitle, lastOuterWinTitle, StringComparison.Ordinal);
                            if (titleChanged || (nowUtc - lastChatTitleProbeUtc).TotalMilliseconds >= 2000)
                            {
                                lastTitleProbeHwnd = h;
                                lastOuterWinTitle = outerTitle;
                                lastChatTitleProbeUtc = nowUtc;
                                bool allowChromeQuota = titleChanged || (nowUtc - lastChromeQuotaProbeUtc).TotalMilliseconds >= 5000;
                                if (allowChromeQuota) lastChromeQuotaProbeUtc = nowUtc;
                                string quotaMsg;
                                string[] chatCands = ProbeChatTitleCandidates(h, found, cachedInputEl, allowChromeQuota, out quotaMsg);
                                lock (chatLock) { probedChatCandidates = chatCands; }
                                if (allowChromeQuota || !string.IsNullOrEmpty(quotaMsg))
                                    probedQuotaText = quotaMsg ?? "";
                            }
                        }
                        loopTick++;
                    }
                    else
                    {
                        cachedInputEl = null;
                        cachedCardEl = null;
                        cachedPaneRoot = null;
                        cachedInputHwnd = IntPtr.Zero;
                        lastComposerWinRect = Rect.Empty;
                        lastTitleProbeHwnd = IntPtr.Zero;
                        lastOuterWinTitle = "";
                        probedVoice = false;
                        probedDictation = false;
                        probedAgentSpeaking = false;
                        probedGeminiBusy = false;
                        wasGeminiStreaming = false;
                        probedQuotaText = "";
                        lock (chatLock) { probedChatCandidates = new string[0]; }
                    }

                    if (TrackTaskbarItems && !startOrShellPopupOpen && (DateTime.UtcNow - lastTaskbarProbeUtc).TotalMilliseconds >= 1500)
                    {
                        lastTaskbarProbeUtc = DateTime.UtcNow;
                        TaskbarSpan[] spans = ScanTaskbarOccupiedSpansPx(taskbarItemCond);
                        ApplyProbedTaskbarSpans(spans);
                    }

                }
                catch
                {
                    cachedInputEl = null;
                    cachedCardEl = null;
                    cachedPaneRoot = null;
                }
                int sleepMs = probeActive
                    ? (activeHighRate ? 140 : 250)
                    : (TrackTaskbarItems ? 450 : 800);
                Thread.Sleep(sleepMs);
            }
        }

        // Dedicated WASAPI polling loop isolated from UIA stalls/exceptions so continuous playback never drops headphones
        void AudioProbeLoop()
        {
            DateTime lastFullSessionScanUtc = DateTime.MinValue;
            while (true)
            {
                try
                {
                    if (TrackMusicAudio)
                    {
                        DateTime nowAudio = DateTime.UtcNow;
                        bool forceSessionFallback = (nowAudio - lastFullSessionScanUtc).TotalMilliseconds >= 1500;
                        if (forceSessionFallback) lastFullSessionScanUtc = nowAudio;
                        string track;
                        float peak = AudioMeter.GetSystemAudioState(selfPid, targetPids, forceSessionFallback, out track);
                        probedMusicPlaying = UpdateMusicPlaybackState(
                            peak,
                            probedVoice,
                            nowAudio,
                            ref audioFirstSeenUtc,
                            ref lastAudioActiveUtc,
                            ref musicPlayingState);
                        probedNowPlaying = MascotCore.ResolveStableNowPlayingTrack(
                            probedMusicPlaying,
                            track,
                            nowAudio,
                            ref cachedNowPlayingTrack,
                            ref lastNowPlayingSeenUtc);
                    }
                    else
                    {
                        audioFirstSeenUtc = DateTime.MinValue;
                        lastAudioActiveUtc = DateTime.MinValue;
                        lastNowPlayingSeenUtc = DateTime.MinValue;
                        cachedNowPlayingTrack = "";
                        musicPlayingState = false;
                        probedMusicPlaying = false;
                        probedNowPlaying = "";
                        AudioMeter.ResetCachedEnumerator();
                    }
                }
                catch
                {
                    AudioMeter.ResetCachedEnumerator();
                    // Transient COM/device glitches wait out the hold window instead of terminating the loop
                }
                Thread.Sleep(TrackMusicAudio ? 300 : 600);
            }
        }

        public TaskbarSpan[] GetTaskbarOccupiedSpansDip(double dpiX)
        {
            double scale = dpiX > 0.1 ? dpiX : 1.0;
            TaskbarSpan[] px;
            lock (chatLock) { px = probedTaskbarSpansPx; }
            if (px == null || px.Length == 0) return new TaskbarSpan[0];
            var result = new TaskbarSpan[px.Length];
            for (int i = 0; i < px.Length; i++)
                result[i] = new TaskbarSpan(px[i].Start / scale, px[i].End / scale);
            return result;
        }

        void ApplyProbedTaskbarSpans(TaskbarSpan[] spans)
        {
            if (spans == null) return;
            lock (chatLock)
            {
                if (spans.Length == 0 && probedTaskbarSpansPx != null && probedTaskbarSpansPx.Length > 0)
                {
                    emptyTaskbarScanStreak++;
                    if (emptyTaskbarScanStreak < 4) return;
                }
                emptyTaskbarScanStreak = 0;
                probedTaskbarSpansPx = spans;
            }
        }

        public void RefreshTaskbarSpansNow()
        {
            lastTaskbarProbeUtc = DateTime.MinValue;
            lock (chatLock)
            {
                if (probedTaskbarSpansPx != null && probedTaskbarSpansPx.Length > 0) return;
            }
            try
            {
                var taskbarItemCond = new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.SplitButton));
                lastTaskbarProbeUtc = DateTime.UtcNow;
                ApplyProbedTaskbarSpans(ScanTaskbarOccupiedSpansPx(taskbarItemCond));
            }
            catch { }
        }

        static TaskbarSpan[] ScanTaskbarOccupiedSpansPx(System.Windows.Automation.Condition itemCond)
        {
            var list = new List<TaskbarSpan>();
            try
            {
                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray == IntPtr.Zero) return new TaskbarSpan[0];

                RECT trayRect;
                if (!GetWindowRect(tray, out trayRect)) return new TaskbarSpan[0];
                double barW = trayRect.Right - trayRect.Left;
                if (barW < 80) return new TaskbarSpan[0];

                // 1. UIA controls inside Shell_TrayWnd (Widgets, Start, Search, Apps, Tray Icons, Clock, ShowDesktop)
                try
                {
                    var root = AutomationElement.FromHandle(tray);
                    if (root != null)
                    {
                        var cr = new CacheRequest();
                        cr.Add(AutomationElement.IsOffscreenProperty);
                        cr.Add(AutomationElement.BoundingRectangleProperty);
                        cr.TreeScope = TreeScope.Element;
                        AutomationElementCollection els;
                        using (cr.Activate())
                        {
                            els = root.FindAll(TreeScope.Descendants, itemCond);
                        }
                        for (int i = 0; i < els.Count; i++)
                        {
                            try
                            {
                                var cur = els[i].Cached;
                                if (cur.IsOffscreen) continue;
                                Rect r = cur.BoundingRectangle;
                                if (r.IsEmpty || double.IsNaN(r.Left) || double.IsNaN(r.Right) ||
                                    double.IsInfinity(r.Left) || double.IsInfinity(r.Right)) continue;
                                if (r.Height < 6) continue;
                                if (r.Bottom < trayRect.Top - 8 || r.Top > trayRect.Bottom + 8) continue;
                                if (r.Right <= trayRect.Left || r.Left >= trayRect.Right) continue;
                                double cl = Math.Max(trayRect.Left, r.Left);
                                double crx = Math.Min(trayRect.Right, r.Right);
                                double cw = crx - cl;
                                if (cw < 6 || cw > barW * 0.42) continue; // skip zero-width & full-bar wrapper panels
                                list.Add(new TaskbarSpan(cl, crx));
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                // 2. Classic Win32 child HWNDs (TrayNotifyWnd, TrayClockWClass, Start, ShowDesktop)
                try
                {
                    EnumChildWindows(tray, (ch, l) =>
                    {
                        if (!IsWindowVisible(ch)) return true;
                        var sb = new StringBuilder(64);
                        GetClassName(ch, sb, sb.Capacity);
                        string cls = sb.ToString();
                        bool want = cls.IndexOf("TrayNotifyWnd", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    cls.IndexOf("TrayClock", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    cls.IndexOf("TrayShowDesktop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    cls.Equals("Start", StringComparison.OrdinalIgnoreCase);
                        if (!want) return true;

                        RECT cr;
                        if (GetWindowRect(ch, out cr) && cr.Bottom >= trayRect.Top - 8 && cr.Top <= trayRect.Bottom + 8 &&
                            cr.Right > trayRect.Left && cr.Left < trayRect.Right)
                        {
                            double cl = Math.Max(trayRect.Left, cr.Left);
                            double crr = Math.Min(trayRect.Right, cr.Right);
                            double w = crr - cl;
                            if (w >= 6 && w <= barW * 0.42)
                                list.Add(new TaskbarSpan(cl, crr));
                        }
                        return true;
                    }, IntPtr.Zero);
                }
                catch { }
            }
            catch { }
            return list.ToArray();
        }

        void ProbeVoiceAndDictation(IntPtr hwnd, System.Windows.Automation.Condition voiceOrDictationCond, bool micInUse)
        {
            bool voice = false, muted = false, dictation = false, agentSpeaking = false;
            try
            {
                var win = AutomationElement.FromHandle(hwnd);
                if (win != null)
                {
                    var cr = new CacheRequest();
                    cr.Add(AutomationElement.NameProperty);
                    cr.TreeScope = TreeScope.Element;
                    AutomationElement matchEl;
                    using (cr.Activate())
                    {
                        matchEl = win.FindFirst(TreeScope.Descendants, voiceOrDictationCond);
                    }
                    if (matchEl != null)
                    {
                        string name = matchEl.Cached.Name ?? "";
                        if (string.Equals(name, MicOnButton, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(name, MicOffButton, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(name, "End Voice mode", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(name, "End Live chat", StringComparison.OrdinalIgnoreCase))
                        {
                            voice = true;
                            muted = string.Equals(name, MicOffButton, StringComparison.OrdinalIgnoreCase);
                        }
                        else
                        {
                            dictation = true;
                        }
                    }
                }

                if (!voice && !dictation && micInUse)
                    dictation = true;

                if (voice)
                {
                    // Check live audio output peak: when Antigravity is playing voice audio, mascot speaks;
                    // otherwise when mic is unmuted, user is speaking so mascot listens!
                    float peak = AudioMeter.GetSystemOutputPeak();
                    agentSpeaking = peak > 0.015f || muted;
                }
            }
            catch { }

            probedVoice = voice;
            probedDictation = dictation;
            probedAgentSpeaking = agentSpeaking;
        }

        // Finds the active chat pane container enclosing the focused composer input so header scanning
        // inspects the active chat column cleanly without stopping at unrelated explorer/editor nodes.
        static AutomationElement ResolveChatPaneRoot(AutomationElement inputEl, Rect chatBox, Rect winRect)
        {
            if (inputEl == null || chatBox.IsEmpty) return null;
            var walker = TreeWalker.RawViewWalker;
            AutomationElement cur = inputEl;
            AutomationElement best = null;

            for (int depth = 0; depth < 14 && cur != null; depth++)
            {
                AutomationElement parent;
                try { parent = walker.GetParent(cur); }
                catch { break; }
                if (parent == null) break;

                Rect pr;
                try { pr = parent.Current.BoundingRectangle; }
                catch { break; }

                if (pr.IsEmpty)
                {
                    cur = parent;
                    continue;
                }
                if (pr.Width > Math.Max(chatBox.Width + 220.0, winRect.Width * 0.85))
                    break;

                if (pr.Top <= chatBox.Top - 100.0 && pr.Height >= Math.Max(220.0, chatBox.Height + 110.0))
                    best = parent;

                cur = parent;
            }
            return best;
        }

        // Reads selected conversation items and top-of-pane header labels inside the active Antigravity window
        // so switching chats updates reactions per chat even when the outer window title stays generic.
        string[] ProbeChatTitleCandidates(IntPtr hwnd, Rect chatBox, AutomationElement inputEl, bool allowChromeQuotaScan, out string quotaBannerText)
        {
            var found = new List<string>();
            quotaBannerText = "";
            try
            {
                RECT wr;
                if (!GetWindowRect(hwnd, out wr)) return new string[0];
                var winRect = new Rect(wr.Left, wr.Top, wr.Right - wr.Left, wr.Bottom - wr.Top);
                var win = AutomationElement.FromHandle(hwnd);
                if (win == null) return new string[0];

                if (!chatBox.IsEmpty)
                {
                    AutomationElement paneRoot = cachedPaneRoot;
                    Rect paneRect = winRect;
                    if (paneRoot != null)
                    {
                        try
                        {
                            Rect pr = paneRoot.Current.BoundingRectangle;
                            if (pr.IsEmpty || pr.Bottom < chatBox.Top) paneRoot = null;
                            else paneRect = pr;
                        }
                        catch { paneRoot = null; }
                    }
                    if (paneRoot == null)
                    {
                        paneRoot = ResolveChatPaneRoot(inputEl, chatBox, winRect);
                        cachedPaneRoot = paneRoot;
                        if (paneRoot != null)
                        {
                            try
                            {
                                Rect pr = paneRoot.Current.BoundingRectangle;
                                if (!pr.IsEmpty) paneRect = pr;
                            }
                            catch { }
                        }
                    }
                    AutomationElement scanRoot = paneRoot ?? win;

                    var hdrCond = new OrCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.StatusBar),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink));
                    var hdrCache = new CacheRequest();
                    hdrCache.Add(AutomationElement.IsOffscreenProperty);
                    hdrCache.Add(AutomationElement.NameProperty);
                    hdrCache.Add(AutomationElement.BoundingRectangleProperty);
                    hdrCache.TreeScope = TreeScope.Element;
                    AutomationElementCollection hdrEls;
                    using (hdrCache.Activate())
                    {
                        hdrEls = scanRoot.FindAll(TreeScope.Descendants, hdrCond);
                    }
                    double minLeft = Math.Max(winRect.Left, chatBox.Left - 80.0);
                    double maxRight = Math.Min(winRect.Right, chatBox.Right + 80.0);
                    double paneTop = Math.Max(winRect.Top + 24.0, paneRect.Top);
                    double maxBottom = Math.Min(chatBox.Top - 16.0, paneTop + 160.0);
                    int visitedVisible = 0;

                    foreach (AutomationElement el in hdrEls)
                    {
                        try
                        {
                            var cur = el.Cached;
                            if (cur.IsOffscreen) continue;
                            string text = (cur.Name ?? "").Trim();
                            if (string.IsNullOrWhiteSpace(text)) continue;
                            if (visitedVisible++ > 220) break;
                            Rect r = cur.BoundingRectangle;
                            if (r.IsEmpty) continue;
                            if (r.Height <= 85.0 &&
                                r.Top >= chatBox.Top - 95.0 && r.Bottom <= chatBox.Bottom + 16.0 &&
                                r.Left >= chatBox.Left - 16.0 && r.Right <= chatBox.Right + 16.0)
                            {
                                string candidate = TryMatchQuotaText(text);
                                if (!string.IsNullOrEmpty(candidate))
                                {
                                    bool cEx, cLow, prevEx, prevLow;
                                    QuotaLimitScope cs, ps;
                                    string cr, pr;
                                    MascotCore.ParseQuotaSignal(candidate, out cEx, out cLow, out cs, out cr);
                                    MascotCore.ParseQuotaSignal(quotaBannerText, out prevEx, out prevLow, out ps, out pr);
                                    if (string.IsNullOrEmpty(quotaBannerText) || (cEx && !prevEx))
                                        quotaBannerText = candidate;
                                }
                            }
                            if (r.Height > 44 || r.Width < 24) continue;
                            if (r.Top < paneTop || r.Bottom > maxBottom) continue;
                            if (r.Left < minLeft || r.Right > maxRight) continue;
                            if (!IsIgnoredChatLabel(text))
                                AddUniqueCandidate(found, text);
                        }
                        catch { }
                    }
                }

                // Fallback window-wide quota scan strictly limited to bottom status bar (throttled to every 5s)
                if (allowChromeQuotaScan && string.IsNullOrEmpty(quotaBannerText))
                {
                    quotaBannerText = ProbeWindowChromeQuotaText(win, winRect);
                }

                // Filter to ONLY selected items server-side in UIA (returns 1-3 items instead of 300+ unselected items!)
                var selCond = new AndCondition(
                    new PropertyCondition(AutomationElement.IsSelectionItemPatternAvailableProperty, true),
                    new PropertyCondition(SelectionItemPattern.IsSelectedProperty, true));
                var selCache = new CacheRequest();
                selCache.Add(AutomationElement.IsOffscreenProperty);
                selCache.Add(AutomationElement.NameProperty);
                selCache.TreeScope = TreeScope.Element;
                AutomationElementCollection selEls;
                using (selCache.Activate())
                {
                    selEls = win.FindAll(TreeScope.Descendants, selCond);
                }
                int selVisited = 0;
                foreach (AutomationElement el in selEls)
                {
                    try
                    {
                        var cur = el.Cached;
                        if (cur.IsOffscreen) continue;
                        if (selVisited++ > 40) break;
                        string name = (cur.Name ?? "").Trim();
                        if (!IsIgnoredChatLabel(name))
                            AddUniqueCandidate(found, name);
                    }
                    catch { }
                }
            }
            catch { }
            return found.ToArray();
        }

        internal static string TryMatchQuotaText(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 140) return "";
            // Reject code snippets, test assertions, or markdown logs rendered inside the chat stream
            if (text.IndexOf('`') >= 0 || text.IndexOf('=') >= 0 || text.IndexOf('{') >= 0 ||
                text.IndexOf("PASS ", StringComparison.Ordinal) >= 0 ||
                text.IndexOf("FAIL ", StringComparison.Ordinal) >= 0 ||
                text.IndexOf("QuotaExhausted", StringComparison.Ordinal) >= 0 ||
                text.IndexOf("LowUsage", StringComparison.Ordinal) >= 0 ||
                text.IndexOf("ParseQuotaSignal", StringComparison.Ordinal) >= 0)
                return "";
            bool ex, low;
            QuotaLimitScope scope;
            string reset;
            return MascotCore.ParseQuotaSignal(text, out ex, out low, out scope, out reset) ? text : "";
        }

        static string ProbeWindowChromeQuotaText(AutomationElement win, Rect winRect)
        {
            if (win == null || winRect.IsEmpty) return "";
            try
            {
                var cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.StatusBar);
                var barCache = new CacheRequest();
                barCache.Add(AutomationElement.IsOffscreenProperty);
                barCache.Add(AutomationElement.BoundingRectangleProperty);
                barCache.Add(AutomationElement.NameProperty);
                barCache.TreeScope = TreeScope.Element;
                AutomationElementCollection bars;
                using (barCache.Activate())
                {
                    bars = win.FindAll(TreeScope.Descendants, cond);
                }
                int barVisited = 0;
                foreach (AutomationElement bar in bars)
                {
                    if (barVisited++ > 8) break;
                    try
                    {
                        var curBar = bar.Cached;
                        if (curBar.IsOffscreen || curBar.BoundingRectangle.Top < winRect.Bottom - 40.0) continue;
                        string match = TryMatchQuotaText((curBar.Name ?? "").Trim());
                        if (!string.IsNullOrEmpty(match)) return match;
                        var itemCache = new CacheRequest();
                        itemCache.Add(AutomationElement.IsOffscreenProperty);
                        itemCache.Add(AutomationElement.NameProperty);
                        itemCache.Add(AutomationElement.HelpTextProperty);
                        itemCache.TreeScope = TreeScope.Element;
                        AutomationElementCollection items;
                        using (itemCache.Activate())
                        {
                            items = bar.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                        }
                        int itemVisited = 0;
                        foreach (AutomationElement it in items)
                        {
                            if (itemVisited++ > 60) break;
                            try
                            {
                                var cur = it.Cached;
                                if (cur.IsOffscreen) continue;
                                match = TryMatchQuotaText((cur.Name ?? "").Trim());
                                if (!string.IsNullOrEmpty(match)) return match;
                                match = TryMatchQuotaText((cur.HelpText ?? "").Trim());
                                if (!string.IsNullOrEmpty(match)) return match;
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return "";
        }

        static bool IsIgnoredChatLabel(string s)
        {
            if (string.IsNullOrWhiteSpace(s) || s.Length < 2 || s.Length > 120) return true;
            switch (s.ToLowerInvariant())
            {
                case "antigravity":
                case "antigravity ide":
                case "minimize":
                case "maximize":
                case "restore":
                case "close":
                case "file":
                case "edit":
                case "selection":
                case "view":
                case "go":
                case "run":
                case "terminal":
                case "help":
                case "settings":
                case "inbox":
                case "planning":
                case "fast":
                case "ask":
                case "send":
                    return true;
                default:
                    return false;
            }
        }

        static bool MicInUseByAntigravity()
        {
            try
            {
                using (var store = Registry.CurrentUser.OpenSubKey(MicStore))
                {
                    if (store == null) return false;
                    foreach (var name in store.GetSubKeyNames())
                        if (name.StartsWith("Antigravity_", StringComparison.OrdinalIgnoreCase) && IsMicKeyActive(store, name)) return true;

                    using (var unpackaged = store.OpenSubKey("NonPackaged"))
                        if (unpackaged != null)
                            foreach (var name in unpackaged.GetSubKeyNames())
                                if (name.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0 && IsMicKeyActive(unpackaged, name)) return true;
                }
            }
            catch { }
            return false;
        }

        static bool IsMicKeyActive(RegistryKey parent, string name)
        {
            using (var key = parent.OpenSubKey(name))
            {
                if (key == null) return false;
                object start = key.GetValue("LastUsedTimeStart"), stop = key.GetValue("LastUsedTimeStop");
                return start != null && stop != null && Convert.ToInt64(start) != 0 && Convert.ToInt64(stop) == 0;
            }
        }

        Rect FindComposerCardRect(IntPtr hwnd, System.Windows.Automation.Condition inputCond, bool isGemini, DateTime nowUtc)
        {
            RECT wr;
            if (!GetWindowRect(hwnd, out wr)) return Rect.Empty;
            double winW = wr.Right - wr.Left;
            double winH = wr.Bottom - wr.Top;
            if (isGemini)
            {
                if (winW < 240 || winH < 48) return Rect.Empty;
            }
            else if (winW < 200 || winH < 200)
            {
                return Rect.Empty;
            }

            var winRect = new Rect(wr.Left, wr.Top, winW, winH);
            bool hwndChanged = cachedInputHwnd != hwnd;
            bool winChanged = lastComposerWinRect.IsEmpty ||
                Math.Abs(winRect.Left - lastComposerWinRect.Left) > 1.0 ||
                Math.Abs(winRect.Top - lastComposerWinRect.Top) > 1.0 ||
                Math.Abs(winRect.Width - lastComposerWinRect.Width) > 1.0 ||
                Math.Abs(winRect.Height - lastComposerWinRect.Height) > 1.0;
            bool winResized = lastComposerWinRect.IsEmpty ||
                Math.Abs(winRect.Width - lastComposerWinRect.Width) > 1.0 ||
                Math.Abs(winRect.Height - lastComposerWinRect.Height) > 1.0;
            if (winChanged)
            {
                lastComposerWinRect = winRect;
                lastWinRectChangeUtc = nowUtc;
            }
            if (hwndChanged)
            {
                cachedInputEl = null;
                cachedCardEl = null;
                cachedPaneRoot = null;
                cachedCardTopTrim = 0;
                lastFastCardRect = Rect.Empty;
            }

            // Fast path: when cachedCardEl is valid and window wasn't resized, 1 single UIA BoundingRectangle read
            // replaces 30-50 TreeWalker parent/child IPC calls!
            if (!hwndChanged && !winResized && cachedCardEl != null && cachedInputEl != null &&
                (nowUtc - lastCardResolveUtc).TotalSeconds < 4.0)
            {
                try
                {
                    Rect rawCard = cachedCardEl.Current.BoundingRectangle;
                    if (!rawCard.IsEmpty && rawCard.Width >= 100 && rawCard.Height >= 20 &&
                        rawCard.Left >= winRect.Left - 12 && rawCard.Right <= winRect.Right + 12 &&
                        rawCard.Top >= winRect.Top && rawCard.Bottom <= winRect.Bottom + 12)
                    {
                        double trimmedTop = rawCard.Top + cachedCardTopTrim;
                        double clampedLeft = Math.Max(winRect.Left + 8, rawCard.Left);
                        double clampedTop = Math.Max(winRect.Top + 36, trimmedTop);
                        lastFastCardRect = new Rect(
                            clampedLeft,
                            clampedTop,
                            Math.Min(winRect.Right - 8 - clampedLeft, rawCard.Width),
                            Math.Max(20, rawCard.Bottom - clampedTop));
                        return lastFastCardRect;
                    }
                    cachedCardEl = null;
                }
                catch
                {
                    cachedCardEl = null;
                    cachedInputEl = null;
                    cachedPaneRoot = null;
                }
            }

            AutomationElement inputEl = null;
            if (cachedInputEl != null && cachedInputHwnd == hwnd)
            {
                try
                {
                    var cur = cachedInputEl.Current;
                    if (!cur.IsOffscreen && cur.IsEnabled && !cur.BoundingRectangle.IsEmpty)
                        inputEl = cachedInputEl;
                    else
                    {
                        cachedInputEl = null;
                        cachedCardEl = null;
                        cachedPaneRoot = null;
                    }
                }
                catch
                {
                    cachedInputEl = null;
                    cachedCardEl = null;
                    cachedPaneRoot = null;
                }
            }

            if (inputEl == null)
            {
                var win = AutomationElement.FromHandle(hwnd);
                if (win == null) return Rect.Empty;
                inputEl = FindChatInputElement(win, winRect, inputCond, isGemini);
                cachedInputEl = inputEl;
                cachedInputHwnd = hwnd;
                cachedCardEl = null;
                cachedPaneRoot = null;
            }

            if (inputEl == null) return Rect.Empty;

            Rect inputRect;
            try { inputRect = inputEl.Current.BoundingRectangle; }
            catch { cachedInputEl = null; cachedCardEl = null; cachedPaneRoot = null; return Rect.Empty; }
            if (inputRect.IsEmpty) return Rect.Empty;

            if (isGemini && winH < 280)
                return winRect;

            AutomationElement resolvedCard;
            double topTrim;
            Rect result = ResolveOuterComposerCard(inputEl, inputRect, winRect, out resolvedCard, out topTrim);
            cachedCardEl = resolvedCard;
            cachedCardTopTrim = topTrim;
            lastCardResolveUtc = nowUtc;
            lastFastCardRect = result;
            return result;
        }

        static AutomationElement FindChatInputElement(AutomationElement win, Rect winRect, System.Windows.Automation.Condition inputCond, bool isGemini = false)
        {
            AutomationElement fallback = null;
            double fallbackScore = -1;
            bool isCompactMini = isGemini && winRect.Height < 280;

            var cr = new CacheRequest();
            cr.Add(AutomationElement.IsOffscreenProperty);
            cr.Add(AutomationElement.IsEnabledProperty);
            cr.Add(AutomationElement.BoundingRectangleProperty);
            cr.Add(AutomationElement.NameProperty);
            cr.Add(AutomationElement.ControlTypeProperty);
            cr.TreeScope = TreeScope.Element;
            AutomationElementCollection els;
            using (cr.Activate())
            {
                els = win.FindAll(TreeScope.Descendants, inputCond);
            }
            foreach (AutomationElement el in els)
            {
                try
                {
                    var cur = el.Cached;
                    if (cur.IsOffscreen || !cur.IsEnabled) continue;
                    Rect r = cur.BoundingRectangle;
                    double minH = isCompactMini ? 14 : 18;
                    double maxH = isCompactMini ? winRect.Height + 4 : winRect.Height * 0.5;
                    if (r.IsEmpty || r.Width < 120 || r.Height < minH || r.Height > maxH) continue;
                    if (r.Left < winRect.Left - 5 || r.Right > winRect.Right + 5) continue;

                    string name = (cur.Name ?? "").ToLowerInvariant();
                    if (name.Contains("message input")) return el;

                    bool isNamedPrompt = name.Contains("prompt") || name.Contains("ask anything") ||
                                         name.Contains("ask gemini") || name.Contains("enter a prompt") ||
                                         name.Contains("send a message") || name.Contains("reply") ||
                                         name.Contains("chat input");
                    bool inBottomZone = isCompactMini || r.Top >= winRect.Top + winRect.Height * 0.40;
                    if ((isNamedPrompt || (isGemini && cur.ControlType == ControlType.Edit)) && inBottomZone)
                    {
                        double score = r.Width * (0.5 + (r.Bottom - winRect.Top) / Math.Max(1.0, winRect.Height));
                        if (score > fallbackScore)
                        {
                            fallbackScore = score;
                            fallback = el;
                        }
                    }
                }
                catch { }
            }
            return fallback;
        }

        void ProbeGeminiActivity(IntPtr hwnd)
        {
            bool hasStop = false, hasVoiceLive = false, hasError = false;
            bool hasSearch = false, hasBrowse = false, hasCode = false, hasThinking = false;
            try
            {
                var win = AutomationElement.FromHandle(hwnd);
                if (win != null)
                {
                    var cond = new OrCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ProgressBar));
                    var cr = new CacheRequest();
                    cr.Add(AutomationElement.IsOffscreenProperty);
                    cr.Add(AutomationElement.NameProperty);
                    cr.Add(AutomationElement.HelpTextProperty);
                    cr.Add(AutomationElement.ControlTypeProperty);
                    cr.TreeScope = TreeScope.Element;
                    AutomationElementCollection els;
                    using (cr.Activate())
                    {
                        els = win.FindAll(TreeScope.Descendants, cond);
                    }
                    int visited = 0;
                    foreach (AutomationElement el in els)
                    {
                        try
                        {
                            var cur = el.Cached;
                            if (cur.IsOffscreen) continue;
                            if (visited++ > 400) break;
                            string low = ((cur.Name ?? "") + " " + (cur.HelpText ?? "")).Trim().ToLowerInvariant();
                            if (string.IsNullOrWhiteSpace(low)) continue;

                            if (cur.ControlType == ControlType.Button)
                            {
                                if (low.Contains("stop generating") || low.Contains("stop response") || low == "stop" || low.StartsWith("stop ", StringComparison.Ordinal))
                                    hasStop = true;
                                else if (low.Contains("end live") || low.Contains("gemini live") || low.Contains("mute microphone"))
                                    hasVoiceLive = true;
                                else if (low.Contains("show thinking"))
                                    hasThinking = true;
                            }
                            else if (cur.ControlType == ControlType.ProgressBar)
                            {
                                hasStop = true;
                            }

                            if (low.Contains("something went wrong") || low.Contains("couldn't generate") || low.Contains("error generating"))
                                hasError = true;
                            else if (low.Contains("searching the web") || low.Contains("searching google") || low.Contains("google search") || low.Contains("deep research") || low.Contains("researching"))
                                hasSearch = true;
                            else if (low.Contains("browsing") || low.Contains("checking sources") || low.Contains("reading ") || low.Contains("analyzing"))
                                hasBrowse = true;
                            else if (low.Contains("running code") || low.Contains("writing code") || low.Contains("creating canvas"))
                                hasCode = true;
                            else if (low == "thinking" || low.StartsWith("thinking...", StringComparison.Ordinal) || low.Contains("reasoning"))
                                hasThinking = true;
                        }
                        catch { }
                    }
                }
            }
            catch { }

            DateTime nowUtc = DateTime.UtcNow;
            bool isBusyNow = hasStop || hasSearch || hasBrowse || hasCode || hasThinking;
            if (isBusyNow)
            {
                if (!wasGeminiStreaming)
                    geminiStreamStartUtc = nowUtc;
                wasGeminiStreaming = true;
            }
            else if (wasGeminiStreaming)
            {
                wasGeminiStreaming = false;
                if (!hasError)
                    geminiDoneUntilUtc = nowUtc.AddSeconds(4.0);
            }

            MascotMood mood;
            string label;
            double secs = wasGeminiStreaming ? (nowUtc - geminiStreamStartUtc).TotalSeconds : 0.0;
            bool active = MascotCore.ClassifyGeminiUiSignal(
                hasStop, hasVoiceLive, hasError, hasSearch, hasBrowse, hasCode, hasThinking, secs, out mood, out label);
            probedGeminiBusy = active || isBusyNow;
            probedGeminiMood = mood;
            probedGeminiAction = label;
        }

        static readonly string[] AttachmentExtensions =
        {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".svg", ".pdf",
            ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".md", ".json", ".txt",
            ".html", ".css", ".yml", ".yaml", ".xml", ".ps1", ".sh", ".csv"
        };

        internal static bool IsAttachmentLabel(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim().ToLowerInvariant();
            if (n.Contains("remove") || n.Contains("delete") || n.Contains("clear") ||
                n.Contains("detach") || n.Contains("dismiss") || n.Contains("attachment") ||
                n.Contains("attached") || n.Contains("screenshot"))
                return true;

            foreach (string ext in AttachmentExtensions)
                if (n.EndsWith(ext, StringComparison.Ordinal) || n.Contains(ext + " "))
                    return true;

            return false;
        }

        internal static bool IsExplicitProjectLabel(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim().ToLowerInvariant();
            if (n == "no project" || n.StartsWith("no project", StringComparison.Ordinal) ||
                n.Contains("no project") || n.Contains("select project") ||
                n.Contains("choose project") || n.Contains("switch project") ||
                n.Contains("add project") || n.Contains("open project") ||
                n == "project" || n == "projects" || n == "workspace")
                return true;
            return false;
        }

        internal static bool IsProjectHeaderBand(
            Rect bandRect,
            Rect innerRect,
            Rect outerRect,
            Rect inputRect,
            bool hasAttachmentSignal,
            bool hasExplicitProjectSignal,
            bool hasInteractiveControl)
        {
            if (hasAttachmentSignal) return false;
            if (bandRect.IsEmpty || bandRect.Height < 16 || bandRect.Height > 56) return false;
            if (bandRect.Bottom > inputRect.Top + 4) return false;

            if (hasExplicitProjectSignal) return true;

            // Inner composer already wraps the bottom toolbar, and outer adds only a compact top header bar.
            bool innerHasBottomToolbar = innerRect.Bottom >= inputRect.Bottom + 16;
            bool topOnlyGrowth = (innerRect.Top - outerRect.Top) >= 18 &&
                                 (outerRect.Bottom - innerRect.Bottom) <= 14 &&
                                 (outerRect.Width - innerRect.Width) <= 24;
            return innerHasBottomToolbar && topOnlyGrowth && hasInteractiveControl && bandRect.Height <= 52;
        }

        static void InspectElementsForBand(
            AutomationElement root,
            ref bool hasAttachmentSignal,
            ref bool hasExplicitProjectSignal,
            ref bool hasInteractiveControl)
        {
            var walker = TreeWalker.RawViewWalker;
            var queue = new Queue<AutomationElement>();
            queue.Enqueue(root);
            int visited = 0;

            while (queue.Count > 0 && visited < 24)
            {
                AutomationElement el = queue.Dequeue();
                visited++;
                try
                {
                    var cur = el.Current;
                    if (cur.IsOffscreen) continue;

                    string name = cur.Name ?? "";
                    ControlType ct = cur.ControlType;
                    Rect r = cur.BoundingRectangle;

                    if (ct == ControlType.Image && !r.IsEmpty && r.Width >= 18 && r.Height >= 18)
                        hasAttachmentSignal = true;
                    else if (IsAttachmentLabel(name))
                        hasAttachmentSignal = true;

                    if (IsExplicitProjectLabel(name))
                        hasExplicitProjectSignal = true;

                    if (ct == ControlType.Button || ct == ControlType.ComboBox || ct == ControlType.MenuItem)
                        hasInteractiveControl = true;

                    AutomationElement child = walker.GetFirstChild(el);
                    int childCount = 0;
                    while (child != null && childCount < 10)
                    {
                        queue.Enqueue(child);
                        child = walker.GetNextSibling(child);
                        childCount++;
                    }
                }
                catch { }
            }
        }

        static bool ShouldStopBeforeProjectHeader(
            AutomationElement parent,
            Rect innerRect,
            Rect outerRect,
            Rect inputRect)
        {
            if (innerRect.Bottom < inputRect.Bottom + 16) return false;
            if ((innerRect.Top - outerRect.Top) < 18 || (outerRect.Bottom - innerRect.Bottom) > 14) return false;

            var walker = TreeWalker.RawViewWalker;
            Rect bandRect = Rect.Empty;
            bool hasAttachmentSignal = false;
            bool hasExplicitProjectSignal = false;
            bool hasInteractiveControl = false;

            try
            {
                AutomationElement child = walker.GetFirstChild(parent);
                int checkedCount = 0;
                while (child != null && checkedCount < 12)
                {
                    checkedCount++;
                    try
                    {
                        var cur = child.Current;
                        Rect r = cur.BoundingRectangle;
                        if (!cur.IsOffscreen && !r.IsEmpty && r.Height >= 16 && r.Bottom <= innerRect.Top + 6)
                        {
                            bandRect = bandRect.IsEmpty ? r : Rect.Union(bandRect, r);
                            InspectElementsForBand(child, ref hasAttachmentSignal, ref hasExplicitProjectSignal, ref hasInteractiveControl);
                        }
                    }
                    catch { }
                    child = walker.GetNextSibling(child);
                }
            }
            catch { return false; }

            return IsProjectHeaderBand(
                bandRect,
                innerRect,
                outerRect,
                inputRect,
                hasAttachmentSignal,
                hasExplicitProjectSignal,
                hasInteractiveControl);
        }

        static Rect TrimDirectProjectHeader(AutomationElement cardEl, Rect cardRect, Rect inputRect)
        {
            if (cardEl == null || cardRect.IsEmpty) return cardRect;
            var walker = TreeWalker.RawViewWalker;
            AutomationElement firstBand = null;
            Rect firstRect = Rect.Empty;
            Rect nextRect = Rect.Empty;

            try
            {
                AutomationElement child = walker.GetFirstChild(cardEl);
                int checkedCount = 0;
                while (child != null && checkedCount < 12)
                {
                    checkedCount++;
                    try
                    {
                        var cur = child.Current;
                        Rect r = cur.BoundingRectangle;
                        if (!cur.IsOffscreen && !r.IsEmpty && r.Height >= 12)
                        {
                            if (firstBand == null)
                            {
                                firstBand = child;
                                firstRect = r;
                            }
                            else if (r.Top >= firstRect.Bottom - 4)
                            {
                                nextRect = r;
                                break;
                            }
                        }
                    }
                    catch { }
                    child = walker.GetNextSibling(child);
                }
            }
            catch { return cardRect; }

            if (firstBand == null || nextRect.IsEmpty) return cardRect;
            if (firstRect.Top > cardRect.Top + 14 || firstRect.Bottom > inputRect.Top + 4) return cardRect;
            if (firstRect.Height < 16 || firstRect.Height > 56) return cardRect;
            if (nextRect.Top > inputRect.Top + 6) return cardRect;

            bool hasAttachment = false, hasProject = false, hasInteractive = false;
            InspectElementsForBand(firstBand, ref hasAttachment, ref hasProject, ref hasInteractive);

            bool compactNamedProjectHeader = hasInteractive && firstRect.Height <= 46 &&
                                             (cardRect.Bottom - nextRect.Top) >= inputRect.Height + 16;
            if (!hasAttachment && (hasProject || compactNamedProjectHeader))
            {
                double newTop = (nextRect.Top - firstRect.Bottom) > 4
                    ? Math.Max(firstRect.Bottom + 1, nextRect.Top - 4)
                    : nextRect.Top;
                if (newTop > cardRect.Top && newTop <= inputRect.Top + 2 && (cardRect.Bottom - newTop) >= inputRect.Height + 16)
                    return new Rect(cardRect.Left, newTop, cardRect.Width, cardRect.Bottom - newTop);
            }

            return cardRect;
        }

        static Rect ResolveOuterComposerCard(AutomationElement inputEl, Rect inputRect, Rect winRect, out AutomationElement resolvedCardEl, out double topTrimPx)
        {
            resolvedCardEl = null;
            topTrimPx = 0;
            var walker = TreeWalker.RawViewWalker;
            Rect card = Rect.Empty;
            AutomationElement cardEl = null;
            AutomationElement cur = inputEl;

            for (int depth = 0; depth < 9 && cur != null; depth++)
            {
                AutomationElement parent;
                try { parent = walker.GetParent(cur); }
                catch { break; }
                if (parent == null) break;

                Rect pr;
                try { pr = parent.Current.BoundingRectangle; }
                catch { break; }

                if (pr.IsEmpty)
                {
                    cur = parent;
                    continue;
                }
                if (pr.Left > inputRect.Left + 4 || pr.Right < inputRect.Right - 4)
                {
                    cur = parent;
                    continue;
                }
                if (pr.Top > inputRect.Top + 4 || pr.Bottom < inputRect.Bottom - 4)
                {
                    cur = parent;
                    continue;
                }

                if (pr.Width > inputRect.Width + 140) break;
                if (pr.Height > winRect.Height * 0.62) break;
                if (pr.Top < winRect.Top + winRect.Height * 0.20) break;
                if (pr.Bottom > inputRect.Bottom + 110) break;

                if (!card.IsEmpty && ShouldStopBeforeProjectHeader(parent, card, pr, inputRect))
                    break;

                cur = parent;

                if (pr.Height >= inputRect.Height + 16 || pr.Width >= inputRect.Width + 8)
                {
                    card = pr;
                    cardEl = parent;
                }
            }

            if (!card.IsEmpty)
            {
                double rawTop = card.Top;
                card = TrimDirectProjectHeader(cardEl, card, inputRect);
                resolvedCardEl = cardEl;
                topTrimPx = Math.Max(0, card.Top - rawTop);
                double clampedLeft = Math.Max(winRect.Left + 8, card.Left);
                double clampedTop = Math.Max(winRect.Top + 36, card.Top);
                return new Rect(
                    clampedLeft,
                    clampedTop,
                    Math.Min(winRect.Right - 8 - clampedLeft, card.Width),
                    Math.Max(20, card.Bottom - clampedTop));
            }

            double left = Math.Max(winRect.Left + 12, inputRect.Left - 16);
            double top = Math.Max(winRect.Top + 40, inputRect.Top - 22);
            double right = Math.Min(winRect.Right - 14, inputRect.Right + Math.Min(36, winRect.Width * 0.03));
            return new Rect(left, top, Math.Max(80, right - left), inputRect.Height + 36);
        }

        internal static Rect ComputeAppSpotPx(Rect chatBoxPx)
        {
            double rightInset = Math.Min(28.0, Math.Max(14.0, chatBoxPx.Width * 0.12));
            double spotW = 48.0;
            double spotH = 40.0;
            return new Rect(chatBoxPx.Right - rightInset - spotW, chatBoxPx.Top - spotH + 4.0, spotW, spotH);
        }

        internal static Rect ComputeCliSpotPx(Rect winPx, string cliPlacement)
        {
            string mode = string.IsNullOrWhiteSpace(cliPlacement) ? "bottom-right" : cliPlacement.Trim().ToLowerInvariant();
            double spotW = 48.0;
            double spotH = 40.0;
            double x = mode.EndsWith("-left", StringComparison.Ordinal) ? (winPx.Left + 22.0)
                : mode.EndsWith("-center", StringComparison.Ordinal) ? (winPx.Left + (winPx.Width - spotW) * 0.5)
                : (winPx.Right - 22.0 - spotW);
            double y = mode.StartsWith("top-", StringComparison.Ordinal)
                ? (winPx.Top - spotH + 4.0)
                : (winPx.Bottom - 20.0 - spotH);
            return new Rect(x, y, spotW, spotH);
        }

        internal static bool IsSpotOccludedByWindows(Rect spotPx, IEnumerable<Rect> aboveWindowRects)
        {
            if (spotPx.IsEmpty || spotPx.Width <= 0 || spotPx.Height <= 0) return false;
            double spotArea = spotPx.Width * spotPx.Height;
            double cx = spotPx.Left + spotPx.Width * 0.5;
            double cy = spotPx.Top + spotPx.Height * 0.5;

            foreach (Rect r in aboveWindowRects)
            {
                if (r.IsEmpty || r.Width <= 4 || r.Height <= 4) continue;
                if (cx >= r.Left && cx <= r.Right && cy >= r.Top && cy <= r.Bottom)
                    return true;

                Rect inter = Rect.Intersect(spotPx, r);
                if (!inter.IsEmpty && (inter.Width * inter.Height) >= spotArea * 0.35)
                    return true;
            }
            return false;
        }

        bool IsSpotUncoveredInZOrder(IntPtr targetHwnd, Rect spotPx)
        {
            if (targetHwnd == IntPtr.Zero || spotPx.IsEmpty) return false;
            var aboveRects = new List<Rect>();
            IntPtr cur = targetHwnd;
            int safety = 0;

            while (safety++ < 256)
            {
                cur = GetWindow(cur, GW_HWNDPREV);
                if (cur == IntPtr.Zero) break;
                if (!IsWindowVisible(cur) || IsIconic(cur)) continue;

                uint pid;
                GetWindowThreadProcessId(cur, out pid);
                if (pid == selfPid) continue;

                int ex = GetWindowLong(cur, GWL_EXSTYLE);
                if ((ex & WS_EX_TRANSPARENT) != 0 && (ex & WS_EX_LAYERED) != 0) continue;
                if (IsWindowCloaked(cur)) continue;

                RECT r;
                if (!GetVisualWindowRect(cur, out r)) continue;
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                if (w <= 4 || h <= 4) continue;

                aboveRects.Add(new Rect(r.Left, r.Top, w, h));
            }

            return !IsSpotOccludedByWindows(spotPx, aboveRects);
        }

        static bool IsWindowCloaked(IntPtr hwnd)
        {
            try
            {
                int cloaked;
                return DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out cloaked, Marshal.SizeOf(typeof(int))) == 0 && cloaked != 0;
            }
            catch { return false; }
        }

        static bool GetVisualWindowRect(IntPtr hwnd, out RECT rect)
        {
            try
            {
                if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(RECT))) == 0 &&
                    rect.Right > rect.Left && rect.Bottom > rect.Top)
                    return true;
            }
            catch { }
            return GetWindowRect(hwnd, out rect);
        }

        static bool IsDesktopShellClass(string className)
        {
            if (string.IsNullOrEmpty(className)) return false;
            return className.Equals("Progman", StringComparison.OrdinalIgnoreCase)
                || className.Equals("WorkerW", StringComparison.OrdinalIgnoreCase)
                || className.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase)
                || className.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase)
                || className.Equals("NotifyIconOverflowWindow", StringComparison.OrdinalIgnoreCase);
        }

        static Rect GetMonitorBoundsPx(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return Rect.Empty;
            try
            {
                IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (hMon == IntPtr.Zero) return Rect.Empty;
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (!GetMonitorInfo(hMon, ref mi)) return Rect.Empty;
                return new Rect(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right - mi.rcMonitor.Left, mi.rcMonitor.Bottom - mi.rcMonitor.Top);
            }
            catch { return Rect.Empty; }
        }

        public static bool IsWindowFullscreenOnMonitor(
            Rect winRect,
            Rect monitorRect,
            Rect workRect,
            bool hasCaptionStyle,
            bool isDesktopShell)
        {
            if (isDesktopShell || monitorRect.IsEmpty || winRect.IsEmpty) return false;
            if (!MascotCore.RectCoversScreen(winRect.Left, winRect.Top, winRect.Right, winRect.Bottom,
                    monitorRect.Left, monitorRect.Top, monitorRect.Right, monitorRect.Bottom, 1.0))
                return false;

            // Distinguish a normal maximized caption window when the OS taskbar is auto-hidden (work ~= monitor)
            bool workEqualsMonitor = !workRect.IsEmpty && MascotCore.RectCoversScreen(
                workRect.Left, workRect.Top, workRect.Right, workRect.Bottom,
                monitorRect.Left, monitorRect.Top, monitorRect.Right, monitorRect.Bottom, 2.0);
            if (workEqualsMonitor && hasCaptionStyle)
                return false;

            return true;
        }

        void DetectFullscreenState(
            IntPtr fg,
            IntPtr activeTargetHwnd,
            bool fgIsSelf,
            bool fgIsApp,
            bool fgIsCli,
            out bool targetFs,
            out bool otherFs,
            out Rect fsMon,
            out Rect targetMon)
        {
            targetFs = false;
            otherFs = false;
            fsMon = Rect.Empty;
            targetMon = GetMonitorBoundsPx(activeTargetHwnd);

            if (fg == IntPtr.Zero || fgIsSelf || !IsWindowVisible(fg) || IsIconic(fg))
                return;

            bool fgIsTarget = fgIsApp || fgIsCli;
            string cls = "";
            try
            {
                var sb = new StringBuilder(64);
                GetClassName(fg, sb, sb.Capacity);
                cls = sb.ToString();
            }
            catch { }

            bool shell = IsDesktopShellClass(cls);
            IntPtr hMon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
            if (hMon == IntPtr.Zero) return;
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            if (!GetMonitorInfo(hMon, ref mi)) return;

            var monRect = new Rect(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right - mi.rcMonitor.Left, mi.rcMonitor.Bottom - mi.rcMonitor.Top);
            var workRect = new Rect(mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Right - mi.rcWork.Left, mi.rcWork.Bottom - mi.rcWork.Top);

            RECT wr;
            bool gotRect = GetVisualWindowRect(fg, out wr);
            var winRect = gotRect && wr.Right > wr.Left && wr.Bottom > wr.Top
                ? new Rect(wr.Left, wr.Top, wr.Right - wr.Left, wr.Bottom - wr.Top)
                : Rect.Empty;

            int style = GetWindowLong(fg, GWL_STYLE);
            bool hasCaption = (style & WS_CAPTION) == WS_CAPTION;
            bool isFs = IsWindowFullscreenOnMonitor(winRect, monRect, workRect, hasCaption, shell);

            if (!isFs && !fgIsTarget && !shell)
            {
                try
                {
                    int quns;
                    if (SHQueryUserNotificationState(out quns) == 0 &&
                        (quns == QUNS_RUNNING_D3D_FULL_SCREEN || quns == QUNS_PRESENTATION_MODE))
                        isFs = true;
                }
                catch { }
            }

            if (!isFs) return;
            fsMon = monRect;
            if (fgIsTarget) targetFs = true;
            else otherFs = true;
        }

        // Zero-dependency Windows Core Audio peak meter + session enumerator to detect active playback and track title
        static class AudioMeter
        {
            static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
            static readonly Guid IID_IAudioMeterInformation = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
            static readonly Guid IID_IAudioSessionManager2 = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");

            [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IMMDeviceEnumerator
            {
                int NotImpl1();
                [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
            }

            [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IMMDevice
            {
                [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            }

            [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IAudioMeterInformation
            {
                [PreserveSig] int GetPeakValue(out float pfPeak);
            }

            [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IAudioSessionManager2
            {
                int NotImpl_GetAudioSessionControl();
                int NotImpl_GetSimpleAudioVolume();
                [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
            }

            [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IAudioSessionEnumerator
            {
                [PreserveSig] int GetCount(out int SessionCount);
                [PreserveSig] int GetSession(int SessionCount, [MarshalAs(UnmanagedType.IUnknown)] out object Session);
            }

            [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IAudioSessionControl2
            {
                [PreserveSig] int GetState(out int pRetVal);
                [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
                int SetDisplayName();
                int GetIconPath();
                int SetIconPath();
                int GetGroupingParam();
                int SetGroupingParam();
                int RegisterAudioSessionNotification();
                int UnregisterAudioSessionNotification();
                [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
                [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
                [PreserveSig] int GetProcessId(out uint pRetVal);
                [PreserveSig] int IsSystemSoundsSession();
                int SetDuckingPreference();
            }

            static void ReleaseCom(object obj)
            {
                if (obj == null) return;
                try
                {
                    if (Marshal.IsComObject(obj))
                        Marshal.FinalReleaseComObject(obj);
                }
                catch { }
            }

            [ThreadStatic] static IMMDeviceEnumerator cachedEnumerator;
            static uint cachedTitlePid;
            static string cachedTitleValue = "";
            static DateTime cachedTitleAtUtc = DateTime.MinValue;

            static IMMDeviceEnumerator GetOrCreateEnumerator()
            {
                if (cachedEnumerator != null) return cachedEnumerator;
                Type t = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                if (t == null) return null;
                cachedEnumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                return cachedEnumerator;
            }

            public static void ResetCachedEnumerator()
            {
                if (cachedEnumerator != null)
                {
                    ReleaseCom(cachedEnumerator);
                    cachedEnumerator = null;
                }
            }

            public static float GetSystemOutputPeak()
            {
                try
                {
                    var enumerator = GetOrCreateEnumerator();
                    if (enumerator == null) return 0f;
                    float peak = ReadEndpointPeakOnly(enumerator, 1);
                    if (peak <= MascotCore.MusicActivePeakThreshold)
                        peak = Math.Max(peak, ReadEndpointPeakOnly(enumerator, 0));
                    return peak;
                }
                catch
                {
                    ResetCachedEnumerator();
                    return 0f;
                }
            }

            static float ReadEndpointPeakOnly(IMMDeviceEnumerator enumerator, int role)
            {
                IMMDevice dev = null;
                object meterObj = null;
                try
                {
                    if (enumerator.GetDefaultAudioEndpoint(0, role, out dev) != 0 || dev == null) return 0f;
                    float peak = 0f;
                    Guid iid = IID_IAudioMeterInformation;
                    if (dev.Activate(ref iid, 1, IntPtr.Zero, out meterObj) == 0 && meterObj != null)
                        ((IAudioMeterInformation)meterObj).GetPeakValue(out peak);
                    return peak;
                }
                catch { return 0f; }
                finally
                {
                    ReleaseCom(meterObj);
                    ReleaseCom(dev);
                }
            }

            public static float GetSystemAudioState(uint selfPid, HashSet<uint> excludePids, bool forceSessionScan, out string nowPlaying)
            {
                nowPlaying = "";
                try
                {
                    IMMDeviceEnumerator enumerator = GetOrCreateEnumerator();
                    if (enumerator == null) return 0f;

                    // Probe eMultimedia (1) first, then eConsole (0) if needed for headsets configured as default communication/console output
                    string track;
                    float peak = ProbeEndpointAudio(enumerator, 1, selfPid, excludePids, forceSessionScan, out track);
                    if (peak <= MascotCore.MusicActivePeakThreshold)
                    {
                        string consoleTrack;
                        float consolePeak = ProbeEndpointAudio(enumerator, 0, selfPid, excludePids, forceSessionScan, out consoleTrack);
                        if (consolePeak > peak)
                        {
                            peak = consolePeak;
                            if (!string.IsNullOrEmpty(consoleTrack))
                                track = consoleTrack;
                        }
                    }

                    nowPlaying = track ?? "";
                    return peak;
                }
                catch
                {
                    ResetCachedEnumerator();
                    return 0f;
                }
            }

            static float ProbeEndpointAudio(IMMDeviceEnumerator enumerator, int role, uint selfPid, HashSet<uint> excludePids, bool forceSessionScan, out string nowPlaying)
            {
                nowPlaying = "";
                IMMDevice dev = null;
                object meterObj = null;
                try
                {
                    if (enumerator.GetDefaultAudioEndpoint(0, role, out dev) != 0 || dev == null) return 0f;

                    float endpointPeak = 0f;
                    Guid iid = IID_IAudioMeterInformation;
                    if (dev.Activate(ref iid, 1, IntPtr.Zero, out meterObj) == 0 && meterObj != null)
                        ((IAudioMeterInformation)meterObj).GetPeakValue(out endpointPeak);

                    // Skip expensive IAudioSessionManager2 + Process enumeration when endpoint is completely silent,
                    // except on periodic fallback ticks (1.5s) for virtual endpoints that report 0 endpoint peak.
                    if (endpointPeak <= MascotCore.MusicActivePeakThreshold && !forceSessionScan)
                        return endpointPeak;

                    float sessionPeak;
                    nowPlaying = InspectActiveSessions(dev, selfPid, excludePids, out sessionPeak);
                    return Math.Max(endpointPeak, sessionPeak);
                }
                catch { return 0f; }
                finally
                {
                    ReleaseCom(meterObj);
                    ReleaseCom(dev);
                }
            }

            static string InspectActiveSessions(IMMDevice dev, uint selfPid, HashSet<uint> excludePids, out float maxSessionPeak)
            {
                maxSessionPeak = 0f;
                object mgrObj = null;
                IAudioSessionEnumerator enumerator = null;
                try
                {
                    Guid mgrIid = IID_IAudioSessionManager2;
                    if (dev.Activate(ref mgrIid, 1, IntPtr.Zero, out mgrObj) != 0 || mgrObj == null) return "";
                    var mgr = mgrObj as IAudioSessionManager2;
                    if (mgr == null) return "";
                    if (mgr.GetSessionEnumerator(out enumerator) != 0 || enumerator == null) return "";
                    int count;
                    if (enumerator.GetCount(out count) != 0 || count <= 0) return "";

                    uint bestPid = 0;
                    float bestPeak = MascotCore.MusicActivePeakThreshold;
                    string bestDisplay = "";

                    for (int i = 0; i < count; i++)
                    {
                        object sessObj = null;
                        try
                        {
                            if (enumerator.GetSession(i, out sessObj) != 0 || sessObj == null) continue;
                            var ctrl = sessObj as IAudioSessionControl2;
                            if (ctrl == null) continue;
                            int state;
                            if (ctrl.GetState(out state) != 0 || state != 1) continue;
                            uint pid;
                            if (ctrl.GetProcessId(out pid) != 0 || pid == 0 || pid == selfPid) continue;
                            if (excludePids != null && excludePids.Contains(pid)) continue;
                            if (ctrl.IsSystemSoundsSession() == 0) continue;

                            float sPeak = 0f;
                            var meter = sessObj as IAudioMeterInformation;
                            if (meter != null) meter.GetPeakValue(out sPeak);
                            if (sPeak > maxSessionPeak) maxSessionPeak = sPeak;
                            if (sPeak <= bestPeak) continue;

                            bestPeak = sPeak;
                            bestPid = pid;
                            string disp;
                            if (ctrl.GetDisplayName(out disp) == 0 && !string.IsNullOrWhiteSpace(disp) && !disp.StartsWith("@", StringComparison.Ordinal))
                                bestDisplay = disp;
                        }
                        finally
                        {
                            ReleaseCom(sessObj);
                        }
                    }

                    if (bestPid == 0) return "";
                    DateTime nowUtc = DateTime.UtcNow;
                    if (bestPid == cachedTitlePid && (nowUtc - cachedTitleAtUtc).TotalSeconds < 2.5 && !string.IsNullOrEmpty(cachedTitleValue))
                        return cachedTitleValue;
                    try
                    {
                        using (var p = Process.GetProcessById((int)bestPid))
                        {
                            string title = MascotCore.CleanNowPlayingTitle(p.MainWindowTitle);
                            if (string.IsNullOrEmpty(title))
                            {
                                string cleanDisp = MascotCore.CleanNowPlayingTitle(bestDisplay);
                                title = !string.IsNullOrEmpty(cleanDisp) ? cleanDisp : MascotCore.CleanNowPlayingTitle(p.ProcessName);
                            }
                            cachedTitlePid = bestPid;
                            cachedTitleValue = title ?? "";
                            cachedTitleAtUtc = nowUtc;
                            return cachedTitleValue;
                        }
                    }
                    catch { return MascotCore.CleanNowPlayingTitle(bestDisplay); }
                }
                catch { return ""; }
                finally
                {
                    ReleaseCom(enumerator);
                    ReleaseCom(mgrObj);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        const uint GW_HWNDPREV = 3;
        const uint GW_OWNER = 4;
        const uint MONITOR_DEFAULTTONEAREST = 2;
        const int GWL_STYLE = -16;
        const int WS_CAPTION = 0x00C00000;
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TRANSPARENT = 0x00000020;
        const int WS_EX_LAYERED = 0x00080000;
        const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
        const int QUNS_PRESENTATION_MODE = 4;
        const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        const int DWMWA_CLOAKED = 14;
        const uint TH32CS_SNAPPROCESS = 0x00000002;
        static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int pquns);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc fn, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr hParent, EnumWindowsProc fn, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr hObject);
    }
}
