using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace AgyPet
{
    internal enum HttpOutcome
    {
        Ok,
        NotFound,
        TransientError,
        Cancelled,
    }

    internal struct HttpResult
    {
        public HttpOutcome Outcome;
        public string Body;
    }

    // Zero-key lrclib.net client with strict validation, transient-error cooldown,
    // request cancellation, and automatic back-to-back "A / B" medley stitching.
    sealed class LrclibClient
    {
        const int MaxCacheEntries = 32;
        const int MaxCooldownEntries = 64;
        const int TimeoutMs = 15000;
        const int TransientCooldownSec = 20;
        const string UserAgent = "AgyPet-Lyrics/1.0 (https://github.com/yvs1n/agypet)";

        sealed class CacheEntry
        {
            public string Key;
            public LyricCue[] Cues;
            public string Meta;
            public bool Found;
            public bool IsStitched;
        }

        readonly object gate = new object();
        readonly LinkedList<CacheEntry> lru = new LinkedList<CacheEntry>();
        readonly Dictionary<string, LinkedListNode<CacheEntry>> map = new Dictionary<string, LinkedListNode<CacheEntry>>(StringComparer.Ordinal);
        readonly Dictionary<string, DateTime> transientCooldownUntilUtc = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        readonly Func<string, CancellationToken, HttpResult> fetcher;

        static LrclibClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        public LrclibClient()
            : this(HttpGet)
        {
        }

        internal LrclibClient(Func<string, CancellationToken, HttpResult> fetcher)
        {
            this.fetcher = fetcher ?? HttpGet;
        }

        public bool TryLookup(
            string title,
            string artist,
            double durationSec,
            CancellationToken ct,
            out LyricCue[] cues,
            out string matchedMeta,
            out bool isStitched)
        {
            cues = null;
            matchedMeta = "";
            isStitched = false;
            if (string.IsNullOrWhiteSpace(title) || ct.IsCancellationRequested) return false;

            string cleanTitle = LyricsEngine.CleanQueryTitle(title);
            string cleanArtist = LyricsEngine.IsLikelyGenericChannel(artist) ? "" : LyricsEngine.StripTopicSuffix(artist);
            if (cleanTitle.Length < 2) return false;

            bool cacheable = durationSec >= 15.0;
            string cacheKey = LyricsEngine.NormalizeTitle(cleanArtist) + "|" + LyricsEngine.NormalizeTitle(cleanTitle) + "|" + ((int)Math.Round(durationSec / 5.0) * 5);

            if (cacheable)
            {
                lock (gate)
                {
                    LinkedListNode<CacheEntry> node;
                    if (map.TryGetValue(cacheKey, out node))
                    {
                        lru.Remove(node);
                        lru.AddFirst(node);
                        if (node.Value.Found)
                        {
                            cues = node.Value.Cues;
                            matchedMeta = node.Value.Meta;
                            isStitched = node.Value.IsStitched;
                            return true;
                        }
                        return false;
                    }
                }
            }

            DateTime nowUtc = DateTime.UtcNow;
            lock (gate)
            {
                DateTime until;
                if (transientCooldownUntilUtc.TryGetValue(cacheKey, out until))
                {
                    if (nowUtc < until) return false;
                    transientCooldownUntilUtc.Remove(cacheKey);
                }
            }

            bool hadTransient = false;
            bool cancelled = false;
            string syncedMeta = "";
            bool stitched = false;

            // 1) Primary lookup with full title & artist
            LyricCue[] parsed = ResolveWithSlashAndFallback(cleanTitle, cleanArtist, durationSec, ct, ref hadTransient, ref cancelled, out syncedMeta, out stitched);

            // 2) If primary lookup missed and raw title looks like "Artist - Track", retry parsed pair.
            if (!cancelled && !hadTransient && (parsed == null || parsed.Length == 0))
            {
                string parsedArtist, parsedTitle;
                if (LyricsEngine.TryParseArtistTitle(title, out parsedArtist, out parsedTitle) &&
                    (!string.Equals(parsedTitle, cleanTitle, StringComparison.OrdinalIgnoreCase) ||
                     !string.Equals(parsedArtist, cleanArtist, StringComparison.OrdinalIgnoreCase)))
                {
                    parsed = ResolveWithSlashAndFallback(parsedTitle, parsedArtist, durationSec, ct, ref hadTransient, ref cancelled, out syncedMeta, out stitched);
                }
            }

            if (cancelled || ct.IsCancellationRequested)
                return false;

            bool found = parsed != null && parsed.Length > 0;
            if (found)
            {
                ClearCooldown(cacheKey);
                if (cacheable)
                    StoreCache(cacheKey, true, parsed, syncedMeta, stitched);
                cues = parsed;
                matchedMeta = syncedMeta;
                isStitched = stitched;
                return true;
            }

            if (hadTransient)
            {
                RecordTransientCooldown(cacheKey, DateTime.UtcNow.AddSeconds(TransientCooldownSec));
                return false;
            }

            if (cacheable)
                StoreCache(cacheKey, false, new LyricCue[0], "", false);
            return false;
        }

        LyricCue[] ResolveWithSlashAndFallback(
            string cleanTitle,
            string cleanArtist,
            double durationSec,
            CancellationToken ct,
            ref bool hadTransient,
            ref bool cancelled,
            out string matchedMeta,
            out bool isStitched)
        {
            matchedMeta = "";
            isStitched = false;

            // Step (a): try full title against strict validator (+-15s gate when duration >= 15s)
            string meta;
            string synced = LookupSingleTrackSynced(cleanTitle, cleanArtist, durationSec, ct, ref hadTransient, ref cancelled, out meta, false);
            if (cancelled || hadTransient) return null;
            if (!string.IsNullOrWhiteSpace(synced))
            {
                LyricCue[] cues = LyricsEngine.ParseLrcToEditCues(synced, durationSec);
                if (cues.Length > 0)
                {
                    matchedMeta = meta;
                    return cues;
                }
            }

            // Step (b) & (c): spaced "A / B" medley handling
            string partA, partB;
            if (!LyricsEngine.TrySplitSlashTitle(cleanTitle, out partA, out partB))
                return null;

            string jsonA;
            string metaA;
            string syncedA = LookupSearchOnlySynced(partA, cleanArtist, durationSec, ct, ref hadTransient, ref cancelled, out metaA, out jsonA);
            if (cancelled || hadTransient) return null;
            if (!string.IsNullOrWhiteSpace(syncedA))
            {
                LyricCue[] cuesA = LyricsEngine.ParseLrcToEditCues(syncedA, durationSec);
                if (cuesA.Length > 0)
                {
                    matchedMeta = metaA;
                    return cuesA;
                }
            }

            string jsonB;
            string metaB;
            string syncedB = LookupSearchOnlySynced(partB, cleanArtist, durationSec, ct, ref hadTransient, ref cancelled, out metaB, out jsonB);
            if (cancelled || hadTransient) return null;
            if (!string.IsNullOrWhiteSpace(syncedB))
            {
                LyricCue[] cuesB = LyricsEngine.ParseLrcToEditCues(syncedB, durationSec);
                if (cuesB.Length > 0)
                {
                    matchedMeta = metaB;
                    return cuesB;
                }
            }

            if (durationSec >= 90.0 && !string.IsNullOrWhiteSpace(jsonA) && !string.IsNullOrWhiteSpace(jsonB))
            {
                LyricCue[] stitchedCues;
                string stitchedMeta;
                if (LyricsEngine.TrySelectStitchedMedley(jsonA, jsonB, partA, partB, cleanArtist, durationSec, out stitchedCues, out stitchedMeta))
                {
                    matchedMeta = stitchedMeta;
                    isStitched = true;
                    return stitchedCues;
                }
            }

            return null;
        }

        string LookupSingleTrackSynced(
            string cleanTitle,
            string cleanArtist,
            double durationSec,
            CancellationToken ct,
            ref bool hadTransient,
            ref bool cancelled,
            out string matchedMeta,
            bool skipGetFastPath)
        {
            matchedMeta = "";
            if (!skipGetFastPath && !string.IsNullOrEmpty(cleanArtist))
            {
                string url = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(cleanTitle) +
                             "&artist_name=" + Uri.EscapeDataString(cleanArtist);
                if (durationSec >= 15.0)
                    url += "&duration=" + ((int)Math.Round(durationSec)).ToString();

                HttpResult getRes = Fetch(url, ct, ref hadTransient, ref cancelled);
                if (cancelled || hadTransient) return null;
                if (getRes.Outcome == HttpOutcome.Ok && !string.IsNullOrEmpty(getRes.Body))
                {
                    try
                    {
                        string s, m;
                        double hitDur;
                        if (LyricsEngine.ValidateLrclibGetJson(getRes.Body, durationSec, out s, out m, out hitDur))
                        {
                            matchedMeta = m;
                            return s;
                        }
                    }
                    catch { }
                }
            }

            string unusedJson;
            return LookupSearchOnlySynced(cleanTitle, cleanArtist, durationSec, ct, ref hadTransient, ref cancelled, out matchedMeta, out unusedJson);
        }

        string LookupSearchOnlySynced(
            string cleanTitle,
            string cleanArtist,
            double durationSec,
            CancellationToken ct,
            ref bool hadTransient,
            ref bool cancelled,
            out string matchedMeta,
            out string mergedJsonBody)
        {
            matchedMeta = "";
            mergedJsonBody = "";
            var mergedItems = new List<object>();

            // Prefer structured track_name + artist_name search when artist is known.
            if (!string.IsNullOrEmpty(cleanArtist))
            {
                string structUrl = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(cleanTitle) +
                                   "&artist_name=" + Uri.EscapeDataString(cleanArtist);
                HttpResult res = Fetch(structUrl, ct, ref hadTransient, ref cancelled);
                if (cancelled || hadTransient) return null;
                if (res.Outcome == HttpOutcome.Ok && !string.IsNullOrEmpty(res.Body))
                {
                    AppendJsonArrayItems(mergedItems, res.Body);
                    try
                    {
                        string picked = LyricsEngine.SelectBestLrclibSynced(res.Body, cleanTitle, cleanArtist, durationSec, out matchedMeta, true);
                        if (!string.IsNullOrWhiteSpace(picked))
                        {
                            mergedJsonBody = BuildMergedJson(mergedItems);
                            return picked;
                        }
                    }
                    catch { }
                }
            }

            // Free-text fallback q=
            string q = string.IsNullOrEmpty(cleanArtist) ? cleanTitle : (cleanTitle + " " + cleanArtist);
            HttpResult qRes = Fetch("https://lrclib.net/api/search?q=" + Uri.EscapeDataString(q), ct, ref hadTransient, ref cancelled);
            if (cancelled || hadTransient) return null;
            if (qRes.Outcome == HttpOutcome.Ok && !string.IsNullOrEmpty(qRes.Body))
            {
                AppendJsonArrayItems(mergedItems, qRes.Body);
                try
                {
                    string picked = LyricsEngine.SelectBestLrclibSynced(qRes.Body, cleanTitle, cleanArtist, durationSec, out matchedMeta, true);
                    if (!string.IsNullOrWhiteSpace(picked))
                    {
                        mergedJsonBody = BuildMergedJson(mergedItems);
                        return picked;
                    }
                }
                catch { }
            }

            // Collab fallback: primary artist only (never drop a known artist completely).
            if (!string.IsNullOrEmpty(cleanArtist))
            {
                string primaryArtist = LyricsEngine.ExtractPrimaryArtist(cleanArtist);
                if (!string.IsNullOrEmpty(primaryArtist) && !string.Equals(primaryArtist, cleanArtist, StringComparison.OrdinalIgnoreCase))
                {
                    string pUrl = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(cleanTitle) +
                                  "&artist_name=" + Uri.EscapeDataString(primaryArtist);
                    HttpResult pRes = Fetch(pUrl, ct, ref hadTransient, ref cancelled);
                    if (cancelled || hadTransient) return null;
                    if (pRes.Outcome == HttpOutcome.Ok && !string.IsNullOrEmpty(pRes.Body))
                    {
                        AppendJsonArrayItems(mergedItems, pRes.Body);
                        try
                        {
                            string picked = LyricsEngine.SelectBestLrclibSynced(pRes.Body, cleanTitle, cleanArtist, durationSec, out matchedMeta, true);
                            if (!string.IsNullOrWhiteSpace(picked))
                            {
                                mergedJsonBody = BuildMergedJson(mergedItems);
                                return picked;
                            }
                        }
                        catch { }
                    }
                }
            }

            mergedJsonBody = BuildMergedJson(mergedItems);
            return null;
        }

        static void AppendJsonArrayItems(List<object> target, string jsonBody)
        {
            if (string.IsNullOrWhiteSpace(jsonBody)) return;
            try
            {
                object parsed = Json.Parse(jsonBody);
                var arr = parsed as System.Collections.IEnumerable;
                if (arr == null || parsed is string) return;
                foreach (object item in arr)
                {
                    if (item != null) target.Add(item);
                }
            }
            catch { }
        }

        static string BuildMergedJson(List<object> items)
        {
            if (items == null || items.Count == 0) return "";
            try { return Json.Write(items); }
            catch { return ""; }
        }

        HttpResult Fetch(string url, CancellationToken ct, ref bool hadTransient, ref bool cancelled)
        {
            if (ct.IsCancellationRequested)
            {
                cancelled = true;
                return new HttpResult { Outcome = HttpOutcome.Cancelled };
            }
            HttpResult res = fetcher(url, ct);
            if (res.Outcome == HttpOutcome.Cancelled || ct.IsCancellationRequested)
            {
                cancelled = true;
                return new HttpResult { Outcome = HttpOutcome.Cancelled };
            }
            if (res.Outcome == HttpOutcome.TransientError)
                hadTransient = true;
            return res;
        }

        void RecordTransientCooldown(string key, DateTime untilUtc)
        {
            lock (gate)
            {
                DateTime now = DateTime.UtcNow;
                if (transientCooldownUntilUtc.Count >= MaxCooldownEntries)
                {
                    var expired = new List<string>();
                    foreach (var kv in transientCooldownUntilUtc)
                        if (now >= kv.Value) expired.Add(kv.Key);
                    for (int i = 0; i < expired.Count; i++)
                        transientCooldownUntilUtc.Remove(expired[i]);
                    if (transientCooldownUntilUtc.Count >= MaxCooldownEntries)
                        transientCooldownUntilUtc.Clear();
                }
                transientCooldownUntilUtc[key] = untilUtc;
            }
        }

        internal bool HasCachedEntry(string title, string artist, double durationSec)
        {
            string cleanTitle = LyricsEngine.CleanQueryTitle(title);
            string cleanArtist = LyricsEngine.IsLikelyGenericChannel(artist) ? "" : LyricsEngine.StripTopicSuffix(artist);
            string cacheKey = LyricsEngine.NormalizeTitle(cleanArtist) + "|" + LyricsEngine.NormalizeTitle(cleanTitle) + "|" + ((int)Math.Round(durationSec / 5.0) * 5);
            lock (gate) { return map.ContainsKey(cacheKey); }
        }

        internal bool HasTransientCooldown(string title, string artist, double durationSec)
        {
            string cleanTitle = LyricsEngine.CleanQueryTitle(title);
            string cleanArtist = LyricsEngine.IsLikelyGenericChannel(artist) ? "" : LyricsEngine.StripTopicSuffix(artist);
            string cacheKey = LyricsEngine.NormalizeTitle(cleanArtist) + "|" + LyricsEngine.NormalizeTitle(cleanTitle) + "|" + ((int)Math.Round(durationSec / 5.0) * 5);
            lock (gate)
            {
                DateTime until;
                return transientCooldownUntilUtc.TryGetValue(cacheKey, out until) && DateTime.UtcNow < until;
            }
        }

        void ClearCooldown(string key)
        {
            lock (gate)
            {
                transientCooldownUntilUtc.Remove(key);
            }
        }

        void StoreCache(string key, bool found, LyricCue[] cues, string meta, bool isStitched)
        {
            lock (gate)
            {
                LinkedListNode<CacheEntry> existing;
                if (map.TryGetValue(key, out existing))
                {
                    lru.Remove(existing);
                    map.Remove(key);
                }
                var entry = new CacheEntry { Key = key, Found = found, Cues = cues, Meta = meta ?? "", IsStitched = isStitched };
                var node = new LinkedListNode<CacheEntry>(entry);
                lru.AddFirst(node);
                map[key] = node;
                while (lru.Count > MaxCacheEntries)
                {
                    var last = lru.Last;
                    lru.RemoveLast();
                    if (last != null) map.Remove(last.Value.Key);
                }
            }
        }

        static HttpResult HttpGet(string url, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
                return new HttpResult { Outcome = HttpOutcome.Cancelled };

            HttpWebRequest req = null;
            CancellationTokenRegistration reg = default(CancellationTokenRegistration);
            try
            {
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.UserAgent = UserAgent;
                req.Accept = "application/json";
                req.Timeout = TimeoutMs;
                req.ReadWriteTimeout = TimeoutMs;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                if (ct.CanBeCanceled)
                {
                    HttpWebRequest capturedReq = req;
                    reg = ct.Register(() =>
                    {
                        try { capturedReq.Abort(); } catch { }
                    });
                }

                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    int code = (int)resp.StatusCode;
                    if (code == 204 || code == 404)
                        return new HttpResult { Outcome = HttpOutcome.NotFound };
                    if (code == 429 || code >= 500)
                        return new HttpResult { Outcome = HttpOutcome.TransientError };
                    if (code < 200 || code >= 300)
                        return new HttpResult { Outcome = HttpOutcome.NotFound };

                    using (var stream = resp.GetResponseStream())
                    {
                        if (stream == null) return new HttpResult { Outcome = HttpOutcome.NotFound };
                        using (var sr = new StreamReader(stream, Encoding.UTF8))
                            return new HttpResult { Outcome = HttpOutcome.Ok, Body = sr.ReadToEnd() };
                    }
                }
            }
            catch (WebException wex)
            {
                var httpResp = wex.Response as HttpWebResponse;
                try
                {
                    if (ct.IsCancellationRequested || wex.Status == WebExceptionStatus.RequestCanceled)
                        return new HttpResult { Outcome = HttpOutcome.Cancelled };

                    if (httpResp != null)
                    {
                        int code = (int)httpResp.StatusCode;
                        if (code == 404 || code == 204)
                            return new HttpResult { Outcome = HttpOutcome.NotFound };
                        if (code == 429 || code >= 500)
                            return new HttpResult { Outcome = HttpOutcome.TransientError };
                        return new HttpResult { Outcome = HttpOutcome.NotFound };
                    }
                    return new HttpResult { Outcome = HttpOutcome.TransientError };
                }
                finally
                {
                    if (httpResp != null)
                    {
                        try { httpResp.Close(); } catch { }
                    }
                    else if (wex.Response != null)
                    {
                        try { wex.Response.Close(); } catch { }
                    }
                }
            }
            catch
            {
                if (ct.IsCancellationRequested)
                    return new HttpResult { Outcome = HttpOutcome.Cancelled };
                return new HttpResult { Outcome = HttpOutcome.TransientError };
            }
            finally
            {
                try { reg.Dispose(); } catch { }
            }
        }
    }
}
