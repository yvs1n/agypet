using System;
#if HAS_WINRT_GSMTC
using System.Collections.Generic;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Media.Control;
#endif

namespace AgyPet
{
    // Lightweight Windows GSMTC session reader (zero resident external processes).
    // Handles Chrome/Edge/Spotify/Apple Music/VLC including Chrome YouTube stale-position quirk.
    sealed class GsmtcMediaProbe
    {
#if HAS_WINRT_GSMTC
        GlobalSystemMediaTransportControlsSessionManager manager;
        DateTime nextInitAttemptUtc = DateTime.MinValue;
        string cachedAppId = "";
        double cachedPropsDurSec;
        string cachedTitle = "";
        string cachedArtist = "";
        string cachedAlbum = "";
        DateTime cachedPropsUtc = DateTime.MinValue;

        static int AppPriority(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return 0;
            string a = appId.ToLowerInvariant();
            if (a.Contains("spotify")) return 50;
            if (a.Contains("applemusic") || a.Contains("itunes")) return 45;
            if (a.Contains("vlc")) return 40;
            if (a.Contains("chrome") || a.Contains("msedge") || a.Contains("brave") || a.Contains("firefox")) return 35;
            if (a.Contains("zunemusic") || a.Contains("mediaplayer")) return 30;
            return 10;
        }

        GlobalSystemMediaTransportControlsSessionManager EnsureManager()
        {
            if (manager != null) return manager;
            if (DateTime.UtcNow < nextInitAttemptUtc) return null;
            nextInitAttemptUtc = DateTime.UtcNow.AddSeconds(5);
            try
            {
                var task = System.WindowsRuntimeSystemExtensions.AsTask(
                    GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                if (task.Wait(2500) && task.IsCompleted && task.Result != null)
                {
                    manager = task.Result;
                    return manager;
                }
            }
            catch
            {
                manager = null;
            }
            return null;
        }

        public MediaSnapshot Poll()
        {
            var snap = new MediaSnapshot { CapturedUtc = DateTime.UtcNow };
            try
            {
                var mgr = EnsureManager();
                if (mgr == null) return snap;

                GlobalSystemMediaTransportControlsSession current = null;
                try { current = mgr.GetCurrentSession(); } catch { }

                IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions = null;
                try { sessions = mgr.GetSessions(); } catch { }

                GlobalSystemMediaTransportControlsSession best = null;
                GlobalSystemMediaTransportControlsSessionPlaybackStatus bestStatus =
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
                double bestPlaybackRate = 1.0;
                int bestScore = -1;

                if (sessions != null && sessions.Count > 0)
                {
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if (s == null) continue;
                        var pb = s.GetPlaybackInfo();
                        if (pb == null) continue;
                        var status = pb.PlaybackStatus;
                        if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed) continue;

                        int score = AppPriority(s.SourceAppUserModelId);
                        if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) score += 1000;
                        else if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused) score += 200;
                        if (current != null && string.Equals(current.SourceAppUserModelId, s.SourceAppUserModelId, StringComparison.OrdinalIgnoreCase))
                            score += 15;

                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = s;
                            bestStatus = status;
                            bestPlaybackRate = ReadPlaybackRate(pb);
                        }
                    }
                }
                else if (current != null)
                {
                    best = current;
                    var pb = current.GetPlaybackInfo();
                    bestStatus = pb != null ? pb.PlaybackStatus : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
                    bestPlaybackRate = ReadPlaybackRate(pb);
                }

                if (best == null)
                {
                    cachedAppId = "";
                    cachedPropsDurSec = 0.0;
                    return snap;
                }

                string appId = best.SourceAppUserModelId ?? "";
                var tl = best.GetTimelineProperties();
                bool isPlaying = bestStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                double durSec = tl != null ? Math.Max(0.0, (tl.EndTime - tl.StartTime).TotalSeconds) : 0.0;
                double elapsedMs = (DateTime.UtcNow - cachedPropsUtc).TotalMilliseconds;
                bool appChanged = !string.Equals(appId, cachedAppId, StringComparison.OrdinalIgnoreCase);
                bool largeDurJump = cachedPropsDurSec > 0.0 && durSec > 0.0 && Math.Abs(durSec - cachedPropsDurSec) >= 5.0;
                // Avoid live-stream 1s duration ticks bypassing the 1200ms metadata throttle.
                bool needProps = appChanged ||
                                 string.IsNullOrEmpty(cachedTitle) ||
                                 (largeDurJump && elapsedMs >= 400.0) ||
                                 elapsedMs >= 1200.0;

                if (needProps)
                {
                    try
                    {
                        var pt = System.WindowsRuntimeSystemExtensions.AsTask(best.TryGetMediaPropertiesAsync());
                        if (pt.Wait(1200) && pt.IsCompleted && pt.Result != null)
                        {
                            cachedTitle = pt.Result.Title ?? "";
                            cachedArtist = pt.Result.Artist ?? "";
                            cachedAlbum = pt.Result.AlbumTitle ?? "";
                            cachedAppId = appId;
                            cachedPropsDurSec = durSec;
                            cachedPropsUtc = DateTime.UtcNow;
                        }
                    }
                    catch { }
                }

                double rawPos = tl != null ? Math.Max(0.0, (tl.Position - tl.StartTime).TotalSeconds) : 0.0;
                DateTimeOffset lastUpd = tl != null ? tl.LastUpdatedTime.ToUniversalTime() : DateTimeOffset.MinValue;

                snap.IsPlaying = isPlaying;
                snap.SourceApp = appId;
                snap.Title = cachedTitle ?? "";
                snap.Artist = cachedArtist ?? "";
                snap.Album = cachedAlbum ?? "";
                snap.PositionSec = rawPos;
                snap.DurationSec = durSec;
                snap.PlaybackRate = bestPlaybackRate;
                snap.LastUpdatedUtc = lastUpd;
                snap.CapturedUtc = DateTime.UtcNow;
                return snap;
            }
            catch
            {
                manager = null;
                return snap;
            }
        }

        static double ReadPlaybackRate(GlobalSystemMediaTransportControlsSessionPlaybackInfo pb)
        {
            if (pb == null) return 1.0;
            try
            {
                double? rate = pb.PlaybackRate;
                if (!rate.HasValue) return 1.0;
                return LyricsEngine.ClampPlaybackRate(rate.Value);
            }
            catch
            {
                return 1.0;
            }
        }
#else
        public MediaSnapshot Poll()
        {
            return new MediaSnapshot { CapturedUtc = DateTime.UtcNow };
        }
#endif
    }
}
