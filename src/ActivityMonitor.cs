using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace AgyPet
{
    public class ActivitySnapshot
    {
        public MascotMood Mood = MascotMood.Idle;
        public string SessionId = "";
        public string SessionTitle = "Antigravity";
        public string Source = "Antigravity";
        public string ActionLabel = "At rest · Ready";
        public string FocusDetail = "";
        public bool IsBusy;
        public bool HasBackgroundTask;
        public bool HasError;
        public bool IsLowQuota;
        public bool IsQuotaExhausted;
        public QuotaLimitScope LimitScope = QuotaLimitScope.None;
        public string LastModelName = "";
        public string QuotaResetText = "";
        public bool HasProgress;
        public bool IsEstimatedProgress;
        public bool IsSignificantMilestone;
        public int PercentDone;
        public int PercentLeft = 100;
        public int StepsDone;
        public int StepsTotal;
        public int StepsInProgress;
        public string LastCompletedStepTitle = "";
        public string CurrentStepTitle = "";
        public DateTime UpdatedAt = DateTime.MinValue;
    }

    // Watches Antigravity App, Antigravity IDE, and Antigravity CLI sessions natively via
    // Windows' built-in winsqlite3.dll + transcript.jsonl + task.md + FileSystemWatcher wakeup.
    // Supports:
    //  - Active-chat & CLI source matching (reacts specifically to whichever app/CLI session you have open!)
    //  - Multi-session tracking (all simultaneous active sessions for hover card & Multitasking mood)
    //  - Background daemon / live server detection (not_fully_idle == 1 after turn completes)
    //  - Subagent delegation & tool/turn error detection
    public class ActivityMonitor
    {
        static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        static readonly SourceDef[] Sources =
        {
            new SourceDef("Antigravity", Path.Combine(Home, ".gemini", "antigravity", "conversation_summaries.db"), Path.Combine(Home, ".gemini", "antigravity", "brain"), new[] { "Antigravity", "antigravity" }),
            new SourceDef("Antigravity IDE", Path.Combine(Home, ".gemini", "antigravity-ide", "conversation_summaries.db"), Path.Combine(Home, ".gemini", "antigravity-ide", "brain"), new[] { "Antigravity IDE", "antigravity-ide", "Antigravity", "antigravity" }),
            new SourceDef("Antigravity CLI", Path.Combine(Home, ".gemini", "antigravity-cli", "conversation_summaries.db"), Path.Combine(Home, ".gemini", "antigravity-cli", "brain"), new[] { "agy" }),
        };

        class SourceDef
        {
            public readonly string Name, DbPath, BrainRoot;
            public readonly string[] ProcessNames;
            public SourceDef(string name, string db, string brain, string[] procs)
            {
                Name = name; DbPath = db; BrainRoot = brain; ProcessNames = procs;
            }
        }

        const int TailBytes = 768 * 1024;
        static readonly TimeSpan DoneHoldDuration = TimeSpan.FromSeconds(18);
        static readonly TimeSpan SleepAfterIdle = TimeSpan.FromMinutes(6);
        static readonly TimeSpan StaleBusyCutoff = TimeSpan.FromMinutes(20);

        volatile ActivitySnapshot latest = new ActivitySnapshot();
        volatile ActivitySnapshot focusedSession = new ActivitySnapshot();
        volatile List<ActivitySnapshot> activeSessions = new List<ActivitySnapshot>();
        volatile string preferredChatTitle = "";
        volatile string[] preferredChatCandidates = new string[0];
        volatile string preferredSource = "";
        volatile bool preferAppOnly;
        volatile string externalQuotaText = "";

        public string ExternalQuotaText
        {
            get { return externalQuotaText; }
            set { externalQuotaText = value ?? ""; }
        }

        readonly HashSet<string> prevBusyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, DateTime> doneUntilById = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly AutoResetEvent wakeEvent = new AutoResetEvent(false);
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        DateTime lastActiveAt = DateTime.Now;
        long lastNudgeTicks = DateTime.MinValue.Ticks;
        bool running;
        string lastAccountSignature = "";
        DateTime accountSwitchedUtc = DateTime.MinValue;
        DateTime lastAccountProbeUtc = DateTime.MinValue;
        string lastAccountFilesStamp = "";
        int accountSwitchedEpoch;

        sealed class CachedTranscriptEntry
        {
            public long TranscriptTicks, TranscriptLen;
            public long TaskTicks, TaskLen;
            public TranscriptInfo Info;
        }

        sealed class CachedDbEntry
        {
            public long DbTicks, DbLen;
            public long WalTicks, WalLen;
            public DateTime LoadedUtc;
            public List<SessionRow> Rows;
        }

        readonly Dictionary<string, CachedTranscriptEntry> transcriptCache = new Dictionary<string, CachedTranscriptEntry>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, CachedDbEntry> dbCache = new Dictionary<string, CachedDbEntry>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> cachedAliveProcNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTime lastProcSnapUtc = DateTime.MinValue;
        string lastEmittedSignature = "";
        DateTime lastEmittedUtc = DateTime.MinValue;

        public int AccountSwitchedEpoch { get { return Volatile.Read(ref accountSwitchedEpoch); } }
        public ActivitySnapshot Latest { get { return latest; } }
        public ActivitySnapshot FocusedSession { get { return focusedSession; } }
        public List<ActivitySnapshot> ActiveSessions { get { return activeSessions; } }
        public string PreferredChatTitle
        {
            get { return preferredChatTitle; }
            set
            {
                string next = value ?? "";
                if (!string.Equals(preferredChatTitle, next, StringComparison.Ordinal))
                {
                    preferredChatTitle = next;
                    wakeEvent.Set();
                }
            }
        }
        public string[] PreferredChatCandidates
        {
            get { return preferredChatCandidates; }
            set
            {
                string[] next = value ?? new string[0];
                if (!ArraysEqual(preferredChatCandidates, next))
                {
                    preferredChatCandidates = next;
                    wakeEvent.Set();
                }
            }
        }
        public string PreferredSource
        {
            get { return preferredSource; }
            set
            {
                string next = value ?? "";
                if (!string.Equals(preferredSource, next, StringComparison.Ordinal))
                {
                    preferredSource = next;
                    wakeEvent.Set();
                }
            }
        }
        public bool PreferAppOnly
        {
            get { return preferAppOnly; }
            set
            {
                if (preferAppOnly != value)
                {
                    preferAppOnly = value;
                    wakeEvent.Set();
                }
            }
        }

        static bool ArraysEqual(string[] a, string[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            return true;
        }
        public event Action Updated;

        // Nudging a sleeping mascot wakes it immediately and resets the idle sleep clock.
        public void WakeUp()
        {
            WakeUpAt(DateTime.Now);
        }

        internal void WakeUpAt(DateTime at)
        {
            Interlocked.Exchange(ref lastNudgeTicks, at.Ticks);
            latest = WakeSnapshot(latest, at);
            focusedSession = WakeSnapshot(focusedSession, at);
            wakeEvent.Set();
        }

        internal static bool ShouldSleep(DateTime lastActivityAt, DateTime lastNudgeAt, DateTime now)
        {
            if (lastActivityAt <= DateTime.MinValue) return false;
            DateTime effective = lastNudgeAt > lastActivityAt ? lastNudgeAt : lastActivityAt;
            return (now - effective) > SleepAfterIdle;
        }

        internal static ActivitySnapshot WakeSnapshot(ActivitySnapshot snap, DateTime at)
        {
            if (snap == null || snap.Mood != MascotMood.Sleeping) return snap;
            return new ActivitySnapshot
            {
                SessionId = snap.SessionId,
                SessionTitle = snap.SessionTitle,
                Source = snap.Source,
                Mood = MascotMood.Idle,
                ActionLabel = "At rest · Ready",
                FocusDetail = snap.FocusDetail,
                IsBusy = snap.IsBusy,
                HasBackgroundTask = snap.HasBackgroundTask,
                HasError = snap.HasError,
                IsLowQuota = snap.IsLowQuota,
                IsQuotaExhausted = snap.IsQuotaExhausted,
                LimitScope = snap.LimitScope,
                LastModelName = snap.LastModelName,
                QuotaResetText = snap.QuotaResetText,
                HasProgress = snap.HasProgress,
                PercentDone = snap.PercentDone,
                PercentLeft = snap.PercentLeft,
                StepsDone = snap.StepsDone,
                StepsTotal = snap.StepsTotal,
                StepsInProgress = snap.StepsInProgress,
                UpdatedAt = at,
            };
        }

        public void Start()
        {
            if (running) return;
            running = true;
            InitWatchers();
            new Thread(Loop)
            {
                IsBackground = true,
                Name = "AgyPet ActivityMonitor",
                Priority = ThreadPriority.BelowNormal
            }.Start();
        }

        void InitWatchers()
        {
            foreach (var src in Sources)
            {
                try
                {
                    if (Directory.Exists(src.BrainRoot))
                    {
                        var bw = new FileSystemWatcher(src.BrainRoot)
                        {
                            IncludeSubdirectories = true,
                            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                            EnableRaisingEvents = true
                        };
                        bw.Changed += (s, e) => wakeEvent.Set();
                        bw.Created += (s, e) => wakeEvent.Set();
                        watchers.Add(bw);
                    }
                    string dbDir = Path.GetDirectoryName(src.DbPath);
                    string dbFile = Path.GetFileName(src.DbPath);
                    if (!string.IsNullOrEmpty(dbDir) && Directory.Exists(dbDir))
                    {
                        var dw = new FileSystemWatcher(dbDir, dbFile + "*")
                        {
                            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                            EnableRaisingEvents = true
                        };
                        dw.Changed += (s, e) => wakeEvent.Set();
                        watchers.Add(dw);
                    }
                }
                catch { }
            }
        }

        void Loop()
        {
            while (running)
            {
                try
                {
                    bool changed = PollOnce();
                    DateTime nowUtc = DateTime.UtcNow;
                    if (changed || (nowUtc - lastEmittedUtc).TotalSeconds >= 5.0)
                    {
                        lastEmittedUtc = nowUtc;
                        var handler = Updated;
                        if (handler != null) handler();
                    }
                }
                catch { }
                // Wait up to 450ms while busy or 1000ms while idle, waking immediately on FileSystemWatcher events (debounced 150ms)
                var curBusy = activeSessions;
                int waitMs = (curBusy != null && curBusy.Count > 0) ? 450 : 1000;
                if (wakeEvent.WaitOne(waitMs))
                {
                    Thread.Sleep(150);
                    wakeEvent.Reset();
                }
            }
        }

        bool PollOnce()
        {
            RefreshAccountState();
            RefreshAliveProcessCache();
            var allRows = new List<SessionRow>();
            var busyRows = new List<SessionRow>();
            var bgRows = new List<SessionRow>();
            SessionRow bestRecent = null;
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pollSnapCache = new Dictionary<string, ActivitySnapshot>(StringComparer.OrdinalIgnoreCase);
            DateTime now = DateTime.Now;
            DateTime nudgeAt = new DateTime(Interlocked.Read(ref lastNudgeTicks));

            foreach (var src in Sources)
            {
                if (!File.Exists(src.DbPath)) continue;
                bool hostRunning = AnyProcessAlive(src.ProcessNames);
                var rows = QueryRecentSessionsCached(src.Name, src.DbPath, src.BrainRoot);
                foreach (var r in rows)
                {
                    if (seenIds.Contains(r.Id)) continue;
                    seenIds.Add(r.Id);

                    bool activeFile = IsSessionActuallyActive(r, hostRunning, now);
                    bool runningTurn = r.RawRunning && activeFile;
                    bool backgroundDaemon = !runningTurn && r.NotFullyIdle && hostRunning;

                    r.IsBusy = runningTurn;
                    r.HasBackgroundTask = backgroundDaemon;
                    allRows.Add(r);

                    if (runningTurn) busyRows.Add(r);
                    else if (backgroundDaemon) bgRows.Add(r);

                    if (bestRecent == null || r.Updated > bestRecent.Updated)
                        bestRecent = r;
                }
            }

            busyRows.Sort((a, b) => b.Updated.CompareTo(a.Updated));

            // 1. Track per-session Done celebrations & build global active sessions list
            var currBusyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in busyRows)
            {
                currBusyIds.Add(r.Id);
                doneUntilById.Remove(r.Id);
            }
            foreach (string prevId in prevBusyIds)
            {
                if (!currBusyIds.Contains(prevId))
                    doneUntilById[prevId] = now + DoneHoldDuration;
            }
            prevBusyIds.Clear();
            foreach (string id in currBusyIds) prevBusyIds.Add(id);

            var expiredDone = new List<string>();
            foreach (var kv in doneUntilById)
                if (now >= kv.Value) expiredDone.Add(kv.Key);
            foreach (string id in expiredDone) doneUntilById.Remove(id);

            var builtBusy = new List<ActivitySnapshot>(busyRows.Count);
            if (busyRows.Count > 0)
            {
                foreach (var r in busyRows)
                    builtBusy.Add(GetOrBuildSnapshot(pollSnapCache, r, now, false, nudgeAt));
                lastActiveAt = now;
            }
            else if (expiredDone.Count > 0 || doneUntilById.Count > 0)
            {
                lastActiveAt = now;
            }

            activeSessions = builtBusy;

            // Global latest snapshot (used when minimized / away)
            if (builtBusy.Count > 0)
            {
                latest = builtBusy[0];
            }
            else if (bgRows.Count > 0)
            {
                latest = GetOrBuildSnapshot(pollSnapCache, bgRows[0], now, false, nudgeAt);
            }
            else if (bestRecent != null)
            {
                latest = GetOrBuildSnapshot(pollSnapCache, bestRecent, now, IsSessionDone(bestRecent.Id, now), nudgeAt);
            }
            else
            {
                var idle = new ActivitySnapshot();
                string extQ = externalQuotaText;
                bool qEx, qLow;
                QuotaLimitScope qScope;
                string qReset;
                if (!string.IsNullOrEmpty(extQ) && MascotCore.ParseQuotaSignal(extQ, out qEx, out qLow, out qScope, out qReset))
                {
                    idle.IsQuotaExhausted = qEx;
                    idle.IsLowQuota = !qEx && qLow;
                    idle.LimitScope = qScope;
                    idle.QuotaResetText = qReset;
                    if (qEx)
                    {
                        idle.Mood = MascotMood.QuotaExhausted;
                        idle.ActionLabel = "Usage finished";
                        idle.FocusDetail = !string.IsNullOrEmpty(qReset) ? qReset : "Waiting for quota reset";
                    }
                    else if (qLow)
                    {
                        idle.Mood = MascotMood.LowUsage;
                        idle.ActionLabel = MascotCore.FormatQuotaScopeLabel(qScope);
                        idle.FocusDetail = !string.IsNullOrEmpty(qReset) ? qReset : "Model usage approaching limit";
                    }
                }
                else if (ShouldSleep(lastActiveAt, nudgeAt, now))
                {
                    idle.Mood = MascotMood.Sleeping;
                    idle.ActionLabel = "Sleeping · Waiting for Antigravity";
                }
                latest = idle;
            }

            // 2. Match the SPECIFIC conversation/source currently open (App, IDE, or Antigravity CLI!)
            string wantSource = preferredSource;
            string[] wantCandidates = BuildCandidateList(preferredChatCandidates, preferredChatTitle);
            bool appOnly = preferAppOnly && string.IsNullOrWhiteSpace(wantSource);

            SessionRow matched = FindSessionForFocus(allRows, wantCandidates, wantSource, appOnly);
            if (matched != null)
            {
                bool showDone = !matched.IsBusy && !matched.HasBackgroundTask && IsSessionDone(matched.Id, now);
                focusedSession = GetOrBuildSnapshot(pollSnapCache, matched, now, showDone, nudgeAt);
            }
            else if (IsExplicitNewChat(wantCandidates))
            {
                var fresh = new ActivitySnapshot
                {
                    Mood = MascotMood.Idle,
                    SessionTitle = "New conversation",
                    Source = "Antigravity",
                    ActionLabel = "New chat · Ready",
                    FocusDetail = "Waiting for your first message",
                };
                string extQ = externalQuotaText;
                bool qEx, qLow;
                QuotaLimitScope qScope;
                string qReset;
                if (!string.IsNullOrEmpty(extQ) && MascotCore.ParseQuotaSignal(extQ, out qEx, out qLow, out qScope, out qReset))
                {
                    fresh.IsQuotaExhausted = qEx;
                    fresh.IsLowQuota = !qEx && qLow;
                    fresh.LimitScope = qScope;
                    fresh.QuotaResetText = qReset;
                    if (qEx)
                    {
                        fresh.Mood = MascotMood.QuotaExhausted;
                        fresh.ActionLabel = "Usage finished";
                        fresh.FocusDetail = !string.IsNullOrEmpty(qReset) ? qReset : "Waiting for quota reset";
                    }
                    else if (qLow)
                    {
                        fresh.Mood = MascotMood.LowUsage;
                        fresh.ActionLabel = MascotCore.FormatQuotaScopeLabel(qScope);
                        fresh.FocusDetail = !string.IsNullOrEmpty(qReset) ? qReset : "Model usage approaching limit";
                    }
                }
                focusedSession = fresh;
            }
            else
            {
                focusedSession = appOnly ? PickLatestNonCliSnapshot(pollSnapCache, allRows, bgRows, now, nudgeAt) ?? latest : latest;
            }

            string sig = ComputePollSignature(latest, focusedSession, builtBusy, Volatile.Read(ref accountSwitchedEpoch));
            if (string.Equals(sig, lastEmittedSignature, StringComparison.Ordinal))
                return false;
            lastEmittedSignature = sig;
            return true;
        }

        ActivitySnapshot GetOrBuildSnapshot(Dictionary<string, ActivitySnapshot> cache, SessionRow r, DateTime now, bool celebrateDone, DateTime nudgeAt)
        {
            string key = r.Id + (celebrateDone ? "|1" : "|0");
            ActivitySnapshot cached;
            if (cache.TryGetValue(key, out cached))
                return cached;
            ActivitySnapshot built = BuildSnapshotForRow(r, now, celebrateDone, nudgeAt);
            cache[key] = built;
            return built;
        }

        static string ComputePollSignature(ActivitySnapshot lat, ActivitySnapshot foc, List<ActivitySnapshot> busy, int acctEpoch)
        {
            var sb = new StringBuilder(256);
            sb.Append(acctEpoch).Append('|').Append(busy != null ? busy.Count : 0);
            AppendSigPart(sb, lat);
            AppendSigPart(sb, foc);
            if (busy != null)
            {
                for (int i = 0; i < busy.Count; i++)
                    AppendSigPart(sb, busy[i]);
            }
            return sb.ToString();
        }

        static void AppendSigPart(StringBuilder sb, ActivitySnapshot s)
        {
            if (s == null) { sb.Append(";null"); return; }
            sb.Append(';').Append(s.SessionId).Append('|').Append((int)s.Mood).Append('|')
              .Append(s.SessionTitle).Append('|').Append(s.ActionLabel).Append('|')
              .Append(s.FocusDetail).Append('|').Append(s.PercentDone).Append('|')
              .Append(s.StepsDone).Append('/').Append(s.StepsTotal).Append('|')
              .Append(s.IsBusy ? 1 : 0).Append(s.IsLowQuota ? 1 : 0).Append(s.IsQuotaExhausted ? 1 : 0)
              .Append((int)s.LimitScope).Append('|').Append(s.QuotaResetText).Append('|')
              .Append(s.LastCompletedStepTitle);
        }

        bool IsSessionDone(string sessionId, DateTime now)
        {
            DateTime until;
            return !string.IsNullOrEmpty(sessionId) && doneUntilById.TryGetValue(sessionId, out until) && now < until;
        }

        ActivitySnapshot PickLatestNonCliSnapshot(Dictionary<string, ActivitySnapshot> snapCache, List<SessionRow> allRows, List<SessionRow> bgRows, DateTime now, DateTime nudgeAt)
        {
            SessionRow appBusy = null, appBg = null, appRecent = null;
            foreach (var r in allRows)
            {
                if (string.Equals(r.Source, "Antigravity CLI", StringComparison.OrdinalIgnoreCase)) continue;
                if (r.IsBusy && (appBusy == null || r.Updated > appBusy.Updated)) appBusy = r;
                else if (r.HasBackgroundTask && (appBg == null || r.Updated > appBg.Updated)) appBg = r;
                if (appRecent == null || r.Updated > appRecent.Updated) appRecent = r;
            }
            if (appBusy != null) return GetOrBuildSnapshot(snapCache, appBusy, now, false, nudgeAt);
            if (appBg != null) return GetOrBuildSnapshot(snapCache, appBg, now, false, nudgeAt);
            if (appRecent != null) return GetOrBuildSnapshot(snapCache, appRecent, now, IsSessionDone(appRecent.Id, now), nudgeAt);
            return null;
        }

        static string[] BuildCandidateList(string[] candidates, string singleTitle)
        {
            var list = new List<string>();
            if (candidates != null)
            {
                foreach (string c in candidates)
                    if (!string.IsNullOrWhiteSpace(c)) list.Add(c.Trim());
            }
            if (!string.IsNullOrWhiteSpace(singleTitle))
            {
                string st = singleTitle.Trim();
                bool dup = false;
                foreach (string existing in list)
                    if (string.Equals(existing, st, StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
                if (!dup) list.Add(st);
            }
            return list.ToArray();
        }

        internal static bool IsExplicitNewChat(string[] candidates)
        {
            if (candidates == null || candidates.Length == 0) return false;
            int limit = Math.Min(candidates.Length, 3);
            for (int i = 0; i < limit; i++)
            {
                string c = candidates[i];
                if (string.Equals(c, "New conversation", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c, "New Chat", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        internal static string MatchSessionIdForTest(string[] titles, string[] sources, string[] candidates, string preferredSource, bool appOnly)
        {
            var rows = new List<SessionRow>();
            for (int i = 0; i < titles.Length; i++)
                rows.Add(new SessionRow { Id = "s" + i, Title = titles[i], Source = sources[i] });
            SessionRow found = FindSessionForFocus(rows, candidates, preferredSource, appOnly);
            return found != null ? found.Id : null;
        }

        static SessionRow FindSessionForFocus(List<SessionRow> rows, string[] candidates, string source, bool appOnly)
        {
            if (rows.Count == 0) return null;
            if (!string.IsNullOrWhiteSpace(source))
            {
                var sourceRows = new List<SessionRow>();
                foreach (var r in rows)
                    if (string.Equals(r.Source, source, StringComparison.OrdinalIgnoreCase))
                        sourceRows.Add(r);

                if (sourceRows.Count > 0)
                {
                    var byTitle = FindSessionByCandidates(sourceRows, candidates);
                    if (byTitle != null) return byTitle;

                    SessionRow best = null;
                    foreach (var r in sourceRows)
                    {
                        if (best == null) { best = r; continue; }
                        if (r.IsBusy != best.IsBusy) { if (r.IsBusy) best = r; continue; }
                        if (r.HasBackgroundTask != best.HasBackgroundTask) { if (r.HasBackgroundTask) best = r; continue; }
                        if (r.Updated > best.Updated) best = r;
                    }
                    if (best != null) return best;
                }
            }

            if (appOnly)
            {
                var appRows = new List<SessionRow>();
                foreach (var r in rows)
                    if (!string.Equals(r.Source, "Antigravity CLI", StringComparison.OrdinalIgnoreCase))
                        appRows.Add(r);
                var appMatch = FindSessionByCandidates(appRows, candidates);
                if (appMatch != null) return appMatch;
            }

            return FindSessionByCandidates(rows, candidates);
        }

        static string NormalizeMatchTitle(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string clean = s.Trim();
            while (clean.EndsWith("...", StringComparison.Ordinal) || clean.EndsWith("…", StringComparison.Ordinal))
            {
                clean = clean.EndsWith("...", StringComparison.Ordinal)
                    ? clean.Substring(0, clean.Length - 3).TrimEnd()
                    : clean.Substring(0, clean.Length - 1).TrimEnd();
            }
            return clean.ToLowerInvariant();
        }

        static SessionRow FindSessionByCandidates(List<SessionRow> rows, string[] candidates)
        {
            if (candidates == null || candidates.Length == 0 || rows.Count == 0) return null;

            // Pass 1: exact or truncated-prefix match across ALL candidates before any partial match
            foreach (string raw in candidates)
            {
                string want = NormalizeMatchTitle(raw);
                if (want.Length < 2) continue;

                foreach (var r in rows)
                {
                    string rt = (r.Title ?? "").Trim().ToLowerInvariant();
                    if (string.IsNullOrEmpty(rt)) continue;
                    if (rt == want || (want.Length >= 6 && rt.StartsWith(want, StringComparison.Ordinal)))
                        return r;
                }
            }

            // Pass 2: distinct partial substring match (>= 4 chars) only when no candidate matched exactly
            foreach (string raw in candidates)
            {
                string want = NormalizeMatchTitle(raw);
                if (want.Length < 4) continue;

                foreach (var r in rows)
                {
                    string rt = (r.Title ?? "").Trim().ToLowerInvariant();
                    if (string.IsNullOrEmpty(rt)) continue;
                    if (rt.Contains(want) || want.Contains(rt))
                        return r;
                }
            }
            return null;
        }

        ActivitySnapshot BuildSnapshotForRow(SessionRow r, DateTime now, bool celebrateDone, DateTime nudgeAt)
        {
            TranscriptInfo info = InspectSessionFilesCached(r.BrainRoot, r.Id);
            bool stalePreSwitch = accountSwitchedUtc > DateTime.MinValue && r.Updated != DateTime.MinValue &&
                                  r.Updated.ToUniversalTime() <= accountSwitchedUtc;
            bool isQuotaEx = !stalePreSwitch && info.IsQuotaExhausted;
            bool isLowQ = !stalePreSwitch && !isQuotaEx && info.IsLowQuota;
            QuotaLimitScope limitScope = stalePreSwitch ? QuotaLimitScope.None : info.LimitScope;
            string quotaReset = stalePreSwitch ? "" : info.QuotaResetText;
            var snap = new ActivitySnapshot
            {
                SessionId = r.Id,
                SessionTitle = string.IsNullOrWhiteSpace(r.Title) ? r.Source : r.Title,
                Source = r.Source,
                IsBusy = r.IsBusy,
                HasBackgroundTask = r.HasBackgroundTask,
                HasError = stalePreSwitch ? false : info.HasError,
                IsQuotaExhausted = isQuotaEx,
                IsLowQuota = isLowQ,
                LimitScope = limitScope,
                LastModelName = MascotCore.FormatModelDisplayName(info.LastModelId),
                QuotaResetText = quotaReset,
                UpdatedAt = r.Updated,
                FocusDetail = info.FocusDetail,
                HasProgress = info.HasProgress,
                IsEstimatedProgress = info.IsEstimatedProgress,
                IsSignificantMilestone = info.IsSignificantMilestone,
                PercentDone = info.PercentDone,
                PercentLeft = info.PercentLeft,
                StepsDone = info.StepsDone,
                StepsTotal = info.StepsTotal,
                StepsInProgress = info.StepsInProgress,
                LastCompletedStepTitle = info.LastCompletedStepTitle,
                CurrentStepTitle = info.CurrentStepTitle,
            };

            // Apply visible UIA quota warning banner / state if present on this focused session
            string extQ = externalQuotaText;
            if (!string.IsNullOrEmpty(extQ))
            {
                bool qEx, qLow;
                QuotaLimitScope qScope;
                string qReset;
                if (MascotCore.ParseQuotaSignal(extQ, out qEx, out qLow, out qScope, out qReset))
                {
                    if (qEx)
                    {
                        snap.IsQuotaExhausted = true;
                        snap.IsLowQuota = false;
                    }
                    else if (qLow && !snap.IsQuotaExhausted)
                    {
                        snap.IsLowQuota = true;
                    }
                    if (qScope != QuotaLimitScope.None) snap.LimitScope = qScope;
                    if (!string.IsNullOrEmpty(qReset) && string.IsNullOrEmpty(snap.QuotaResetText))
                        snap.QuotaResetText = qReset;
                }
            }

            if (snap.IsQuotaExhausted)
            {
                snap.Mood = MascotMood.QuotaExhausted;
                snap.ActionLabel = "Usage finished";
                snap.FocusDetail = !string.IsNullOrEmpty(snap.QuotaResetText)
                    ? snap.QuotaResetText
                    : (!string.IsNullOrEmpty(snap.LastModelName) ? snap.LastModelName + " · Waiting for reset" : "Waiting for quota reset");
                return snap;
            }

            if (r.IsBusy)
            {
                snap.Mood = info.Mood == MascotMood.Done ? MascotMood.Thinking : info.Mood;
                snap.ActionLabel = !string.IsNullOrEmpty(info.ActionLabel) ? info.ActionLabel : MoodDefaultLabel(snap.Mood);
                return snap;
            }

            if (r.HasBackgroundTask)
            {
                snap.Mood = MascotMood.Background;
                snap.ActionLabel = "Done · Background task running";
                snap.FocusDetail = !string.IsNullOrEmpty(info.FocusDetail) ? info.FocusDetail : "Live server or background process active";
                if (snap.StepsDone <= 0)
                {
                    snap.StepsDone = 0;
                    snap.StepsTotal = 0;
                    snap.StepsInProgress = 0;
                    snap.HasProgress = true;
                    snap.PercentDone = 100;
                    snap.PercentLeft = 0;
                }
                else if (!snap.HasProgress)
                {
                    snap.HasProgress = true;
                    snap.PercentDone = 100;
                    snap.PercentLeft = 0;
                }
                return snap;
            }

            bool recentEnd = r.Updated > DateTime.MinValue && (now - r.Updated) < TimeSpan.FromSeconds(14);
            if ((celebrateDone || recentEnd) && info.HasError)
            {
                snap.Mood = MascotMood.Error;
                snap.ActionLabel = "Turn hit an error";
                return snap;
            }

            bool justFinished = celebrateDone || (recentEnd && info.Mood == MascotMood.Done);
            if (justFinished)
            {
                int total = info.StepsTotal;
                snap.Mood = MascotMood.Done;
                snap.ActionLabel = "Task complete!";
                snap.FocusDetail = !string.IsNullOrEmpty(info.FocusDetail) ? info.FocusDetail : "All steps finished";
                snap.HasProgress = true;
                snap.PercentDone = 100;
                snap.PercentLeft = 0;
                snap.StepsDone = total;
                snap.StepsTotal = total;
                snap.StepsInProgress = 0;
                return snap;
            }

            if (snap.IsLowQuota)
            {
                snap.Mood = MascotMood.LowUsage;
                snap.ActionLabel = MascotCore.FormatQuotaScopeLabel(snap.LimitScope);
                string modelPart = !string.IsNullOrEmpty(snap.LastModelName) ? snap.LastModelName : "";
                string resetPart = !string.IsNullOrEmpty(snap.QuotaResetText) ? snap.QuotaResetText : "";
                snap.FocusDetail = (!string.IsNullOrEmpty(modelPart) && !string.IsNullOrEmpty(resetPart))
                    ? (modelPart + " · " + resetPart)
                    : (!string.IsNullOrEmpty(resetPart) ? resetPart : (!string.IsNullOrEmpty(modelPart) ? modelPart : "Model usage approaching limit"));
                return snap;
            }

            bool sleeping = ShouldSleep(r.Updated, nudgeAt, now);
            snap.Mood = sleeping ? MascotMood.Sleeping : MascotMood.Idle;
            snap.ActionLabel = sleeping ? "Sleeping · Quiet" : "At rest · Ready";
            snap.HasProgress = false;
            snap.PercentDone = 0;
            snap.PercentLeft = 100;
            snap.StepsDone = 0;
            snap.StepsTotal = 0;
            snap.StepsInProgress = 0;
            if (string.IsNullOrEmpty(snap.FocusDetail)) snap.FocusDetail = snap.SessionTitle;
            return snap;
        }

        void RefreshAliveProcessCache()
        {
            DateTime nowUtc = DateTime.UtcNow;
            if ((nowUtc - lastProcSnapUtc).TotalSeconds < 2.5) return;
            lastProcSnapUtc = nowUtc;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
#if !NET8_0_OR_GREATER
            IntPtr snap = ProcNative.CreateToolhelp32Snapshot(ProcNative.TH32CS_SNAPPROCESS, 0);
            if (snap != IntPtr.Zero && snap != ProcNative.INVALID_HANDLE_VALUE)
            {
                try
                {
                    var pe = new ProcNative.PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(ProcNative.PROCESSENTRY32)) };
                    if (ProcNative.Process32First(snap, ref pe))
                    {
                        do
                        {
                            string exe = pe.szExeFile ?? "";
                            if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                exe = exe.Substring(0, exe.Length - 4);
                            if (exe.Length > 0) names.Add(exe);
                        }
                        while (ProcNative.Process32Next(snap, ref pe));
                    }
                }
                finally { ProcNative.CloseHandle(snap); }
                cachedAliveProcNames = names;
                return;
            }
#endif
            try
            {
                var all = Process.GetProcesses();
                for (int i = 0; i < all.Length; i++)
                {
                    try { names.Add(all[i].ProcessName); }
                    catch { }
                    finally { all[i].Dispose(); }
                }
                cachedAliveProcNames = names;
            }
            catch { }
        }

        bool AnyProcessAlive(string[] names)
        {
            var alive = cachedAliveProcNames;
            for (int i = 0; i < names.Length; i++)
            {
                if (alive.Contains(names[i])) return true;
            }
            return false;
        }

        static bool IsSessionActuallyActive(SessionRow r, bool hostRunning, DateTime now)
        {
            string transcript = Path.Combine(r.BrainRoot, r.Id, ".system_generated", "logs", "transcript.jsonl");
            DateTime fileWrite = DateTime.MinValue;
            try
            {
                if (File.Exists(transcript))
                    fileWrite = File.GetLastWriteTime(transcript);
            }
            catch { }

            DateTime newest = r.Updated > fileWrite ? r.Updated : fileWrite;
            if (!hostRunning && (newest == DateTime.MinValue || (now - newest) > TimeSpan.FromMinutes(2)))
                return false;
            if (newest > DateTime.MinValue && (now - newest) > StaleBusyCutoff)
                return false;
            return true;
        }

        static void ReadFileStamp(string path, out long ticks, out long length)
        {
            ticks = 0;
            length = -1;
            try
            {
                var fi = new FileInfo(path);
                if (fi.Exists)
                {
                    ticks = fi.LastWriteTimeUtc.Ticks;
                    length = fi.Length;
                }
            }
            catch { }
        }

        internal TranscriptInfo InspectSessionFilesCached(string brainRoot, string sessionId)
        {
            string brainDir = Path.Combine(brainRoot, sessionId);
            string transcriptPath = Path.Combine(brainDir, ".system_generated", "logs", "transcript.jsonl");
            string taskPath = Path.Combine(brainDir, "task.md");

            long tTicks, tLen, mTicks, mLen;
            ReadFileStamp(transcriptPath, out tTicks, out tLen);
            ReadFileStamp(taskPath, out mTicks, out mLen);

            string cacheKey = brainRoot + "|" + sessionId;
            CachedTranscriptEntry cached;
            if (transcriptCache.TryGetValue(cacheKey, out cached) &&
                cached.TranscriptTicks == tTicks && cached.TranscriptLen == tLen &&
                cached.TaskTicks == mTicks && cached.TaskLen == mLen)
            {
                return cached.Info;
            }

            TranscriptInfo parsed = InspectSessionFiles(brainRoot, sessionId);
            if (transcriptCache.Count > 64)
                transcriptCache.Clear();
            transcriptCache[cacheKey] = new CachedTranscriptEntry
            {
                TranscriptTicks = tTicks,
                TranscriptLen = tLen,
                TaskTicks = mTicks,
                TaskLen = mLen,
                Info = parsed
            };
            return parsed;
        }

        static TranscriptInfo InspectSessionFiles(string brainRoot, string sessionId)
        {
            string brainDir = Path.Combine(brainRoot, sessionId);
            string transcriptPath = Path.Combine(brainDir, ".system_generated", "logs", "transcript.jsonl");
            TranscriptInfo info = ParseTranscriptTail(transcriptPath);
            if (info.StepsTotal == 0)
            {
                string taskMd = Path.Combine(brainDir, "task.md");
                if (File.Exists(taskMd))
                    ParseTaskMarkdown(taskMd, info);
            }
            if (info.StepsTotal == 0 && info.TurnToolCount >= 0 && info.HasTurnActivity)
                ApplyEstimatedTurnProgress(info);
            return info;
        }

        // ---- Transcript & Accurate Progress Parsing ----

        public class TranscriptInfo
        {
            public MascotMood Mood = MascotMood.Thinking;
            public string ActionLabel = "";
            public string FocusDetail = "";
            public string LastModelId = "";
            public bool HasError;
            public bool IsLowQuota;
            public bool IsQuotaExhausted;
            public QuotaLimitScope LimitScope = QuotaLimitScope.None;
            public string QuotaResetText = "";
            public bool HasProgress;
            public bool IsEstimatedProgress;
            public bool IsSignificantMilestone;
            public int PercentDone;
            public int PercentLeft = 100;
            public int StepsDone;
            public int StepsTotal;
            public int StepsInProgress;
            public string LastCompletedStepTitle = "";
            public string CurrentStepTitle = "";
            public bool HasTurnActivity;
            public int TurnToolCount;
            public bool TurnHasEdits;
            public bool TurnHasCommands;
            public bool TurnHasFinalText;
        }

        public static TranscriptInfo ParseTranscriptTail(string filePath)
        {
            var info = new TranscriptInfo();
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return info;

            string[] lines;
            try
            {
                using (var f = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long start = Math.Max(0, f.Length - TailBytes);
                    f.Seek(start, SeekOrigin.Begin);
                    var buf = new byte[f.Length - start];
                    int got = f.Read(buf, 0, buf.Length);
                    lines = Encoding.UTF8.GetString(buf, 0, got).Split('\n');
                }
            }
            catch { return info; }

            return ParseTranscriptLines(lines);
        }

        public static TranscriptInfo ParseTranscriptLines(string[] lines)
        {
            var info = new TranscriptInfo();
            if (lines == null || lines.Length == 0) return info;

            bool foundMood = false;
            bool foundSteps = false;
            bool foundFocus = false;
            bool sawTurnOutcome = false;
            bool sawUserInput = false;

            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                bool needTurnCount = !foundSteps && !sawUserInput;
                if (foundMood && !needTurnCount && line.IndexOf("update_steps", StringComparison.Ordinal) < 0 && line.IndexOf("update_focus", StringComparison.Ordinal) < 0)
                    continue;

                Dictionary<string, object> d;
                try { d = Json.ParseObject(line); } catch { continue; }
                if (d == null) continue;

                string type = Json.Str(d, "type");
                if (type == "PLANNER_RESPONSE")
                {
                    if (string.IsNullOrEmpty(info.LastModelId))
                    {
                        string model = Json.Str(d, "model");
                        if (!string.IsNullOrWhiteSpace(model)) info.LastModelId = model;
                    }

                    string status = Json.Str(d, "status");
                    string errText = Json.Str(d, "error");
                    if (!sawTurnOutcome)
                    {
                        sawTurnOutcome = true;
                        if (status == "ERROR" || !string.IsNullOrEmpty(errText))
                        {
                            info.HasError = true;
                            bool qEx, qLow;
                            QuotaLimitScope qScope;
                            string qReset;
                            if (MascotCore.ParseQuotaSignal(errText, out qEx, out qLow, out qScope, out qReset))
                            {
                                if (qEx) { info.IsQuotaExhausted = true; info.IsLowQuota = false; }
                                else if (qLow && !info.IsQuotaExhausted) info.IsLowQuota = true;
                                if (qScope != QuotaLimitScope.None) info.LimitScope = qScope;
                                if (!string.IsNullOrEmpty(qReset)) info.QuotaResetText = qReset;
                            }
                        }
                    }

                    bool responseHasTools = false;
                    object toolCallsObj;
                    if (d.TryGetValue("tool_calls", out toolCallsObj) && toolCallsObj is IEnumerable && !(toolCallsObj is string))
                    {
                        var calls = new List<Dictionary<string, object>>();
                        foreach (object o in (IEnumerable)toolCallsObj)
                        {
                            var tc = o as Dictionary<string, object>;
                            if (tc != null) calls.Add(tc);
                        }

                        for (int j = calls.Count - 1; j >= 0; j--)
                        {
                            var tc = calls[j];
                            string name = Json.Str(tc, "name");
                            var args = Json.Obj(tc, "args");

                            if (!foundSteps && name == "update_steps" && args != null)
                            {
                                if (TryApplyStepsArg(args, info))
                                    foundSteps = true;
                            }
                            else if (!foundFocus && name == "update_focus" && args != null)
                            {
                                string focus = Unquote(Json.Str(args, "focus"));
                                if (!string.IsNullOrWhiteSpace(focus))
                                {
                                    info.FocusDetail = focus;
                                    foundFocus = true;
                                }
                            }
                            else if (!string.IsNullOrEmpty(name) && name != "update_focus" && name != "update_steps")
                            {
                                responseHasTools = true;
                                if (!sawUserInput)
                                {
                                    info.HasTurnActivity = true;
                                    info.TurnToolCount++;
                                    MascotMood tm = MoodForTool(name);
                                    if (tm == MascotMood.Working) info.TurnHasEdits = true;
                                    if (tm == MascotMood.Terminal) info.TurnHasCommands = true;
                                }
                                if (!foundMood)
                                {
                                    info.Mood = MoodForTool(name);
                                    info.ActionLabel = DescribeTool(name, args);
                                    foundMood = true;
                                }
                            }
                        }
                    }

                    string content = Json.Str(d, "content");
                    if (!sawUserInput && !responseHasTools && !string.IsNullOrWhiteSpace(content))
                    {
                        info.HasTurnActivity = true;
                        info.TurnHasFinalText = true;
                    }

                    if (!foundMood)
                    {
                        if (status == "DONE")
                        {
                            info.Mood = MascotMood.Done;
                            info.ActionLabel = "Task complete!";
                        }
                        else if (!string.IsNullOrWhiteSpace(content))
                        {
                            info.Mood = MascotMood.Typing;
                            info.ActionLabel = "Writing response...";
                        }
                        else
                        {
                            info.Mood = MascotMood.Thinking;
                            info.ActionLabel = "Thinking...";
                        }
                        info.HasTurnActivity = true;
                        foundMood = true;
                    }
                }
                else if (type == "USER_INPUT")
                {
                    sawUserInput = true;
                    if (!foundMood)
                    {
                        info.Mood = MascotMood.Thinking;
                        info.ActionLabel = "Thinking...";
                        info.HasTurnActivity = true;
                        foundMood = true;
                    }
                }
                else if (type == "GENERIC" && !sawTurnOutcome)
                {
                    string genErr = Json.Str(d, "error");
                    string genStatus = Json.Str(d, "status");
                    if (genStatus == "ERROR" || !string.IsNullOrEmpty(genErr))
                    {
                        sawTurnOutcome = true;
                        info.HasError = true;
                        bool qEx, qLow;
                        QuotaLimitScope qScope;
                        string qReset;
                        if (MascotCore.ParseQuotaSignal(genErr, out qEx, out qLow, out qScope, out qReset))
                        {
                            if (qEx) { info.IsQuotaExhausted = true; info.IsLowQuota = false; }
                            else if (qLow && !info.IsQuotaExhausted) info.IsLowQuota = true;
                            if (qScope != QuotaLimitScope.None) info.LimitScope = qScope;
                            if (!string.IsNullOrEmpty(qReset)) info.QuotaResetText = qReset;
                        }
                    }
                }
                // Note: non-error type == "GENERIC" entries are tool-result echoes following PLANNER_RESPONSE;
                // skip them so we resolve the actual tool mood (Working, Reading, Terminal, etc.).

                if (foundMood && foundSteps && foundFocus) break;
                if (foundMood && sawUserInput && foundFocus) break;
            }

            if (!foundSteps && info.StepsTotal == 0 && info.HasTurnActivity)
                ApplyEstimatedTurnProgress(info);

            return info;
        }

        public static void ApplyEstimatedTurnProgress(TranscriptInfo info)
        {
            if (info == null || info.StepsTotal > 0 || !info.HasTurnActivity) return;

            int pct;
            if (info.Mood == MascotMood.Done)
            {
                pct = 100;
            }
            else if (info.TurnHasFinalText || info.Mood == MascotMood.Typing || info.Mood == MascotMood.Speaking)
            {
                pct = Math.Min(92, 80 + Math.Min(12, info.TurnToolCount * 2));
            }
            else if (info.TurnHasCommands || info.Mood == MascotMood.Terminal)
            {
                pct = Math.Min(88, 56 + Math.Min(32, info.TurnToolCount * 5));
            }
            else if (info.TurnHasEdits || info.Mood == MascotMood.Working || info.Mood == MascotMood.Delegating)
            {
                pct = Math.Min(84, 46 + Math.Min(38, info.TurnToolCount * 6));
            }
            else if (info.TurnToolCount > 0)
            {
                pct = Math.Min(65, 22 + info.TurnToolCount * 8);
            }
            else
            {
                pct = 18;
            }

            info.HasProgress = true;
            info.IsEstimatedProgress = true;
            info.PercentDone = Math.Max(0, Math.Min(100, pct));
            info.PercentLeft = 100 - info.PercentDone;
            bool majorWork = info.TurnHasEdits || info.TurnHasCommands || info.TurnHasFinalText || info.TurnToolCount >= 3 || info.Mood == MascotMood.Done;
            info.IsSignificantMilestone = majorWork && info.PercentDone >= 45;
            if (info.IsSignificantMilestone && string.IsNullOrEmpty(info.LastCompletedStepTitle))
            {
                if (info.Mood == MascotMood.Done || info.TurnHasFinalText) info.LastCompletedStepTitle = "Final response prepared";
                else if (info.TurnHasCommands || info.Mood == MascotMood.Terminal) info.LastCompletedStepTitle = "Command execution complete";
                else if (info.TurnHasEdits || info.Mood == MascotMood.Working || info.Mood == MascotMood.Delegating) info.LastCompletedStepTitle = "Implementation edits applied";
                else info.LastCompletedStepTitle = !string.IsNullOrEmpty(info.FocusDetail) ? info.FocusDetail : "Major progress checkpoint";
            }
        }

        static bool HasMajorStepKeyword(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return false;
            string t = title.ToLowerInvariant();
            string[] keys = { "implement", "build", "refactor", "migrate", "deploy", "release", "test", "verify", "fix", "design", "architect", "integrate", "complete", "finalize", "publish", "create", "setup", "update", "finish", "push" };
            for (int i = 0; i < keys.Length; i++)
                if (t.IndexOf(keys[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        public static bool IsSignificantChecklistStep(int done, int total, string completedTitle)
        {
            if (done <= 0 || total <= 0) return false;
            if (total <= 4 || done >= total) return true;
            if ((100.0 / total) >= 20.0) return true;
            return HasMajorStepKeyword(completedTitle);
        }

        static bool TryApplyStepsArg(Dictionary<string, object> args, TranscriptInfo info)
        {
            object stepsObj;
            if (!args.TryGetValue("steps", out stepsObj) || stepsObj == null) return false;

            IEnumerable stepsList = stepsObj as IEnumerable;
            if (stepsObj is string)
            {
                string raw = Unquote((string)stepsObj);
                try { stepsList = Json.Parse(raw) as IEnumerable; }
                catch { return false; }
            }
            if (stepsList == null) return false;

            int total = 0, done = 0, inProgress = 0;
            string currentTitle = "";
            string lastDoneTitle = "";
            string firstPendingTitle = "";
            foreach (object item in stepsList)
            {
                var step = item as Dictionary<string, object>;
                if (step == null) continue;
                total++;
                string st = Json.Str(step, "status").ToLowerInvariant();
                string title = Json.Str(step, "title");
                if (st == "done" || st == "skipped")
                {
                    done++;
                    if (st == "done" && !string.IsNullOrWhiteSpace(title)) lastDoneTitle = title.Trim();
                }
                else if (st == "in_progress")
                {
                    inProgress++;
                    if (string.IsNullOrEmpty(currentTitle) && !string.IsNullOrWhiteSpace(title)) currentTitle = title.Trim();
                }
                else if (st == "pending")
                {
                    if (string.IsNullOrEmpty(firstPendingTitle) && !string.IsNullOrWhiteSpace(title)) firstPendingTitle = title.Trim();
                }
            }

            if (total <= 0) return false;
            info.HasProgress = true;
            info.IsEstimatedProgress = false;
            info.StepsDone = done;
            info.StepsTotal = total;
            info.StepsInProgress = inProgress;
            info.LastCompletedStepTitle = lastDoneTitle;
            info.CurrentStepTitle = !string.IsNullOrEmpty(currentTitle) ? currentTitle : firstPendingTitle;
            info.IsSignificantMilestone = IsSignificantChecklistStep(done, total, lastDoneTitle);

            int pct = done >= total ? 100 : (int)Math.Round(done * 100.0 / total);
            info.PercentDone = Math.Max(0, Math.Min(100, pct));
            info.PercentLeft = 100 - info.PercentDone;
            if (string.IsNullOrEmpty(info.FocusDetail) && !string.IsNullOrEmpty(currentTitle))
                info.FocusDetail = currentTitle;
            return true;
        }

        public static void ParseTaskMarkdown(string filePath, TranscriptInfo info)
        {
            try
            {
                string[] lines = File.ReadAllLines(filePath);
                int total = 0, done = 0, active = 0;
                string activeTitle = "";
                string lastDoneTitle = "";
                string firstPendingTitle = "";
                foreach (string raw in lines)
                {
                    string s = raw.TrimStart();
                    if (s.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase))
                    {
                        total++; done++;
                        string t = s.Substring(6).Trim();
                        if (!string.IsNullOrEmpty(t)) lastDoneTitle = t;
                    }
                    else if (s.StartsWith("- [/] ", StringComparison.Ordinal))
                    {
                        total++; active++;
                        if (string.IsNullOrEmpty(activeTitle)) activeTitle = s.Substring(6).Trim();
                    }
                    else if (s.StartsWith("- [ ] ", StringComparison.Ordinal))
                    {
                        total++;
                        if (string.IsNullOrEmpty(firstPendingTitle)) firstPendingTitle = s.Substring(6).Trim();
                    }
                }
                if (total <= 0) return;
                info.HasProgress = true;
                info.IsEstimatedProgress = false;
                info.StepsDone = done;
                info.StepsTotal = total;
                info.StepsInProgress = active;
                info.LastCompletedStepTitle = lastDoneTitle;
                info.CurrentStepTitle = !string.IsNullOrEmpty(activeTitle) ? activeTitle : firstPendingTitle;
                info.IsSignificantMilestone = IsSignificantChecklistStep(done, total, lastDoneTitle);
                int pct = done >= total ? 100 : (int)Math.Round(done * 100.0 / total);
                info.PercentDone = Math.Max(0, Math.Min(100, pct));
                info.PercentLeft = 100 - info.PercentDone;
                if (string.IsNullOrEmpty(info.FocusDetail) && !string.IsNullOrEmpty(activeTitle))
                    info.FocusDetail = activeTitle;
            }
            catch { }
        }

        void RefreshAccountState()
        {
            DateTime nowUtc = DateTime.UtcNow;
            if ((nowUtc - lastAccountProbeUtc).TotalSeconds < 10.0) return;
            lastAccountProbeUtc = nowUtc;

            try
            {
                string stamp = ComputeAccountFilesStamp();
                if (!string.IsNullOrEmpty(lastAccountSignature) && string.Equals(stamp, lastAccountFilesStamp, StringComparison.Ordinal))
                    return;
                lastAccountFilesStamp = stamp;

                string sig = ComputeActiveAccountSignature();
                if (string.IsNullOrEmpty(sig)) return;

                string statePath = Path.Combine(PetSettings.DataDir, "account_state.txt");
                if (string.IsNullOrEmpty(lastAccountSignature) && File.Exists(statePath))
                {
                    string saved = File.ReadAllText(statePath).Trim();
                    int sep = saved.IndexOf('|');
                    if (sep > 0)
                    {
                        lastAccountSignature = saved.Substring(0, sep);
                        long ticks;
                        if (long.TryParse(saved.Substring(sep + 1), out ticks) && ticks > 0)
                            accountSwitchedUtc = new DateTime(ticks, DateTimeKind.Utc);
                    }
                }

                if (string.IsNullOrEmpty(lastAccountSignature))
                {
                    lastAccountSignature = sig;
                    SaveAccountState(statePath, sig, accountSwitchedUtc);
                    return;
                }

                if (!string.Equals(lastAccountSignature, sig, StringComparison.Ordinal))
                {
                    lastAccountSignature = sig;
                    accountSwitchedUtc = nowUtc;
                    externalQuotaText = "";
                    Interlocked.Increment(ref accountSwitchedEpoch);
                    SaveAccountState(statePath, sig, accountSwitchedUtc);
                }
            }
            catch { }
        }

        static void SaveAccountState(string statePath, string sig, DateTime switchedUtc)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(statePath));
                File.WriteAllText(statePath, sig + "|" + switchedUtc.Ticks);
            }
            catch { }
        }

        static string ComputeAccountFilesStamp()
        {
            var sb = new StringBuilder(128);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string[] folders = { "Antigravity", "Antigravity IDE" };
            for (int i = 0; i < folders.Length; i++)
            {
                string baseDir = Path.Combine(appData, folders[i]);
                long t1, l1, t2, l2;
                ReadFileStamp(Path.Combine(baseDir, "app_storage.json"), out t1, out l1);
                ReadFileStamp(Path.Combine(baseDir, "credential-user-scope"), out t2, out l2);
                sb.Append(t1).Append(':').Append(l1).Append('|').Append(t2).Append(':').Append(l2).Append(';');
            }
            return sb.ToString();
        }

        internal static string ComputeActiveAccountSignature()
        {
            try
            {
                var sb = new StringBuilder();
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string[] folders = { "Antigravity", "Antigravity IDE" };
                for (int i = 0; i < folders.Length; i++)
                {
                    string baseDir = Path.Combine(appData, folders[i]);
                    string storagePath = Path.Combine(baseDir, "app_storage.json");
                    if (File.Exists(storagePath))
                    {
                        try
                        {
                            string raw = File.ReadAllText(storagePath);
                            var obj = Json.ParseObject(raw);
                            string user = obj != null ? Json.Str(obj, "agy.onboarding.lastLoginUsername") : "";
                            if (!string.IsNullOrEmpty(user)) sb.Append(folders[i]).Append(':').Append(user).Append(';');
                        }
                        catch { }
                    }
                    string credPath = Path.Combine(baseDir, "credential-user-scope");
                    if (File.Exists(credPath))
                    {
                        try
                        {
                            byte[] bytes = File.ReadAllBytes(credPath);
                            using (var sha = SHA256.Create())
                                sb.Append(folders[i]).Append(".cred=").Append(Convert.ToBase64String(sha.ComputeHash(bytes))).Append(';');
                        }
                        catch { }
                    }
                }
                string combined = sb.ToString();
                if (string.IsNullOrEmpty(combined)) return "";
                using (var sha = SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(combined))).Replace("-", "");
            }
            catch { return ""; }
        }

        public static MascotMood MoodForTool(string tool)
        {
            if (string.IsNullOrEmpty(tool)) return MascotMood.Working;
            string lower = tool.ToLowerInvariant();
            if (lower == "invoke_subagent" || lower == "swarm" || lower == "run_workflow" || lower == "define_subagent")
                return MascotMood.Delegating;
            if (lower == "run_command" || lower.Contains("terminal") || lower.Contains("shell") || lower.Contains("exec") || lower.Contains("command"))
                return MascotMood.Terminal;
            if (lower.Contains("browser") || lower.Contains("navigate") || lower.Contains("screenshot") || lower.Contains("click") || lower.Contains("devtools"))
                return MascotMood.Browsing;
            if (lower.Contains("search") || lower.Contains("fetch") || lower.Contains("marketplace") || lower.Contains("find_"))
                return MascotMood.Searching;
            if (lower.Contains("read") || lower.Contains("glob") || lower.Contains("grep") || lower.Contains("list") || lower.Contains("resource") || lower.StartsWith("view_", StringComparison.Ordinal))
                return MascotMood.Reading;
            if (lower.Contains("question") || lower.Contains("ask"))
                return MascotMood.Question;
            if (lower.Contains("alert") || lower.Contains("error"))
                return MascotMood.Alert;
            if (lower.Contains("edit") || lower.Contains("write") || lower.Contains("replace"))
                return MascotMood.Working;
            return MascotMood.Working;
        }

        public static string DescribeTool(string tool, Dictionary<string, object> args)
        {
            string lower = (tool ?? "").ToLowerInvariant();
            string path = "";
            if (args != null)
            {
                path = Unquote(Json.Str(args, "Path"));
                if (string.IsNullOrEmpty(path)) path = Unquote(Json.Str(args, "TargetFile"));
                if (string.IsNullOrEmpty(path)) path = Unquote(Json.Str(args, "AbsolutePath"));
            }
            string file = !string.IsNullOrEmpty(path) ? Path.GetFileName(path) : "";

            if (lower == "read_file" || lower.StartsWith("view_", StringComparison.Ordinal)) return !string.IsNullOrEmpty(file) ? "Reading " + file : "Reading files";
            if (lower == "edit_file" || lower.Contains("replace")) return !string.IsNullOrEmpty(file) ? "Editing " + file : "Editing code";
            if (lower == "write_file" || lower == "write_to_file") return !string.IsNullOrEmpty(file) ? "Writing " + file : "Writing file";
            if (lower == "run_command" || lower.Contains("command"))
            {
                string summary = args != null ? Unquote(Json.Str(args, "toolSummary")) : "";
                return !string.IsNullOrEmpty(summary) ? summary : "Running terminal command";
            }
            if (lower.Contains("browser") || lower.Contains("navigate")) return "Browsing web page";
            if (lower.Contains("search") || lower.Contains("find_")) return "Searching...";
            if (lower.Contains("question") || lower.Contains("ask")) return "Waiting for your answer";
            if (lower.Contains("subagent")) return "Coordinating subagent";
            return MoodDefaultLabel(MoodForTool(tool));
        }

        public static string MoodDefaultLabel(MascotMood mood)
        {
            switch (mood)
            {
                case MascotMood.Idle: return "At rest · Ready";
                case MascotMood.Sleeping: return "Sleeping · Quiet";
                case MascotMood.Listening: return "Listening to you";
                case MascotMood.Thinking: return "Thinking...";
                case MascotMood.Speaking: return "Speaking";
                case MascotMood.Typing: return "Typing...";
                case MascotMood.Searching: return "Searching...";
                case MascotMood.Reading: return "Reading code";
                case MascotMood.Working: return "Editing files";
                case MascotMood.Terminal: return "Running command";
                case MascotMood.Browsing: return "Browsing live site";
                case MascotMood.Delegating: return "Delegating to subagents";
                case MascotMood.Multitasking: return "Multitasking sessions";
                case MascotMood.Background: return "Done · Server running";
                case MascotMood.Alert: return "Needs approval";
                case MascotMood.Question: return "Asking a question";
                case MascotMood.Done: return "Task complete!";
                case MascotMood.LowUsage: return "5-hour & weekly usage low";
                case MascotMood.QuotaExhausted: return "Usage finished · Resets in 2h 15m";
                case MascotMood.Error: return "Step hit an error";
                default: return "Working...";
            }
        }

        static string Unquote(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
            {
                try { var parsed = Json.Parse(s) as string; if (parsed != null) return parsed; } catch { }
                return s.Substring(1, s.Length - 2);
            }
            return s;
        }

        class SessionRow
        {
            public string Source, BrainRoot, Id, Title;
            public bool RawRunning, NotFullyIdle;
            public bool IsBusy, HasBackgroundTask;
            public DateTime Updated;
        }

        const string RecentSessionsFilteredSql =
            "SELECT conversation_id, title, status, not_fully_idle, last_modified_time " +
            "FROM conversation_summaries WHERE killed = 0 " +
            "AND (parent_conversation_id IS NULL OR parent_conversation_id = '') " +
            "AND (nesting_depth IS NULL OR nesting_depth = 0) " +
            "AND (agent_name IS NULL OR agent_name = '') " +
            "ORDER BY last_modified_time DESC LIMIT 40;";

        const string RecentSessionsFallbackSql =
            "SELECT conversation_id, title, status, not_fully_idle, last_modified_time " +
            "FROM conversation_summaries WHERE killed = 0 ORDER BY last_modified_time DESC LIMIT 40;";

        List<SessionRow> QueryRecentSessionsCached(string source, string dbPath, string brainRoot)
        {
            long dbTicks, dbLen, walTicks, walLen;
            ReadFileStamp(dbPath, out dbTicks, out dbLen);
            ReadFileStamp(dbPath + "-wal", out walTicks, out walLen);
            DateTime nowUtc = DateTime.UtcNow;

            CachedDbEntry cached;
            if (dbCache.TryGetValue(dbPath, out cached) &&
                cached.DbTicks == dbTicks && cached.DbLen == dbLen &&
                cached.WalTicks == walTicks && cached.WalLen == walLen &&
                (nowUtc - cached.LoadedUtc).TotalSeconds < 5.0)
            {
                return cached.Rows;
            }

            var fresh = QueryRecentSessions(source, dbPath, brainRoot);
            dbCache[dbPath] = new CachedDbEntry
            {
                DbTicks = dbTicks,
                DbLen = dbLen,
                WalTicks = walTicks,
                WalLen = walLen,
                LoadedUtc = nowUtc,
                Rows = fresh
            };
            return fresh;
        }

        static List<SessionRow> QueryRecentSessions(string source, string dbPath, string brainRoot)
        {
            var list = new List<SessionRow>();
#if NET8_0_OR_GREATER
            try
            {
                using (var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + dbPath + ";Mode=ReadOnly"))
                {
                    conn.Open();
                    Microsoft.Data.Sqlite.SqliteDataReader reader = null;
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = RecentSessionsFilteredSql;
                        try { reader = cmd.ExecuteReader(); }
                        catch
                        {
                            cmd.CommandText = RecentSessionsFallbackSql;
                            reader = cmd.ExecuteReader();
                        }
                        using (reader)
                        {
                            while (reader.Read())
                            {
                                string id = reader.IsDBNull(0) ? "" : reader.GetString(0);
                                if (string.IsNullOrEmpty(id)) continue;
                                string title = reader.IsDBNull(1) ? "" : reader.GetString(1);
                                string rawStatus = reader.IsDBNull(2) ? "" : reader.GetString(2);
                                int notIdle = reader.IsDBNull(3) ? 0 : reader.GetInt32(3);
                                string lastModStr = reader.IsDBNull(4) ? "" : reader.GetString(4);

                                DateTime updated = DateTime.MinValue;
                                if (!string.IsNullOrEmpty(lastModStr))
                                {
                                    DateTime parsed;
                                    if (DateTime.TryParse(lastModStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed))
                                        updated = parsed.ToLocalTime();
                                }

                                list.Add(new SessionRow
                                {
                                    Source = source,
                                    BrainRoot = brainRoot,
                                    Id = id,
                                    Title = title,
                                    RawRunning = rawStatus == "CASCADE_RUN_STATUS_RUNNING",
                                    NotFullyIdle = notIdle == 1,
                                    Updated = updated
                                });
                            }
                        }
                    }
                }
            }
            catch { }
#else
            IntPtr db;
            byte[] pathBytes = Encoding.UTF8.GetBytes(dbPath + "\0");
            if (SqliteNative.Open(pathBytes, out db, SqliteNative.SQLITE_OPEN_READONLY, IntPtr.Zero) != SqliteNative.SQLITE_OK)
                return list;

            try
            {
                byte[] sqlBytes = Encoding.UTF8.GetBytes(RecentSessionsFilteredSql + "\0");
                IntPtr stmt;
                if (SqliteNative.Prepare(db, sqlBytes, sqlBytes.Length, out stmt, IntPtr.Zero) != SqliteNative.SQLITE_OK)
                {
                    sqlBytes = Encoding.UTF8.GetBytes(RecentSessionsFallbackSql + "\0");
                    if (SqliteNative.Prepare(db, sqlBytes, sqlBytes.Length, out stmt, IntPtr.Zero) != SqliteNative.SQLITE_OK)
                        return list;
                }

                try
                {
                    while (SqliteNative.Step(stmt) == SqliteNative.SQLITE_ROW)
                    {
                        string id = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 0));
                        if (string.IsNullOrEmpty(id)) continue;
                        string title = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 1));
                        string rawStatus = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 2));
                        int notIdle = SqliteNative.ColumnInt(stmt, 3);
                        string lastModStr = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 4));

                        DateTime updated = DateTime.MinValue;
                        if (!string.IsNullOrEmpty(lastModStr))
                        {
                            DateTime parsed;
                            if (DateTime.TryParse(lastModStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed))
                                updated = parsed.ToLocalTime();
                        }

                        list.Add(new SessionRow
                        {
                            Source = source,
                            BrainRoot = brainRoot,
                            Id = id,
                            Title = title,
                            RawRunning = rawStatus == "CASCADE_RUN_STATUS_RUNNING",
                            NotFullyIdle = notIdle == 1,
                            Updated = updated
                        });
                    }
                }
                finally { SqliteNative.Finalize(stmt); }
            }
            finally { SqliteNative.Close(db); }
#endif
            return list;
        }

#if !NET8_0_OR_GREATER
        static class ProcNative
        {
            public const uint TH32CS_SNAPPROCESS = 0x00000002;
            public static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
            public struct PROCESSENTRY32
            {
                public uint dwSize, cntUsage, th32ProcessID;
                public IntPtr th32DefaultHeapID;
                public uint th32ModuleID, cntThreads, th32ParentProcessID;
                public int pcPriClassBase;
                public uint dwFlags;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
                public string szExeFile;
            }

            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
            [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
            public static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
            [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
            public static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern bool CloseHandle(IntPtr hObject);
        }

        static class SqliteNative
        {
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_open_v2", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Open(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_prepare_v2", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Prepare(IntPtr db, byte[] sql, int numBytes, out IntPtr stmt, IntPtr pzTail);
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_step", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Step(IntPtr stmt);
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_column_text", CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr ColumnText(IntPtr stmt, int col);
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_column_int", CallingConvention = CallingConvention.Cdecl)]
            public static extern int ColumnInt(IntPtr stmt, int col);
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_finalize", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Finalize(IntPtr stmt);
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_close", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Close(IntPtr db);

            public const int SQLITE_OK = 0;
            public const int SQLITE_ROW = 100;
            public const int SQLITE_OPEN_READONLY = 1;

            public static string Utf8String(IntPtr ptr)
            {
                if (ptr == IntPtr.Zero) return "";
                int len = 0;
                while (Marshal.ReadByte(ptr, len) != 0) len++;
                if (len == 0) return "";
                byte[] bytes = new byte[len];
                Marshal.Copy(ptr, bytes, 0, len);
                return Encoding.UTF8.GetString(bytes);
            }
        }
#endif
    }
}
