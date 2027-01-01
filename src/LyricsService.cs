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

        public bool Enabled
        {
            get { return enabled; }
            set
            {
                enabled = value;
                if (!value)
                {
                    bassMonitor.SetActive(false);
                    lock (stateLock)
                    {
                        activeCues = new LyricCue[0];
                        activeSource = "";
                        activeSourceDetail = "";
                        activeTrackKey = "";
                        currentSnap = default(MediaSnapshot);
                    }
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
        }

        public void EnsureLyricsDirectory()
        {
            try { Directory.CreateDirectory(LyricsEngine.LyricsDir); } catch { }
        }

        // Zero-allocation read called by PetWindow's render loop (~60 Hz).
        public bool TryGetActiveCue(DateTime utcNow, out LyricCue cue, out int cueIndex, out double cueAgeSec, out bool isDropNow, out bool isPlaying, out string sourceLabel, out string trackKey)
        {
            cue = default(LyricCue);
            cueIndex = -1;
            cueAgeSec = 0;
            isDropNow = false;
            isPlaying = false;
            sourceLabel = "";
            trackKey = "";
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
            if (!snap.IsPlaying || !snap.HasTrack || cues == null || cues.Length == 0)
                return false;

            double effPos = LyricsEngine.ComputeEffectivePositionSec(snap, utcNow);
            if (!LyricsEngine.FindActiveCue(cues, effPos, offsetMs, out cue, out cueIndex))
                return false;

            double adjusted = effPos - (offsetMs / 1000.0);
            cueAgeSec = Math.Max(0.0, adjusted - cue.StartSec);
            isDropNow = cue.IsDrop || bassMonitor.IsDropActive(utcNow);
            return true;
        }

        public void Dispose()
        {
            disposed = true;
            enabled = false;
            bassMonitor.Dispose();
        }

        void RunLoop()
        {
            while (!disposed)
            {
                int sleepMs = 1200;
                try
                {
                    if (!enabled)
                    {
                        Thread.Sleep(1200);
                        continue;
                    }

                    RefreshIndexIfNeeded();
                    MediaSnapshot snap = gsmtc.Poll();
                    bassMonitor.SetActive(enabled && snap.IsPlaying && snap.HasTrack);

                    bool trackChanged = false;
                    string key = snap.HasTrack ? snap.TrackKey : "";
                    int gen = 0;

                    lock (stateLock)
                    {
                        currentSnap = snap;
                        if (forceReload || !string.Equals(key, activeTrackKey, StringComparison.Ordinal))
                        {
                            trackChanged = true;
                            activeTrackKey = key;
                            activeCues = new LyricCue[0];
                            activeOffsetMs = 0;
                            activeSource = "";
                            activeSourceDetail = "";
                            gen = Interlocked.Increment(ref trackGeneration);
                        }
                    }

                    if (trackChanged)
                    {
                        forceReload = false;
                        if (snap.HasTrack)
                            ResolveTrackLyrics(snap, gen);
                    }

                    sleepMs = snap.IsPlaying ? 260 : 850;
                }
                catch
                {
                    sleepMs = 1000;
                }

                Thread.Sleep(sleepMs);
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

        void ResolveTrackLyrics(MediaSnapshot snap, int gen)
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
                    lock (stateLock)
                    {
                        if (gen == trackGeneration)
                        {
                            activeCues = pack.Cues;
                            activeOffsetMs = pack.OffsetMs;
                            activeSource = "pack:" + (pack.Source ?? "custom");
                            activeSourceDetail = Path.GetFileName(matched.FilePath) ?? "";
                        }
                    }
                    return;
                }
            }

            string title = snap.Title;
            string artist = snap.Artist;
            double dur = snap.DurationSec;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (disposed || !enabled || Volatile.Read(ref trackGeneration) != gen) return;
                    LyricCue[] cues;
                    string meta;
                    if (!lrclib.TryLookup(title, artist, dur, out cues, out meta) || cues == null || cues.Length == 0)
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
                            activeSource = "lrclib";
                            activeSourceDetail = meta ?? "";
                        }
                    }
                }
                catch { }
            });
        }
    }
}
