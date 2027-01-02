using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace AgyPet
{
    // Coordinates lightweight GSMTC polling, local lyric pack hot-reloading, and LRCLIB fallback.
    // Keeps RAM overhead ~0.5-2 MB with zero resident external processes.
    sealed class LyricsService : IDisposable
    {
        readonly GsmtcMediaProbe gsmtc = new GsmtcMediaProbe();
        readonly LrclibClient lrclib = new LrclibClient();
        readonly WasapiBassMonitor bassMonitor = new WasapiBassMonitor();
        readonly object stateLock = new object();
        readonly ManualResetEvent wakeEvent = new ManualResetEvent(false);

        volatile bool enabled;
        volatile bool disposed;
        volatile bool forceReload;
        Thread worker;

        List<LyricPackEntry> packIndex = new List<LyricPackEntry>();
        string lastDirStamp = "";
        DateTime lastDirCheckUtc = DateTime.MinValue;

        MediaSnapshot currentSnap;
        string activeTrackKey = "";
        LyricCue[] activeCues = new LyricCue[0];
        double activeOffsetMs;
        string activeSource = "";
        string activeSourceDetail = "";
        int trackGeneration;
        internal struct DurationResolveState
        {
            public DateTime FirstSeenUtc;
            public double ResolvedDurSec;
            public bool PendingInitial;
            public bool ResolvedWithUnknownDur;
            public int ShiftResolveCount;
            public double PendingShiftDurSec;
            public DateTime PendingShiftSinceUtc;
            public double LastObservedDurSec;
            public int MonotonicUpSteps;
            public bool SuppressLiveDvr;

            public void Reset(DateTime nowUtc)
            {
                FirstSeenUtc = nowUtc;
                ResolvedDurSec = -1.0;
                PendingInitial = false;
                ResolvedWithUnknownDur = false;
                ShiftResolveCount = 0;
                PendingShiftDurSec = -1.0;
                PendingShiftSinceUtc = DateTime.MinValue;
                LastObservedDurSec = -1.0;
                MonotonicUpSteps = 0;
                SuppressLiveDvr = false;
            }
        }

        internal static bool EvaluateDurationResolve(ref DurationResolveState st, double dur, DateTime nowUtc, bool isTrackChange, out bool isPendingWait)
        {
            isPendingWait = false;
            if (isTrackChange)
            {
                st.Reset(nowUtc);
                st.LastObservedDurSec = dur;
                if (dur >= 15.0)
                {
                    st.ResolvedDurSec = dur;
                    return true;
                }
                st.PendingInitial = true;
                isPendingWait = true;
                return false;
            }

            // Detect steady monotonic positive DVR growth (e.g. live stream duration ticking upward every poll).
            if (st.LastObservedDurSec >= 15.0 && dur >= 15.0)
            {
                double step = dur - st.LastObservedDurSec;
                if (step > 0.05 && step <= 5.0)
                {
                    st.MonotonicUpSteps++;
                    if (st.MonotonicUpSteps >= 3)
                        st.SuppressLiveDvr = true;
                }
                else if (step < -0.5 || step > 5.0)
                {
                    st.MonotonicUpSteps = 0;
                    st.SuppressLiveDvr = false;
                }
            }
            st.LastObservedDurSec = dur;

            // Keep initial duration arrival (< 15s -> >= 15s) immediate.
            if (dur >= 15.0 && st.ResolvedDurSec < 15.0)
            {
                st.PendingInitial = false;
                st.PendingShiftDurSec = -1.0;
                st.PendingShiftSinceUtc = DateTime.MinValue;
                st.ResolvedDurSec = dur;
                return true;
            }

            // Single-shot non-cached fallback lookup only if duration stays < 15s past 2.0s.
            if (st.PendingInitial)
            {
                double waitedMs = st.FirstSeenUtc > DateTime.MinValue ? (nowUtc - st.FirstSeenUtc).TotalMilliseconds : 0.0;
                if (waitedMs >= 2000.0 && !st.ResolvedWithUnknownDur)
                {
                    st.PendingInitial = false;
                    st.ResolvedWithUnknownDur = true;
                    st.ResolvedDurSec = dur;
                    return true;
                }
                isPendingWait = true;
                return false;
            }

            // Subsequent durShifted >= 10s: suppress live DVR growth, cap at 2 re-resolves, require +-2s stability for 1.6s.
            if (st.ResolvedDurSec >= 15.0 && dur >= 15.0)
            {
                if (st.ShiftResolveCount >= 2 || st.SuppressLiveDvr)
                {
                    st.PendingShiftDurSec = -1.0;
                    st.PendingShiftSinceUtc = DateTime.MinValue;
                    return false;
                }

                if (Math.Abs(dur - st.ResolvedDurSec) >= 10.0)
                {
                    if (st.PendingShiftDurSec < 0.0 || Math.Abs(dur - st.PendingShiftDurSec) > 2.0)
                    {
                        st.PendingShiftDurSec = dur;
                        st.PendingShiftSinceUtc = nowUtc;
                        isPendingWait = true;
                        return false;
                    }

                    double stableMs = (nowUtc - st.PendingShiftSinceUtc).TotalMilliseconds;
                    if (stableMs >= 1600.0)
                    {
                        st.ShiftResolveCount++;
                        st.ResolvedDurSec = dur;
                        st.PendingShiftDurSec = -1.0;
                        st.PendingShiftSinceUtc = DateTime.MinValue;
                        return true;
                    }

                    isPendingWait = true;
                    return false;
                }
                else
                {
                    st.PendingShiftDurSec = -1.0;
                    st.PendingShiftSinceUtc = DateTime.MinValue;
                }
            }

            return false;
        }

        CancellationTokenSource activeLookupCts;
        DurationResolveState durState;

        public bool Enabled
        {
            get { return enabled; }
            set
            {
                enabled = value;
                if (!value)
                {
                    bassMonitor.SetActive(false);
                    CancellationTokenSource oldCts;
                    lock (stateLock)
                    {
                        oldCts = activeLookupCts;
                        activeLookupCts = null;
                        activeCues = new LyricCue[0];
                        activeOffsetMs = 0;
                        activeSource = "";
                        activeSourceDetail = "";
                        activeTrackKey = "";
                        durState.Reset(DateTime.MinValue);
                        currentSnap = default(MediaSnapshot);
                        Interlocked.Increment(ref trackGeneration);
                    }
                    SafeCancelCts(oldCts);
                    SafeWake();
                }
                else
                {
                    SafeWake();
                }
            }
        }

        public string GetStatusSummary()
        {
            bool en = enabled;
            MediaSnapshot snap;
            string src;
            string detail;
            lock (stateLock)
            {
                snap = currentSnap;
                src = activeSource;
                detail = activeSourceDetail;
            }
            return LyricsEngine.FormatLyricsSourceStatus(en, snap.HasTrack, snap.Title, src, detail);
        }

        public int LoadedPackCount
        {
            get { lock (stateLock) { return packIndex.Count; } }
        }

        public void Start()
        {
            if (worker != null) return;
            bassMonitor.Start();
            worker = new Thread(RunLoop)
            {
                IsBackground = true,
                Name = "AgyPet.LyricsService",
            };
            worker.Start();
        }

        public void ReloadPacks()
        {
            forceReload = true;
            SafeWake();
        }

        public void EnsureLyricsDirectory()
        {
            try { Directory.CreateDirectory(LyricsEngine.LyricsDir); } catch { }
        }

        // Zero-allocation read called by PetWindow's render loop (~60 Hz).
        public bool TryGetActiveCue(
            DateTime utcNow,
            out LyricCue cue,
            out int cueIndex,
            out double cueAgeSec,
            out bool isDropNow,
            out bool isPlaying,
            out string sourceLabel,
            out string trackKey,
            out int nextCueIndex,
            out double nextCueGapSec,
            out bool hasActiveCues)
        {
            cue = default(LyricCue);
            cueIndex = -1;
            cueAgeSec = 0;
            isDropNow = false;
            isPlaying = false;
            sourceLabel = "";
            trackKey = "";
            nextCueIndex = -1;
            nextCueGapSec = double.PositiveInfinity;
            hasActiveCues = false;
            if (!enabled) return false;

            LyricCue[] cues;
            double offsetMs;
            MediaSnapshot snap;
            lock (stateLock)
            {
                snap = currentSnap;
                cues = activeCues;
                offsetMs = activeOffsetMs;
                sourceLabel = activeSource;
                trackKey = activeTrackKey;
            }

            isPlaying = snap.IsPlaying;
            hasActiveCues = cues != null && cues.Length > 0;
            if (!snap.IsPlaying || !snap.HasTrack || !hasActiveCues)
                return false;

            double effPos = LyricsEngine.ComputeEffectivePositionSec(snap, utcNow);
            if (!LyricsEngine.FindActiveCue(cues, effPos, offsetMs, out cue, out cueIndex))
            {
                LyricsEngine.GetNextCueInfo(cues, effPos, offsetMs, out nextCueIndex, out nextCueGapSec);
                return false;
            }

            if (cueIndex + 1 < cues.Length)
            {
                nextCueIndex = cueIndex + 1;
                nextCueGapSec = Math.Max(0.0, cues[cueIndex + 1].StartSec - cue.EndSec);
            }

            double adjusted = effPos - (offsetMs / 1000.0);
            cueAgeSec = Math.Max(0.0, adjusted - cue.StartSec);
            isDropNow = cue.IsDrop || bassMonitor.IsDropActive(utcNow);
            return true;
        }

        public void Dispose()
        {
            disposed = true;
            enabled = false;
            CancellationTokenSource oldCts;
            lock (stateLock)
            {
                oldCts = activeLookupCts;
                activeLookupCts = null;
                Interlocked.Increment(ref trackGeneration);
            }
            SafeCancelCts(oldCts);
            bassMonitor.Dispose();
            SafeWake();
            Thread w = worker;
            if (w != null && Thread.CurrentThread != w)
            {
                try
                {
                    if (w.Join(2000))
                        wakeEvent.Dispose();
                }
                catch { }
            }
        }

        void SafeWake()
        {
            try { wakeEvent.Set(); } catch { }
        }

        static void SafeCancelCts(CancellationTokenSource cts)
        {
            if (cts == null) return;
            try { cts.Cancel(); } catch { }
        }

        static void CancelAndDisposeCts(CancellationTokenSource cts)
        {
            if (cts == null) return;
            try { cts.Cancel(); } catch { }
            try { cts.Dispose(); } catch { }
        }

        void RunLoop()
        {
            while (!disposed)
            {
                int sleepMs = 1200;
                try
                {
                    try { wakeEvent.Reset(); } catch { }
                    if (!enabled)
                    {
                        wakeEvent.WaitOne(1200);
                        continue;
                    }

                    RefreshIndexIfNeeded();
                    MediaSnapshot snap = gsmtc.Poll();
                    bassMonitor.SetActive(enabled && snap.IsPlaying && snap.HasTrack);

                    bool shouldResolve = false;
                    bool isPendingWait = false;
                    string key = snap.HasTrack ? snap.TrackKey : "";
                    int gen = 0;
                    CancellationTokenSource oldCts = null;
                    CancellationTokenSource nextCts = null;
                    DateTime nowUtc = DateTime.UtcNow;

                    lock (stateLock)
                    {
                        currentSnap = snap;
                        bool trackChanged = forceReload || !string.Equals(key, activeTrackKey, StringComparison.Ordinal);

                        if (trackChanged)
                        {
                            oldCts = activeLookupCts;
                            activeLookupCts = null;
                            activeTrackKey = key;
                            activeCues = new LyricCue[0];
                            activeOffsetMs = 0;
                            activeSource = "";
                            activeSourceDetail = "";
                            gen = Interlocked.Increment(ref trackGeneration);

                            if (snap.HasTrack)
                            {
                                shouldResolve = EvaluateDurationResolve(ref durState, snap.DurationSec, nowUtc, true, out isPendingWait);
                            }
                            else
                            {
                                durState.Reset(DateTime.MinValue);
                            }
                        }
                        else if (snap.HasTrack)
                        {
                            if (EvaluateDurationResolve(ref durState, snap.DurationSec, nowUtc, false, out isPendingWait))
                            {
                                oldCts = activeLookupCts;
                                activeLookupCts = null;
                                activeCues = new LyricCue[0];
                                activeOffsetMs = 0;
                                activeSource = "";
                                activeSourceDetail = "";
                                gen = Interlocked.Increment(ref trackGeneration);
                                shouldResolve = true;
                            }
                        }

                        if (shouldResolve)
                        {
                            nextCts = new CancellationTokenSource();
                            activeLookupCts = nextCts;
                        }
                    }

                    SafeCancelCts(oldCts);

                    if (forceReload)
                        forceReload = false;

                    if (shouldResolve)
                        ResolveTrackLyrics(snap, gen, nextCts);

                    sleepMs = isPendingWait ? 180 : (snap.IsPlaying ? 260 : 850);
                }
                catch
                {
                    sleepMs = 1000;
                }

                if (!disposed)
                {
                    try { wakeEvent.WaitOne(sleepMs); } catch { Thread.Sleep(sleepMs); }
                }
            }
        }

        void RefreshIndexIfNeeded()
        {
            DateTime now = DateTime.UtcNow;
            if (!forceReload && (now - lastDirCheckUtc).TotalSeconds < 2.0) return;
            lastDirCheckUtc = now;

            string dir = LyricsEngine.LyricsDir;
            string stamp = ComputeDirStamp(dir);
            if (!forceReload && stamp == lastDirStamp) return;

            var rebuilt = LyricsEngine.BuildPackIndex(dir);
            lastDirStamp = stamp;
            lock (stateLock)
            {
                packIndex = rebuilt;
                if (!string.IsNullOrEmpty(activeTrackKey))
                    forceReload = true;
            }
        }

        static string ComputeDirStamp(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return "missing";
            try
            {
                string[] files = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                unchecked
                {
                    int hash = 17;
                    for (int i = 0; i < files.Length; i++)
                    {
                        hash = hash * 31 + files[i].GetHashCode();
                        hash = hash * 31 + File.GetLastWriteTimeUtc(files[i]).Ticks.GetHashCode();
                    }
                    return files.Length + ":" + hash;
                }
            }
            catch { return "err"; }
        }

        void ResolveTrackLyrics(MediaSnapshot snap, int gen, CancellationTokenSource cts)
        {
            LyricPackEntry matched;
            lock (stateLock)
            {
                matched = LyricsEngine.MatchPack(packIndex, snap.Title, snap.Artist, snap.DurationSec);
            }

            if (matched != null)
            {
                LyricPack pack = LyricsEngine.LoadPackFile(matched.FilePath);
                if (pack != null && pack.Cues != null && pack.Cues.Length > 0)
                {
                    CancellationTokenSource doneCts = null;
                    lock (stateLock)
                    {
                        if (gen == trackGeneration)
                        {
                            activeCues = pack.Cues;
                            activeOffsetMs = pack.OffsetMs;
                            activeSource = "pack:" + (pack.Source ?? "custom");
                            activeSourceDetail = Path.GetFileName(matched.FilePath) ?? "";
                            if (ReferenceEquals(activeLookupCts, cts))
                            {
                                doneCts = activeLookupCts;
                                activeLookupCts = null;
                            }
                        }
                    }
                    CancelAndDisposeCts(doneCts);
                    return;
                }
            }

            string title = snap.Title;
            string artist = snap.Artist;
            double dur = snap.DurationSec;
            CancellationToken ct = cts != null ? cts.Token : CancellationToken.None;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (disposed || !enabled || ct.IsCancellationRequested || Volatile.Read(ref trackGeneration) != gen) return;
                    LyricCue[] cues;
                    string meta;
                    bool isStitched;
                    bool found = lrclib.TryLookup(title, artist, dur, ct, out cues, out meta, out isStitched);
                    if (ct.IsCancellationRequested || Volatile.Read(ref trackGeneration) != gen) return;

                    if (!found || cues == null || cues.Length == 0)
                    {
                        lock (stateLock)
                        {
                            if (gen == trackGeneration)
                            {
                                activeSource = "none";
                                activeSourceDetail = "";
                            }
                        }
                        return;
                    }

                    lock (stateLock)
                    {
                        if (gen == trackGeneration)
                        {
                            activeCues = cues;
                            activeOffsetMs = 0.0;
                            activeSource = isStitched ? "lrclib-stitched" : "lrclib";
                            activeSourceDetail = meta ?? "";
                        }
                    }
                }
                catch { }
                finally
                {
                    lock (stateLock)
                    {
                        if (ReferenceEquals(activeLookupCts, cts))
                            activeLookupCts = null;
                    }
                    if (cts != null)
                    {
                        try { cts.Dispose(); } catch { }
                    }
                }
            });
        }
    }
}
