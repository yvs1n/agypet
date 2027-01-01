using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace AgyPet
{
    // Zero-key lrclib.net fallback with bounded in-memory LRU cache (max 32 tracks).
    sealed class LrclibClient
    {
        const int MaxCacheEntries = 32;
        const int TimeoutMs = 6000;
        const string UserAgent = "AgyPet-Lyrics/1.0 (https://github.com/yvs1n/agypet)";

        sealed class CacheEntry
        {
            public string Key;
            public LyricCue[] Cues;
            public string Meta;
            public bool Found;
        }

        readonly object gate = new object();
        readonly LinkedList<CacheEntry> lru = new LinkedList<CacheEntry>();
        readonly Dictionary<string, LinkedListNode<CacheEntry>> map = new Dictionary<string, LinkedListNode<CacheEntry>>(StringComparer.Ordinal);

        static LrclibClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        public bool TryLookup(string title, string artist, double durationSec, out LyricCue[] cues, out string matchedMeta)
        {
            cues = null;
            matchedMeta = "";
            if (string.IsNullOrWhiteSpace(title)) return false;

            string cleanTitle = LyricsEngine.CleanQueryTitle(title);
            string cleanArtist = LyricsEngine.IsLikelyGenericChannel(artist) ? "" : LyricsEngine.StripTopicSuffix(artist);
            if (cleanTitle.Length < 2) return false;

            string cacheKey = LyricsEngine.NormalizeTitle(cleanArtist) + "|" + LyricsEngine.NormalizeTitle(cleanTitle) + "|" + ((int)Math.Round(durationSec / 5.0) * 5);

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
                        return true;
                    }
                    return false;
                }
            }

            string synced = null;
            string meta = "";

            if (!string.IsNullOrEmpty(cleanArtist))
            {
                string url = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(cleanTitle) +
                             "&artist_name=" + Uri.EscapeDataString(cleanArtist);
                if (durationSec >= 15)
                    url += "&duration=" + ((int)Math.Round(durationSec)).ToString();

                string body = HttpGet(url);
                if (!string.IsNullOrEmpty(body))
                {
                    try
                    {
                        var obj = Json.ParseObject(body);
                        string s = Json.Str(obj, "syncedLyrics");
                        double hitDur = durationSec;
                        object rawDur;
                        if (obj != null && obj.TryGetValue("duration", out rawDur) && rawDur != null)
                        {
                            try
                            {
                                double parsedDur = Convert.ToDouble(rawDur, System.Globalization.CultureInfo.InvariantCulture);
                                if (parsedDur > 10) hitDur = parsedDur;
                            }
                            catch { }
                        }
                        if (!string.IsNullOrWhiteSpace(s) && !LyricsEngine.IsSparseOrBrokenLrc(s, hitDur))
                        {
                            synced = s;
                            string tn = Json.Str(obj, "trackName");
                            string an = Json.Str(obj, "artistName");
                            meta = (tn + (string.IsNullOrEmpty(an) ? "" : " - " + an)).Trim();
                        }
                    }
                    catch { }
                }
            }

            if (string.IsNullOrWhiteSpace(synced))
            {
                string q = string.IsNullOrEmpty(cleanArtist) ? cleanTitle : (cleanTitle + " " + cleanArtist);
                string body = HttpGet("https://lrclib.net/api/search?q=" + Uri.EscapeDataString(q));
                if (!string.IsNullOrEmpty(body))
                {
                    try { synced = LyricsEngine.SelectBestLrclibSynced(body, cleanTitle, cleanArtist, durationSec, out meta, true); }
                    catch { }
                }
            }

            // Only fall back to title-only query if we have NO artist (never drop a known artist and match a random namesake).
            // When artist is present, try searching the first primary artist name if the full collab string missed.
            if (string.IsNullOrWhiteSpace(synced) && !string.IsNullOrEmpty(cleanArtist))
            {
                string primaryArtist = LyricsEngine.ExtractPrimaryArtist(cleanArtist);
                if (!string.IsNullOrEmpty(primaryArtist) && !string.Equals(primaryArtist, cleanArtist, StringComparison.OrdinalIgnoreCase))
                {
                    string q = cleanTitle + " " + primaryArtist;
                    string body = HttpGet("https://lrclib.net/api/search?q=" + Uri.EscapeDataString(q));
                    if (!string.IsNullOrEmpty(body))
                    {
                        try { synced = LyricsEngine.SelectBestLrclibSynced(body, cleanTitle, cleanArtist, durationSec, out meta, true); }
                        catch { }
                    }
                }
            }

            LyricCue[] parsed = !string.IsNullOrWhiteSpace(synced)
                ? LyricsEngine.ParseLrcToEditCues(synced, durationSec)
                : new LyricCue[0];

            bool found = parsed.Length > 0;
            StoreCache(cacheKey, found, parsed, meta);

            if (found)
            {
                cues = parsed;
                matchedMeta = meta;
                return true;
            }
            return false;
        }

        void StoreCache(string key, bool found, LyricCue[] cues, string meta)
        {
            lock (gate)
            {
                LinkedListNode<CacheEntry> existing;
                if (map.TryGetValue(key, out existing))
                {
                    lru.Remove(existing);
                    map.Remove(key);
                }
                var entry = new CacheEntry { Key = key, Found = found, Cues = cues, Meta = meta ?? "" };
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

        static string HttpGet(string url)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.UserAgent = UserAgent;
                req.Accept = "application/json";
                req.Timeout = TimeoutMs;
                req.ReadWriteTimeout = TimeoutMs;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)resp.StatusCode < 200 || (int)resp.StatusCode >= 300) return null;
                    using (var stream = resp.GetResponseStream())
                    {
                        if (stream == null) return null;
                        using (var sr = new StreamReader(stream, Encoding.UTF8))
                            return sr.ReadToEnd();
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
