using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AgyPet
{
    public struct LyricCue
    {
        public double StartSec;
        public double EndSec;
        public string Text;         // Hinglish / Roman display text (used during normal flow)
        public string OriginalText; // Original Devanagari text (revealed on hard beat drops!)
        public string Style;        // "hinglish" | "drop"

        public bool IsDrop
        {
            get { return string.Equals(Style, "drop", StringComparison.OrdinalIgnoreCase); }
        }

        public string GetDisplayText(bool asDrop)
        {
            if (asDrop && !string.IsNullOrEmpty(OriginalText)) return OriginalText;
            return Text ?? OriginalText ?? "";
        }
    }

    public sealed class LyricPackEntry
    {
        public string FilePath;
        public string[] TitleMatches;
        public string Artist;
        public double DurationSec;
        public double OffsetMs;
        public string Source;
        public string MatchMode; // "strict" (default offline/mashup lane) | "official" (studio-pinned)
        public DateTime LastWriteUtc;
    }

    public sealed class LyricPack
    {
        public string FilePath;
        public string[] TitleMatches;
        public string Artist;
        public double DurationSec;
        public double OffsetMs;
        public string Source;
        public string MatchMode;
        public LyricCue[] Cues;
    }

    public struct MediaSnapshot
    {
        public bool IsPlaying;
        public string Title;
        public string Artist;
        public string Album;
        public string SourceApp;
        public double PositionSec;
        public double DurationSec;
        public double PlaybackRate;
        public DateTimeOffset LastUpdatedUtc;
        public DateTime CapturedUtc;

        public bool HasTrack
        {
            get { return !string.IsNullOrWhiteSpace(Title); }
        }

        public string TrackKey
        {
            get
            {
                return (SourceApp ?? "").Trim().ToLowerInvariant() + "|" +
                       (Artist ?? "").Trim().ToLowerInvariant() + "|" +
                       (Title ?? "").Trim().ToLowerInvariant();
            }
        }
    }

    // Pure, zero-WinRT, zero-network lyric pack & LRC timing engine (fully unit-testable).
    public static class LyricsEngine
    {
        public const string StyleHinglish = "hinglish";
        public const string StyleDrop = "drop";

        static readonly Regex BracketNoiseRegex = new Regex(
            @"\s*[\(\[\{](?:[^()\[\]{}]*(?:official|music\s*video|lyric|lyrics|audio|visualizer|video|hd|4k|hq|remaster(?:ed)?|explicit|clean|prod\.?|ft\.?|feat\.?|bass\s*boosted|slowed|reverb|edit|version|full\s*song|m/v|mv|topic|youtube)[^()\[\]{}]*)[\)\]\}]",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex TrailingSiteNoiseRegex = new Regex(
            @"\s*(?:-\s*youtube|\|\s*youtube|-\s*topic|\|\s*lyrics?|-\s*lyrics?|official\s+(?:music\s+)?video|official\s+audio|official\s+visualizer|visualizer|full\s+song|lyric(?:s)?\s+video|m/v|(?:[-|\u2022]\s*)?prod\.?\s+by\s+[^|\u2022]+)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex NonWordRegex = new Regex(@"[^\p{L}\p{N}\s]+", RegexOptions.Compiled);
        static readonly Regex MultiSpaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        static readonly Regex LrcTagRegex = new Regex(@"\[(\d{1,2}):(\d{2})(?:[\.:](\d{1,3}))?\]", RegexOptions.Compiled);
        static readonly Regex InlineLrcTagRegex = new Regex(@"<\d{1,2}:\d{2}(?:[\.:]\d{1,3})?>", RegexOptions.Compiled);
        static readonly Regex LrcOffsetRegex = new Regex(@"^\s*\[offset\s*:\s*([+-]?\d+)\s*\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex IntroCreditRegex = new Regex(
            @"^\s*(?:synced|sync|lyrics|lrc|composed|written|produced|arranged|music|mixed|mastered)\s+by\b|^\s*(?:lyrics|lyricist|composer|music)\s*[:\uff1a]|^\s*credits\s*[:\uff1a]|(?:\u4f5c\u8bcd|\u4f5c\u66f2)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex AlwaysCreditRegex = new Regex(
            @"^\s*(?:synced|sync|lyrics|lrc)\s+by\b|(?:\u4f5c\u8bcd|\u4f5c\u66f2)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly HashSet<string> StopTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "a", "an", "of", "in", "on", "at", "to", "for", "and", "or",
            "x", "ft", "feat", "vs", "by", "official", "video", "audio", "lyrics", "lyric",
            "full", "song", "music", "hd", "4k", "youtube", "topic", "version"
        };

        static readonly HashSet<string> RemixMarkers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "remix", "flip", "mashup", "edit", "opium", "bootleg", "rework", "slowed", "reverb"
        };

        public static string LyricsDir
        {
            get { return Path.Combine(PetSettings.DataDir, "lyrics"); }
        }

        public static double ClampPlaybackRate(double rate)
        {
            if (double.IsNaN(rate) || double.IsInfinity(rate) || rate <= 0.0) return 1.0;
            if (rate < 0.25) return 0.25;
            if (rate > 4.0) return 4.0;
            return rate;
        }

        // Chrome YouTube quirk fix:
        // GSMTC TimelineProperties.Position goes stale between seeks/pauses, so advance by (UtcNow - LastUpdatedTime) * PlaybackRate.
        public static double ComputeEffectivePositionSec(MediaSnapshot snap, DateTime utcNow)
        {
            double pos = snap.PositionSec;
            if (double.IsNaN(pos) || double.IsInfinity(pos) || pos < 0) pos = 0;

            if (snap.IsPlaying)
            {
                double rate = ClampPlaybackRate(snap.PlaybackRate);
                DateTimeOffset nowOffset = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), TimeSpan.Zero);
                if (snap.LastUpdatedUtc.Year >= 2000)
                {
                    double elapsed = (nowOffset - snap.LastUpdatedUtc).TotalSeconds;
                    if (elapsed > 0 && elapsed < 3600)
                        pos += elapsed * rate;
                }
                else if (snap.CapturedUtc.Year >= 2000)
                {
                    double elapsed = (utcNow - snap.CapturedUtc).TotalSeconds;
                    if (elapsed > 0 && elapsed < 3600)
                        pos += elapsed * rate;
                }
            }

            if (snap.DurationSec > 0.5 && pos > snap.DurationSec)
                pos = snap.DurationSec;
            return pos;
        }

        public static string NormalizeTitle(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim();
            s = s.Replace('\u2013', '-').Replace('\u2014', '-').Replace('\u00D7', 'x');
            for (int i = 0; i < 3; i++)
            {
                string next = TrailingSiteNoiseRegex.Replace(s, "").Trim();
                if (next == s) break;
                s = next;
            }
            s = BracketNoiseRegex.Replace(s, " ");
            s = s.ToLowerInvariant();
            s = NonWordRegex.Replace(s, " ");
            s = MultiSpaceRegex.Replace(s, " ").Trim();
            return s;
        }

        // Cleans a raw track title for LRCLIB queries (removes YouTube noise while preserving artist/song text).
        public static string CleanQueryTitle(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim().Replace('\u2013', '-').Replace('\u2014', '-');
            for (int i = 0; i < 3; i++)
            {
                string next = TrailingSiteNoiseRegex.Replace(s, "").Trim();
                if (next == s) break;
                s = next;
            }
            s = BracketNoiseRegex.Replace(s, " ");
            s = MultiSpaceRegex.Replace(s, " ").Trim(' ', '-', '|', '\u2022');
            return s;
        }

        public static bool IsLikelyGenericChannel(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return true;
            string a = artist.Trim().ToLowerInvariant();
            return a == "youtube" || a == "youtube music" || a == "chrome" || a == "unknown" ||
                   a == "unknown artist" || a == "various artists";
        }

        public static string StripTopicSuffix(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return "";
            string a = artist.Trim();
            if (a.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase))
                a = a.Substring(0, a.Length - 8).Trim();
            if (a.EndsWith("VEVO", StringComparison.Ordinal) && a.Length > 5)
                a = a.Substring(0, a.Length - 4).Trim();
            return a;
        }

        public static string ExtractPrimaryArtist(string artist)
        {
            string s = StripTopicSuffix(artist);
            if (string.IsNullOrEmpty(s)) return "";
            string[] parts = Regex.Split(s, @"\s*(?:,|&|\+|/|\bfeat\.?\b|\bft\.?\b)\s*|\s+x\s+", RegexOptions.IgnoreCase);
            foreach (string p in parts)
            {
                string t = p.Trim();
                if (t.Length >= 2) return t;
            }
            return s;
        }

        // Extracts "Artist - Track" from YouTube channel/label-as-artist uploads.
        public static bool TryParseArtistTitle(string rawTitle, out string parsedArtist, out string parsedTitle)
        {
            parsedArtist = "";
            parsedTitle = "";
            string clean = CleanQueryTitle(rawTitle);
            int idx = clean.IndexOf(" - ", StringComparison.Ordinal);
            if (idx < 2 || idx + 3 >= clean.Length) return false;
            string left = clean.Substring(0, idx).Trim();
            string right = clean.Substring(idx + 3).Trim();
            if (left.Length < 2 || right.Length < 2) return false;
            parsedArtist = StripTopicSuffix(left);
            parsedTitle = right;
            return parsedArtist.Length >= 2 && parsedTitle.Length >= 2;
        }

        // Splits spaced double-title medleys ("TT / Shutdown", "A | B", "A // B") into two component titles.
        public static bool TrySplitSlashTitle(string rawTitle, out string partA, out string partB)
        {
            partA = "";
            partB = "";
            string clean = CleanQueryTitle(rawTitle);
            string[] seps = new[] { " // ", " / ", " | " };
            foreach (string sep in seps)
            {
                int idx = clean.IndexOf(sep, StringComparison.Ordinal);
                if (idx < 2 || idx + sep.Length >= clean.Length) continue;
                // Only handle exact 2-part titles
                if (clean.IndexOf(sep, idx + sep.Length, StringComparison.Ordinal) >= 0) return false;
                string a = clean.Substring(0, idx).Trim();
                string b = clean.Substring(idx + sep.Length).Trim();
                if (a.Length >= 2 && b.Length >= 2)
                {
                    partA = a;
                    partB = b;
                    return true;
                }
            }
            return false;
        }

        static HashSet<string> SignificantTokens(string normalized)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(normalized)) return set;
            string[] parts = normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string p in parts)
            {
                if (p.Length < 2) continue;
                if (StopTokens.Contains(p)) continue;
                set.Add(p);
            }
            if (set.Count == 0)
            {
                foreach (string p in parts)
                    if (p.Length >= 2) set.Add(p);
            }
            return set;
        }

        public static bool ContainsDevanagari(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u0900' && c <= '\u097F') return true;
            }
            return false;
        }

        static readonly Dictionary<string, string> CommonHindiWords = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "मैं", "main" }, { "हैं", "hain" }, { "है", "hai" }, { "हूँ", "hoon" }, { "हूं", "hoon" },
            { "नहीं", "nahi" }, { "नहि", "nahi" }, { "वहाँ", "wahan" }, { "वहां", "wahan" },
            { "यहाँ", "yahan" }, { "यहां", "yahan" }, { "कहाँ", "kahan" }, { "कहां", "kahan" },
            { "जहाँ", "jahan" }, { "जहां", "jahan" }, { "क्यों", "kyon" }, { "कौन", "kaun" },
            { "बहुत", "bahut" }, { "मुझे", "mujhe" }, { "तुझे", "tujhe" }, { "उसे", "use" },
            { "किसे", "kise" }, { "सीधे", "seedhe" }, { "सीधा", "seedha" }, { "मौत", "maut" },
            { "भाई", "bhai" }, { "तेरा", "tera" }, { "मेरा", "mera" }, { "तेरे", "tere" },
            { "मेरे", "mere" }, { "तेरी", "teri" }, { "मेरी", "meri" }, { "भी", "bhi" },
            { "जी", "ji" }, { "की", "ki" }, { "ही", "hi" }, { "थी", "thi" },
            { "थे", "the" }, { "था", "tha" }, { "को", "ko" }, { "तो", "to" },
            { "दो", "do" }, { "जो", "jo" }, { "वो", "wo" }, { "हो", "ho" },
            { "लो", "lo" }, { "सही", "sahi" }, { "वही", "wahi" }, { "यही", "yahi" },
            { "कहीं", "kahin" }, { "अभी", "abhi" }, { "कभी", "kabhi" }, { "सभी", "sabhi" },
            { "तभी", "tabhi" }, { "कोई", "koi" }, { "नई", "nayi" }, { "नए", "naye" },
            { "गई", "gayi" }, { "गए", "gaye" }, { "गया", "gaya" }, { "आई", "aayi" },
            { "आए", "aaye" }, { "आया", "aaya" }, { "हुई", "hui" }, { "हुए", "hue" },
            { "हुआ", "hua" }, { "सब", "sab" }, { "अब", "ab" }, { "कब", "kab" },
            { "जब", "jab" }, { "तब", "tab" }, { "और", "aur" }, { "फिर", "phir" },
            { "एक", "ek" }, { "ये", "ye" }, { "वे", "we" }, { "के", "ke" },
            { "से", "se" }, { "पे", "pe" }, { "ने", "ne" }, { "में", "mein" },
            { "पर", "par" }, { "कर", "kar" }, { "मर", "mar" }, { "डर", "dar" },
            { "घर", "ghar" }, { "सर", "sar" }, { "हर", "har" }, { "भर", "bhar" },
            { "लगा", "laga" }, { "मज़ा", "maza" }, { "ज़्यादा", "zyada" }, { "ज्यादा", "zyada" },
            { "तू", "tu" }, { "तुम", "tum" }, { "हम", "hum" }, { "क्या", "kya" },
            { "दुनिया", "duniya" }, { "ज़िंदगी", "zindagi" }, { "जिंदगी", "zindagi" },
            { "दिल", "dil" }, { "रात", "raat" }, { "बात", "baat" }, { "साथ", "saath" },
            { "आज", "aaj" }, { "कल", "kal" }, { "पल", "pal" }, { "चल", "chal" },
            { "खेल", "khel" }, { "प्यार", "pyaar" }, { "यार", "yaar" }, { "याद", "yaad" },
            { "आग", "aag" }, { "पैसा", "paisa" }, { "पैसे", "paise" }, { "साला", "saala" },
            { "बे", "be" }, { "दे", "de" }, { "ले", "le" }, { "जीना", "jeena" },
            { "मरना", "marna" }, { "करना", "karna" }, { "कैसे", "kaise" }, { "ऐसे", "aise" },
            { "वैसे", "waise" }, { "जैसे", "jaise" }, { "लौंडे", "launde" }, { "बंदे", "bande" },
            { "बंदा", "banda" }, { "धंधा", "dhandha" }, { "गंदा", "ganda" }, { "ठंडा", "thanda" },
            { "शहर", "sheher" }, { "ज़हर", "zeher" }, { "वक्त", "waqt" }, { "वक़्त", "waqt" },
            { "रख", "rakh" }, { "चख", "chakh" }, { "लिख", "likh" }, { "देख", "dekh" },
            { "पीछे", "peeche" }, { "नीचे", "neeche" }, { "ऊपर", "upar" }, { "अंदर", "andar" },
            { "बाहर", "bahar" }, { "अपना", "apna" }, { "अपनी", "apni" }, { "अपने", "apne" },
            { "तेरे-मेरे", "tere-mere" }, { "क्यूं", "kyun" }, { "क्यूँ", "kyun" },
        };

        struct DevaUnit
        {
            public bool IsConsonant;
            public bool IsIndepVowel;
            public bool HasHalant;
            public bool HasMatra;
            public bool HasNasal;
            public char Matra;
            public char BaseChar;
            public string Roman;
        }

        // Fast, zero-dependency Devanagari -> street Hinglish transliterator (keeps English/Latin untouched).
        public static string TransliterateDevanagariToHinglish(string text)
        {
            if (!ContainsDevanagari(text)) return text ?? "";

            var sb = new StringBuilder(text.Length + 8);
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (IsDevaWordChar(c))
                {
                    int start = i;
                    while (i < text.Length && IsDevaWordChar(text[i])) i++;
                    string word = text.Substring(start, i - start);
                    sb.Append(TransliterateWord(word));
                }
                else
                {
                    if (c == '\u0964' || c == '\u0965') sb.Append('.');
                    else sb.Append(c);
                    i++;
                }
            }
            return sb.ToString();
        }

        static bool IsDevaWordChar(char c)
        {
            return c >= '\u0900' && c <= '\u097F' && c != '\u0964' && c != '\u0965';
        }

        static string TransliterateWord(string word)
        {
            string direct;
            if (CommonHindiWords.TryGetValue(word, out direct))
                return direct;

            var units = new List<DevaUnit>(word.Length);
            int i = 0;
            while (i < word.Length)
            {
                char ch = word[i];
                string cons = MapConsonant(ch);
                if (cons != null)
                {
                    bool hasNukta = false;
                    if (i + 1 < word.Length && word[i + 1] == '\u093C')
                    {
                        hasNukta = true;
                        i++;
                        string nk = MapNuktaConsonant(ch);
                        if (nk != null) cons = nk;
                    }
                    // Handle special Devanagari 2-char conjuncts if followed by halant + char
                    if (!hasNukta && i + 2 < word.Length && word[i + 1] == '\u094D')
                    {
                        if (ch == '\u0915' && word[i + 2] == '\u0937') { cons = "ksh"; i += 2; }
                        else if (ch == '\u091C' && word[i + 2] == '\u091E') { cons = "gy"; i += 2; }
                        else if (ch == '\u0924' && word[i + 2] == '\u0930') { cons = "tr"; i += 2; }
                        else if (ch == '\u0936' && word[i + 2] == '\u0930') { cons = "shr"; i += 2; }
                    }

                    var u = new DevaUnit { IsConsonant = true, BaseChar = ch, Roman = cons };
                    if (i + 1 < word.Length && word[i + 1] == '\u094D')
                    {
                        u.HasHalant = true;
                        i++;
                    }
                    else if (i + 1 < word.Length && IsDevaMatra(word[i + 1]))
                    {
                        u.HasMatra = true;
                        u.Matra = word[i + 1];
                        i++;
                    }
                    if (i + 1 < word.Length && (word[i + 1] == '\u0902' || word[i + 1] == '\u0901'))
                    {
                        u.HasNasal = true;
                        i++;
                    }
                    units.Add(u);
                    i++;
                    continue;
                }

                string vow = MapIndependentVowel(ch);
                if (vow != null)
                {
                    var u = new DevaUnit { IsIndepVowel = true, BaseChar = ch, Roman = vow };
                    if (i + 1 < word.Length && (word[i + 1] == '\u0902' || word[i + 1] == '\u0901'))
                    {
                        u.HasNasal = true;
                        i++;
                    }
                    units.Add(u);
                    i++;
                    continue;
                }

                if (ch == '\u0902' || ch == '\u0901')
                {
                    units.Add(new DevaUnit { Roman = "n" });
                }
                else if (ch == '\u0903')
                {
                    units.Add(new DevaUnit { Roman = "h" });
                }
                else if (ch != '\u093C' && ch != '\u094D' && !IsDevaMatra(ch))
                {
                    units.Add(new DevaUnit { Roman = ch.ToString() });
                }
                i++;
            }

            var outSb = new StringBuilder(word.Length * 2);
            for (int k = 0; k < units.Count; k++)
            {
                var u = units[k];
                bool isLast = (k == units.Count - 1);
                outSb.Append(u.Roman);

                if (u.IsConsonant)
                {
                    if (u.HasHalant)
                    {
                        // no vowel
                    }
                    else if (u.HasMatra)
                    {
                        bool nextIsIndepVowel = !isLast && units[k + 1].IsIndepVowel;
                        outSb.Append(MapMatra(u.Matra, isLast, nextIsIndepVowel));
                    }
                    else
                    {
                        // Inherent 'a' with Hindi schwa deletion
                        bool dropSchwa = false;
                        if (isLast)
                        {
                            dropSchwa = units.Count > 1;
                            if (dropSchwa && k > 0 && units[k - 1].HasHalant && (u.BaseChar == '\u0930' || u.BaseChar == '\u092F'))
                                dropSchwa = true;
                        }
                        else if (k > 0)
                        {
                            var prev = units[k - 1];
                            var next = units[k + 1];
                            bool prevHadVowel = prev.IsIndepVowel || prev.HasMatra || (prev.IsConsonant && !prev.HasHalant);
                            bool nextHasExplicitVowel = next.IsIndepVowel || next.HasMatra;
                            if (prevHadVowel && !prev.HasNasal && !prev.HasHalant && next.IsConsonant && !next.HasHalant && nextHasExplicitVowel)
                                dropSchwa = true;
                        }
                        if (!dropSchwa) outSb.Append('a');
                    }
                }

                if (u.HasNasal)
                {
                    bool nextIsLabial = !isLast && units[k + 1].IsConsonant && IsLabialConsonant(units[k + 1].BaseChar);
                    outSb.Append(nextIsLabial ? 'm' : 'n');
                }
            }
            return outSb.ToString();
        }

        static bool IsDevaMatra(char c)
        {
            return c == '\u093E' || c == '\u093F' || c == '\u0940' || c == '\u0941' || c == '\u0942' ||
                   c == '\u0943' || c == '\u0947' || c == '\u0948' || c == '\u094B' || c == '\u094C' ||
                   c == '\u0949' || c == '\u0945';
        }

        static bool IsLabialConsonant(char c)
        {
            return c == '\u092A' || c == '\u092B' || c == '\u092C' || c == '\u092D' || c == '\u092E';
        }

        static string MapMatra(char m, bool isLast, bool nextIsIndepVowel)
        {
            switch (m)
            {
                case '\u093E': return (isLast || nextIsIndepVowel) ? "a" : "aa";
                case '\u093F': return "i";
                case '\u0940': return isLast ? "i" : "ee";
                case '\u0941': return "u";
                case '\u0942': return isLast ? "u" : "oo";
                case '\u0943': return "ri";
                case '\u0947': return "e";
                case '\u0948': return "ai";
                case '\u094B': return "o";
                case '\u094C': return "au";
                case '\u0949': return "o";
                case '\u0945': return "e";
                default: return "";
            }
        }

        static string MapIndependentVowel(char c)
        {
            switch (c)
            {
                case '\u0905': return "a";
                case '\u0906': return "aa";
                case '\u0907': return "i";
                case '\u0908': return "ee";
                case '\u0909': return "u";
                case '\u090A': return "oo";
                case '\u090B': return "ri";
                case '\u090F': return "e";
                case '\u0910': return "ai";
                case '\u0913': return "o";
                case '\u0914': return "au";
                case '\u0911': return "o";
                case '\u090D': return "e";
                default: return null;
            }
        }

        static string MapNuktaConsonant(char c)
        {
            switch (c)
            {
                case '\u0915': return "q";
                case '\u0916': return "kh";
                case '\u0917': return "gh";
                case '\u091C': return "z";
                case '\u0921': return "d";
                case '\u0922': return "dh";
                case '\u092B': return "f";
                default: return null;
            }
        }

        static string MapConsonant(char c)
        {
            switch (c)
            {
                case '\u0915': return "k";
                case '\u0916': return "kh";
                case '\u0917': return "g";
                case '\u0918': return "gh";
                case '\u0919': return "n";
                case '\u091A': return "ch";
                case '\u091B': return "chh";
                case '\u091C': return "j";
                case '\u091D': return "jh";
                case '\u091E': return "n";
                case '\u091F': return "t";
                case '\u0920': return "th";
                case '\u0921': return "d";
                case '\u0922': return "dh";
                case '\u0923': return "n";
                case '\u0924': return "t";
                case '\u0925': return "th";
                case '\u0926': return "d";
                case '\u0927': return "dh";
                case '\u0928': return "n";
                case '\u092A': return "p";
                case '\u092B': return "ph";
                case '\u092C': return "b";
                case '\u092D': return "bh";
                case '\u092E': return "m";
                case '\u092F': return "y";
                case '\u0930': return "r";
                case '\u0932': return "l";
                case '\u0933': return "l";
                case '\u0935': return "v";
                case '\u0936': return "sh";
                case '\u0937': return "sh";
                case '\u0938': return "s";
                case '\u0939': return "h";
                case '\u0958': return "q";
                case '\u0959': return "kh";
                case '\u095A': return "gh";
                case '\u095B': return "z";
                case '\u095C': return "d";
                case '\u095D': return "dh";
                case '\u095E': return "f";
                default: return null;
            }
        }

        public static List<LyricPackEntry> BuildPackIndex(string dir)
        {
            var entries = new List<LyricPackEntry>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return entries;

            string[] files;
            try { files = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly); }
            catch { return entries; }

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                if (string.IsNullOrEmpty(name) || name.StartsWith("_", StringComparison.Ordinal)) continue;
                try
                {
                    DateTime mtime = File.GetLastWriteTimeUtc(file);
                    string json = File.ReadAllText(file, Encoding.UTF8);
                    LyricPack pack = ParsePackJson(json, file);
                    if (pack == null || pack.Cues == null || pack.Cues.Length == 0) continue;
                    if (pack.TitleMatches == null || pack.TitleMatches.Length == 0) continue;
                    entries.Add(new LyricPackEntry
                    {
                        FilePath = file,
                        TitleMatches = pack.TitleMatches,
                        Artist = pack.Artist ?? "",
                        DurationSec = pack.DurationSec,
                        OffsetMs = pack.OffsetMs,
                        Source = pack.Source ?? "custom",
                        MatchMode = pack.MatchMode ?? "strict",
                        LastWriteUtc = mtime,
                    });
                }
                catch { }
            }
            return entries;
        }

        public static LyricPack LoadPackFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            try
            {
                string json = File.ReadAllText(filePath, Encoding.UTF8);
                return ParsePackJson(json, filePath);
            }
            catch { return null; }
        }

        public static LyricPack ParsePackJson(string json, string filePath = "")
        {
            var root = Json.ParseObject(json);
            if (root == null) return null;

            var matches = new List<string>();
            object rawMatch;
            if (root.TryGetValue("titleMatch", out rawMatch) && rawMatch != null)
            {
                AddMatchValue(matches, rawMatch);
            }
            if (matches.Count == 0)
            {
                string fallbackTitle = Json.Str(root, "title");
                if (!string.IsNullOrWhiteSpace(fallbackTitle))
                    matches.Add(fallbackTitle.Trim());
            }
            if (matches.Count == 0 && !string.IsNullOrEmpty(filePath))
            {
                string stem = Path.GetFileNameWithoutExtension(filePath).Replace('_', ' ').Replace('-', ' ').Trim();
                if (!string.IsNullOrWhiteSpace(stem)) matches.Add(stem);
            }

            double offsetMs = ReadDouble(root, "offsetMs", 0.0);
            double durationSec = ReadDouble(root, "durationSec", 0.0);
            string artist = Json.Str(root, "artist");
            string source = Json.Str(root, "source");
            if (string.IsNullOrWhiteSpace(source)) source = "custom";
            string matchMode = Json.Str(root, "matchMode").Trim().ToLowerInvariant();
            if (matchMode != "official") matchMode = "strict";

            var cues = new List<LyricCue>();
            object rawCues;
            if (root.TryGetValue("cues", out rawCues) && rawCues is System.Collections.IEnumerable && !(rawCues is string))
            {
                foreach (object item in (System.Collections.IEnumerable)rawCues)
                {
                    var d = item as IDictionary<string, object>;
                    if (d == null) continue;
                    string rawText = Json.Str(d, "text").Trim();
                    if (rawText.Length == 0) continue;
                    double t = ReadDouble(d, "t", -1.0);
                    if (t < 0) t = ReadDouble(d, "start", -1.0);
                    if (t < 0) continue;
                    double end = ReadDouble(d, "end", -1.0);
                    if (end <= t) end = t + 1.8;
                    string style = Json.Str(d, "style").Trim().ToLowerInvariant();
                    if (style != StyleDrop) style = StyleHinglish;

                    bool hasDeva = ContainsDevanagari(rawText);
                    string hinglish = hasDeva ? TransliterateDevanagariToHinglish(rawText) : rawText;

                    cues.Add(new LyricCue
                    {
                        StartSec = t,
                        EndSec = end,
                        Text = style == StyleDrop ? rawText : hinglish,
                        OriginalText = hasDeva ? rawText : "",
                        Style = style,
                    });
                }
            }

            if (cues.Count == 0) return null;
            cues.Sort((a, b) => a.StartSec.CompareTo(b.StartSec));
            for (int i = 0; i < cues.Count - 1; i++)
            {
                if (cues[i].EndSec > cues[i + 1].StartSec)
                {
                    LyricCue c = cues[i];
                    c.EndSec = Math.Max(c.StartSec + 0.12, cues[i + 1].StartSec - 0.02);
                    cues[i] = c;
                }
            }

            return new LyricPack
            {
                FilePath = filePath ?? "",
                TitleMatches = matches.ToArray(),
                Artist = artist ?? "",
                DurationSec = durationSec,
                OffsetMs = offsetMs,
                Source = source,
                MatchMode = matchMode,
                Cues = cues.ToArray(),
            };
        }

        static void AddMatchValue(List<string> matches, object raw)
        {
            var str = raw as string;
            if (str != null)
            {
                if (!string.IsNullOrWhiteSpace(str)) matches.Add(str.Trim());
                return;
            }
            var en = raw as System.Collections.IEnumerable;
            if (en != null)
            {
                foreach (object o in en)
                {
                    string s = o as string;
                    if (!string.IsNullOrWhiteSpace(s)) matches.Add(s.Trim());
                }
            }
        }

        static double ReadDouble(IDictionary<string, object> d, string key, double fallback)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return fallback;
            try
            {
                double val = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsNaN(val) || double.IsInfinity(val)) return fallback;
                return val;
            }
            catch { return fallback; }
        }

        static bool ContainsPhrase(string normalizedHaystack, string normalizedNeedle)
        {
            if (string.IsNullOrEmpty(normalizedHaystack) || string.IsNullOrEmpty(normalizedNeedle)) return false;
            return (" " + normalizedHaystack + " ").Contains(" " + normalizedNeedle + " ");
        }

        public static bool ArtistsMatch(string a, string b)
        {
            string na = NormalizeTitle(StripTopicSuffix(a));
            string nb = NormalizeTitle(StripTopicSuffix(b));
            if (na.Length < 2 || nb.Length < 2) return false;
            if (na == nb || ContainsPhrase(na, nb) || ContainsPhrase(nb, na)) return true;
            var ta = SignificantTokens(na);
            var tb = SignificantTokens(nb);
            foreach (string tok in ta)
                if (tok.Length >= 2 && tb.Contains(tok)) return true;
            return false;
        }

        static bool IsMashupOrEditAlias(string rawAlias, HashSet<string> aliasTokens)
        {
            if (!string.IsNullOrEmpty(rawAlias))
            {
                string low = rawAlias.ToLowerInvariant();
                if (low.Contains(" x ") || low.Contains(" \u00d7 ") || low.Contains("/") || low.Contains(" | "))
                    return true;
            }
            if (aliasTokens != null)
            {
                foreach (string tok in aliasTokens)
                    if (RemixMarkers.Contains(tok)) return true;
            }
            return false;
        }

        public static string FormatLyricsSourceStatus(bool enabled, bool hasTrack, string title, string source, string sourceDetail)
        {
            if (!enabled) return "Source: Off";
            if (!hasTrack) return "Source: Idle (no media)";
            string shortTitle = (title ?? "").Trim();
            if (shortTitle.Length > 28) shortTitle = shortTitle.Substring(0, 27).TrimEnd() + "\u2026";
            if (string.IsNullOrEmpty(source))
                return "Source: Searching\u2026 \u00b7 " + shortTitle;
            if (source.StartsWith("pack:", StringComparison.OrdinalIgnoreCase))
            {
                string detail = string.IsNullOrWhiteSpace(sourceDetail) ? shortTitle : sourceDetail.Trim();
                if (detail.Length > 34) detail = detail.Substring(0, 33).TrimEnd() + "\u2026";
                return "Source: Offline Pack \u00b7 " + detail;
            }
            if (string.Equals(source, "lrclib-stitched", StringComparison.OrdinalIgnoreCase))
                return "Source: Studio (LRCLIB \u00b7 Stitched) \u00b7 " + shortTitle;
            if (string.Equals(source, "lrclib", StringComparison.OrdinalIgnoreCase))
                return "Source: Studio (LRCLIB) \u00b7 " + shortTitle;
            if (string.Equals(source, "none", StringComparison.OrdinalIgnoreCase))
                return "Source: None (no clean sync) \u00b7 " + shortTitle;
            return "Source: " + source + " \u00b7 " + shortTitle;
        }

        // Strict boundary matcher between Lane A (offline packs) and Lane B (normal playing songs -> LRCLIB).
        // Enforces word boundaries, hard duration gates, artist gates, and mashup/remix marker separation.
        public static LyricPackEntry MatchPack(IList<LyricPackEntry> packs, string title, string artist, double durationSec = 0)
        {
            if (packs == null || packs.Count == 0 || string.IsNullOrWhiteSpace(title)) return null;

            string normTitle = NormalizeTitle(title);
            string normFull = string.IsNullOrWhiteSpace(artist) ? normTitle : NormalizeTitle(StripTopicSuffix(artist) + " " + title);
            if (normTitle.Length == 0 && normFull.Length == 0) return null;

            var fullTokens = SignificantTokens(normFull);
            var titleTokens = SignificantTokens(normTitle);
            bool playingHasArtist = !IsLikelyGenericChannel(artist) && NormalizeTitle(StripTopicSuffix(artist)).Length >= 2;

            LyricPackEntry best = null;
            int bestScore = 0;

            foreach (var entry in packs)
            {
                if (entry == null || entry.TitleMatches == null) continue;
                bool entryHasArtist = !IsLikelyGenericChannel(entry.Artist) && NormalizeTitle(StripTopicSuffix(entry.Artist)).Length >= 2;
                bool bothArtistsKnown = playingHasArtist && entryHasArtist;
                bool artistMatches = bothArtistsKnown && ArtistsMatch(entry.Artist, artist);
                bool isPackScoped = !string.Equals(entry.MatchMode, "official", StringComparison.OrdinalIgnoreCase);

                bool bothDurationsKnown = durationSec > 5 && entry.DurationSec > 5;
                double durDiff = bothDurationsKnown ? Math.Abs(durationSec - entry.DurationSec) : 0.0;
                // Hard duration boundary across ALL match branches (even exact title!):
                // prevents a 93s flip, 112s remix, or 132s mashup from ever hijacking a full track.
                if (bothDurationsKnown)
                {
                    double maxAllowedDiff = (bothArtistsKnown && !artistMatches) ? 6.0 : 12.0;
                    if (durDiff > maxAllowedDiff) continue;
                }

                int entryScore = 0;

                foreach (string rawAlias in entry.TitleMatches)
                {
                    string alias = NormalizeTitle(rawAlias);
                    if (alias.Length < 3) continue;
                    var aliasTokens = SignificantTokens(alias);
                    bool aliasIsMashup = IsMashupOrEditAlias(rawAlias, aliasTokens);

                    int score = 0;
                    if (alias == normTitle || alias == normFull)
                    {
                        // Never let a non-mashup bare title (e.g. "Evil Jordan") hijack another artist's song.
                        if (isPackScoped && !aliasIsMashup && bothArtistsKnown && !artistMatches)
                            continue;
                        score = 10000 + alias.Length;
                    }
                    else if (ContainsPhrase(normFull, alias))
                    {
                        if (isPackScoped && !aliasIsMashup)
                        {
                            if (bothArtistsKnown && !artistMatches) continue;
                            if (aliasTokens.Count < 2 && !artistMatches) continue;
                        }
                        score = 5000 + alias.Length * 4;
                    }
                    else if (normTitle.Length >= 4 && ContainsPhrase(alias, normTitle))
                    {
                        // Offline mashup/remix packs must never match a shorter official track title.
                        if (isPackScoped && aliasIsMashup) continue;
                        if (bothArtistsKnown && !artistMatches) continue;
                        if (bothDurationsKnown && durDiff > 4.0) continue;

                        bool hasUnmatchedRemixMarker = false;
                        foreach (string tok in aliasTokens)
                        {
                            if (RemixMarkers.Contains(tok) && !titleTokens.Contains(tok) && !fullTokens.Contains(tok))
                            {
                                hasUnmatchedRemixMarker = true;
                                break;
                            }
                        }
                        int overlap = 0;
                        foreach (string tok in aliasTokens)
                            if (titleTokens.Contains(tok) || fullTokens.Contains(tok)) overlap++;
                        double coverage = aliasTokens.Count > 0 ? (double)overlap / aliasTokens.Count : 0.0;

                        if (!hasUnmatchedRemixMarker && coverage >= 0.80)
                            score = 3000 + normTitle.Length * 3;
                    }
                    else if (aliasTokens.Count >= 2)
                    {
                        if (bothDurationsKnown && durDiff > 10.0) continue;
                        bool hasUnmatchedRemixMarker = false;
                        foreach (string tok in aliasTokens)
                        {
                            if (RemixMarkers.Contains(tok) && !titleTokens.Contains(tok) && !fullTokens.Contains(tok))
                            {
                                hasUnmatchedRemixMarker = true;
                                break;
                            }
                        }
                        if (!hasUnmatchedRemixMarker)
                        {
                            int hits = 0;
                            foreach (string tok in aliasTokens)
                                if (fullTokens.Contains(tok) || titleTokens.Contains(tok)) hits++;
                            double ratio = (double)hits / aliasTokens.Count;
                            if (hits >= 2 && ratio >= 0.75)
                                score = 1500 + (int)Math.Round(ratio * 500) + hits * 10;
                        }
                    }

                    if (score > 0 && bothDurationsKnown)
                    {
                        if (durDiff <= 4.0) score += 250;
                        else if (durDiff <= 8.0) score += 80;
                    }
                    if (score > 0 && artistMatches)
                        score += 180;

                    if (score > entryScore) entryScore = score;
                }

                if (entryScore > bestScore && entryScore >= 1200)
                {
                    bestScore = entryScore;
                    best = entry;
                }
            }
            return best;
        }

        // Binary-search active cue lookup (O(log n), zero heap allocations).
        // offsetMs > 0 delays lyrics (use positive ms when lyrics appear too early).
        public static bool FindActiveCue(LyricCue[] cues, double effectivePosSec, double offsetMs, out LyricCue cue, out int index)
        {
            cue = default(LyricCue);
            index = -1;
            if (cues == null || cues.Length == 0) return false;

            double adjusted = effectivePosSec - (offsetMs / 1000.0);
            if (adjusted < cues[0].StartSec) return false;

            int lo = 0, hi = cues.Length - 1, candidate = -1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (cues[mid].StartSec <= adjusted)
                {
                    candidate = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            if (candidate >= 0 && adjusted <= cues[candidate].EndSec)
            {
                cue = cues[candidate];
                index = candidate;
                return true;
            }
            return false;
        }

        // Returns the next upcoming cue index & seconds until it starts relative to effectivePosSec.
        public static void GetNextCueInfo(LyricCue[] cues, double effectivePosSec, double offsetMs, out int nextIndex, out double gapSec)
        {
            nextIndex = -1;
            gapSec = double.PositiveInfinity;
            if (cues == null || cues.Length == 0) return;
            double adjusted = effectivePosSec - (offsetMs / 1000.0);
            int lo = 0, hi = cues.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (cues[mid].StartSec > adjusted)
                {
                    nextIndex = mid;
                    hi = mid - 1;
                }
                else
                {
                    lo = mid + 1;
                }
            }
            if (nextIndex >= 0)
                gapSec = Math.Max(0.0, cues[nextIndex].StartSec - adjusted);
        }

        // Returns seconds until the next cue starts relative to effectivePosSec (Infinity if no upcoming cue).
        public static double GetGapToNextCueSec(LyricCue[] cues, double effectivePosSec, double offsetMs)
        {
            int nextIndex;
            double gapSec;
            GetNextCueInfo(cues, effectivePosSec, offsetMs, out nextIndex, out gapSec);
            return gapSec;
        }

        static bool IsCreditLine(string text, double timestampSec)
        {
            if (string.IsNullOrWhiteSpace(text)) return true;
            if (AlwaysCreditRegex.IsMatch(text)) return true;
            if (timestampSec <= 15.0 && IntroCreditRegex.IsMatch(text)) return true;
            return false;
        }

        static List<KeyValuePair<double, string>> ParseRawLrcEntries(string lrcText, bool filterCredits)
        {
            var rawLines = new List<KeyValuePair<double, string>>();
            if (string.IsNullOrWhiteSpace(lrcText)) return rawLines;

            string[] lines = lrcText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            // Pass 1: resolve [offset:...] globally so it applies regardless of position in the file.
            double lrcOffsetMs = 0.0;
            for (int i = 0; i < lines.Length; i++)
            {
                string rawLine = lines[i];
                if (string.IsNullOrWhiteSpace(rawLine)) continue;
                var om = LrcOffsetRegex.Match(rawLine);
                if (om.Success)
                {
                    double parsed;
                    if (double.TryParse(om.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                        lrcOffsetMs = parsed;
                }
            }

            // Pass 2: parse timestamps, strip inline <mm:ss.xx> enhanced-LRC tags, and optionally filter intro credits.
            for (int i = 0; i < lines.Length; i++)
            {
                string rawLine = lines[i];
                if (string.IsNullOrWhiteSpace(rawLine)) continue;
                if (LrcOffsetRegex.IsMatch(rawLine)) continue;

                var matches = LrcTagRegex.Matches(rawLine);
                if (matches.Count == 0) continue;

                int textStart = matches[matches.Count - 1].Index + matches[matches.Count - 1].Length;
                string lyric = rawLine.Substring(textStart);
                lyric = InlineLrcTagRegex.Replace(lyric, "");
                lyric = MultiSpaceRegex.Replace(lyric, " ").Trim();
                lyric = lyric.Trim('\u266A', '\u266B', ' ', '\t');
                if (lyric.Length == 0) continue;

                foreach (Match m in matches)
                {
                    int mm = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    int ss = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    double frac = 0.0;
                    if (m.Groups[3].Success)
                    {
                        string f = m.Groups[3].Value;
                        double fv = double.Parse(f, CultureInfo.InvariantCulture);
                        frac = f.Length == 1 ? fv / 10.0 : (f.Length == 2 ? fv / 100.0 : fv / 1000.0);
                    }
                    double ts = Math.Max(0.0, mm * 60.0 + ss + frac - (lrcOffsetMs / 1000.0));
                    if (filterCredits && IsCreditLine(lyric, ts)) continue;
                    rawLines.Add(new KeyValuePair<double, string>(ts, lyric));
                }
            }

            rawLines.Sort((a, b) => a.Key.CompareTo(b.Key));
            return rawLines;
        }

        // Parses a synced .lrc string into crisp 2-3 word edit-style cues evenly timed across each line's window.
        public static LyricCue[] ParseLrcToEditCues(string lrcText, double durationSec = 0)
        {
            List<KeyValuePair<double, string>> rawLines = ParseRawLrcEntries(lrcText, true);
            if (rawLines.Count == 0) return new LyricCue[0];

            var cues = new List<LyricCue>();
            for (int i = 0; i < rawLines.Count; i++)
            {
                double start = rawLines[i].Key;
                double nextStart = (i + 1 < rawLines.Count)
                    ? rawLines[i + 1].Key
                    : (durationSec > start + 0.5 ? Math.Min(durationSec, start + 4.5) : start + 3.6);
                double window = nextStart - start;
                if (window < 0.05) window = 0.05;
                // Cap single line duration so long instrumental breaks show musical notes instead of frozen text.
                if (window > 5.0) window = 4.6;

                List<string> chunks = SplitIntoEditChunks(rawLines[i].Value, 3);
                if (chunks.Count == 0) continue;

                double totalWeight = 0.0;
                double[] weights = new double[chunks.Count];
                for (int c = 0; c < chunks.Count; c++)
                {
                    weights[c] = Math.Max(3.0, chunks[c].Length);
                    totalWeight += weights[c];
                }

                double cursor = start;
                double lineEnd = start + window;
                for (int c = 0; c < chunks.Count; c++)
                {
                    double dur = window * (weights[c] / totalWeight);
                    double end = (c == chunks.Count - 1) ? lineEnd : (cursor + dur);
                    if (end < cursor) end = cursor;
                    string rawChunk = chunks[c];
                    bool hasDeva = ContainsDevanagari(rawChunk);
                    cues.Add(new LyricCue
                    {
                        StartSec = Math.Round(cursor, 3),
                        EndSec = Math.Round(end, 3),
                        Text = hasDeva ? TransliterateDevanagariToHinglish(rawChunk) : rawChunk,
                        OriginalText = hasDeva ? rawChunk : "",
                        Style = StyleHinglish,
                    });
                    cursor += dur;
                }
            }

            // Sort stably by StartSec, clamp EndSec <= next.StartSec, and drop zero/negative-duration cues
            // so binary searches (FindActiveCue / GetNextCueInfo) always see strictly valid, monotonic intervals.
            var indexed = new KeyValuePair<int, LyricCue>[cues.Count];
            for (int i = 0; i < cues.Count; i++)
                indexed[i] = new KeyValuePair<int, LyricCue>(i, cues[i]);
            Array.Sort(indexed, (a, b) =>
            {
                int cmp = a.Value.StartSec.CompareTo(b.Value.StartSec);
                return cmp != 0 ? cmp : a.Key.CompareTo(b.Key);
            });

            var clean = new List<LyricCue>(indexed.Length);
            for (int i = 0; i < indexed.Length; i++)
            {
                LyricCue c = indexed[i].Value;
                if (i + 1 < indexed.Length && c.EndSec > indexed[i + 1].Value.StartSec)
                    c.EndSec = indexed[i + 1].Value.StartSec;
                if (c.EndSec > c.StartSec)
                    clean.Add(c);
            }
            return clean.ToArray();
        }

        public static List<string> SplitIntoEditChunks(string line, int maxWords = 3)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(line)) return result;
            string[] words = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return result;
            if (maxWords < 2) maxWords = 2;

            if (words.Length <= maxWords)
            {
                result.Add(string.Join(" ", words));
                return result;
            }

            // Avoid awkward 1-word orphans (e.g. 4 words -> 2+2 instead of 3+1)
            int i = 0;
            while (i < words.Length)
            {
                int rem = words.Length - i;
                int take = maxWords;
                if (rem == maxWords + 1 && maxWords == 3) take = 2;
                else if (rem < maxWords) take = rem;

                var sb = new StringBuilder();
                for (int j = 0; j < take; j++)
                {
                    if (j > 0) sb.Append(' ');
                    sb.Append(words[i + j]);
                }
                result.Add(sb.ToString());
                i += take;
            }
            return result;
        }

        static bool IsInstrumental(IDictionary<string, object> d)
        {
            object v;
            if (d == null || !d.TryGetValue("instrumental", out v) || v == null) return false;
            if (v is bool) return (bool)v;
            string s = v as string;
            return s != null && string.Equals(s.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        }

        // Rejects clearly broken/incomplete synced LRCs (sparse lines, credit-padded counts,
        // timestamp collisions, and tail-dropout uploads like 366s tracks ending at 106.5s).
        public static bool IsSparseOrBrokenLrc(string lrcText, double durationSec)
        {
            if (string.IsNullOrWhiteSpace(lrcText)) return true;
            List<KeyValuePair<double, string>> entries = ParseRawLrcEntries(lrcText, true);
            if (entries.Count == 0) return true;
            if (durationSec < 60.0) return false;

            int lyricLines = entries.Count;
            if (lyricLines < 10) return true;
            double linesPerMin = (lyricLines * 60.0) / durationSec;
            if (linesPerMin < 5.0) return true;

            // Reject broken timestamp collisions (> 30% zero-delta consecutive lines)
            int zeroDeltaCount = 0;
            for (int i = 1; i < entries.Count; i++)
            {
                if (Math.Abs(entries[i].Key - entries[i - 1].Key) < 0.001)
                    zeroDeltaCount++;
            }
            if (zeroDeltaCount * 100 > lyricLines * 30) return true;

            // Reject tail-dropout / partial uploads on full-length tracks
            if (durationSec >= 90.0)
            {
                double firstTs = entries[0].Key;
                double lastTs = entries[entries.Count - 1].Key;
                if (lastTs < durationSec * 0.48) return true;
                if ((lastTs - firstTs) < durationSec * 0.40) return true;
            }

            return false;
        }

        // Unified strict validator applied identically across /api/get, /api/search, and stitcher candidates.
        public static bool IsValidSyncedCandidate(string syncedLrc, bool instrumental, double hitDurationSec, double targetDurationSec, bool rejectSparse = true)
        {
            if (instrumental) return false;
            if (string.IsNullOrWhiteSpace(syncedLrc)) return false;

            if (targetDurationSec >= 15.0 && hitDurationSec > 10.0)
            {
                if (Math.Abs(hitDurationSec - targetDurationSec) > 15.0)
                    return false;
            }

            double validateDur = targetDurationSec >= 15.0 ? targetDurationSec : hitDurationSec;
            if (rejectSparse && IsSparseOrBrokenLrc(syncedLrc, validateDur))
                return false;

            return true;
        }

        public static bool ValidateLrclibGetJson(string jsonBody, double targetDurationSec, out string syncedLyrics, out string matchedMeta, out double hitDurationSec)
        {
            syncedLyrics = null;
            matchedMeta = "";
            hitDurationSec = 0.0;
            if (string.IsNullOrWhiteSpace(jsonBody)) return false;

            var obj = Json.ParseObject(jsonBody);
            if (obj == null) return false;

            bool instrumental = IsInstrumental(obj);
            string s = Json.Str(obj, "syncedLyrics");
            double parsedDur = ReadDouble(obj, "duration", 0.0);
            hitDurationSec = parsedDur > 10.0 ? parsedDur : targetDurationSec;

            if (!IsValidSyncedCandidate(s, instrumental, parsedDur, targetDurationSec, true))
                return false;

            syncedLyrics = s;
            string tn = Json.Str(obj, "trackName");
            string an = Json.Str(obj, "artistName");
            matchedMeta = (tn + (string.IsNullOrEmpty(an) ? "" : " - " + an)).Trim();
            return true;
        }

        sealed class LrclibCandidate
        {
            public long Id;
            public string Synced;
            public string TrackName;
            public string ArtistName;
            public double DurationSec;
            public int Score;
            public int LineCount;
        }

        static long ReadLong(IDictionary<string, object> d, string key, long fallback)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return fallback;
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        static List<LrclibCandidate> ScoreLrclibCandidates(
            string jsonArray,
            string targetTitle,
            string targetArtist,
            double targetDurationSec,
            bool enforceTargetDurationGate,
            bool rejectSparse)
        {
            var list = new List<LrclibCandidate>();
            if (string.IsNullOrWhiteSpace(jsonArray)) return list;
            object parsed = Json.Parse(jsonArray);
            var arr = parsed as System.Collections.IEnumerable;
            if (arr == null || parsed is string) return list;

            string normTitle = NormalizeTitle(targetTitle);
            string normArtist = NormalizeTitle(StripTopicSuffix(targetArtist));
            var titleTokens = SignificantTokens(normTitle);
            bool hasKnownArtist = normArtist.Length >= 2 && !IsLikelyGenericChannel(targetArtist);

            foreach (object item in arr)
            {
                var d = item as IDictionary<string, object>;
                if (d == null) continue;
                if (IsInstrumental(d)) continue;
                string synced = Json.Str(d, "syncedLyrics");
                if (string.IsNullOrWhiteSpace(synced)) continue;

                string trackName = Json.Str(d, "trackName");
                string artistName = Json.Str(d, "artistName");
                double dur = ReadDouble(d, "duration", 0.0);

                if (enforceTargetDurationGate)
                {
                    if (!IsValidSyncedCandidate(synced, false, dur, targetDurationSec, rejectSparse))
                        continue;
                }
                else
                {
                    if (rejectSparse && IsSparseOrBrokenLrc(synced, dur))
                        continue;
                }

                string nTrack = NormalizeTitle(trackName);
                string nArtist = NormalizeTitle(StripTopicSuffix(artistName));

                int score = 0;
                if (nTrack.Length > 0 && nTrack == normTitle) score += 1000;
                else if (nTrack.Length >= 3 && (ContainsPhrase(normTitle, nTrack) || ContainsPhrase(nTrack, normTitle))) score += 550;
                else
                {
                    var candTokens = SignificantTokens(nTrack);
                    int hits = 0;
                    foreach (string t in candTokens)
                        if (titleTokens.Contains(t)) hits++;
                    if (candTokens.Count > 0 && hits > 0)
                        score += (int)Math.Round(400.0 * hits / Math.Max(candTokens.Count, titleTokens.Count));
                }

                if (score < 250) continue;

                if (hasKnownArtist)
                {
                    bool artistMatched = false;
                    if (nArtist == normArtist) { score += 450; artistMatched = true; }
                    else if (ContainsPhrase(nArtist, normArtist) || ContainsPhrase(normArtist, nArtist)) { score += 250; artistMatched = true; }
                    else
                    {
                        var targetArtistToks = SignificantTokens(normArtist);
                        var candArtistToks = SignificantTokens(nArtist);
                        foreach (string at in targetArtistToks)
                        {
                            if (candArtistToks.Contains(at)) { artistMatched = true; break; }
                        }
                        if (artistMatched) score += 180;
                    }
                    // Never sing a completely wrong artist's namesake song (e.g. "Untitled")
                    if (!artistMatched) continue;
                }
                else
                {
                    // With no artist metadata, reject ambiguous 1-word titles (e.g. "Untitled", "Intro")
                    if (titleTokens.Count < 2) continue;
                }

                if (enforceTargetDurationGate && targetDurationSec > 10.0 && dur > 10.0)
                {
                    double diff = Math.Abs(targetDurationSec - dur);
                    if (diff <= 3.0) score += 350;
                    else if (diff <= 8.0) score += 200;
                    else if (diff <= 15.0) score += 50;
                }

                if (score >= 500)
                {
                    list.Add(new LrclibCandidate
                    {
                        Id = ReadLong(d, "id", 0),
                        Synced = synced,
                        TrackName = trackName,
                        ArtistName = artistName,
                        DurationSec = dur,
                        Score = score,
                        LineCount = ParseRawLrcEntries(synced, true).Count,
                    });
                }
            }

            return list;
        }

        // Chooses the best synced lyrics entry from a LRCLIB /api/search JSON array.
        public static string SelectBestLrclibSynced(string jsonArray, string targetTitle, string targetArtist, double targetDurationSec, out string matchedMeta, bool rejectSparse = false)
        {
            matchedMeta = "";
            List<LrclibCandidate> candidates = ScoreLrclibCandidates(
                jsonArray, targetTitle, targetArtist, targetDurationSec, true, rejectSparse);
            LrclibCandidate best = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (best == null || c.Score > best.Score || (c.Score == best.Score && c.LineCount > best.LineCount))
                    best = c;
            }
            if (best == null) return null;
            matchedMeta = (best.TrackName + (string.IsNullOrEmpty(best.ArtistName) ? "" : " - " + best.ArtistName)).Trim();
            return best.Synced;
        }

        // Stitches two component songs back-to-back for "A / B" medleys when |(durA + durB) - targetDurationSec| <= 6s.
        public static bool TrySelectStitchedMedley(
            string jsonArrayA,
            string jsonArrayB,
            string partA,
            string partB,
            string targetArtist,
            double targetDurationSec,
            out LyricCue[] stitchedCues,
            out string matchedMeta)
        {
            stitchedCues = null;
            matchedMeta = "";
            if (targetDurationSec < 90.0) return false;
            if (string.IsNullOrWhiteSpace(partA) || string.IsNullOrWhiteSpace(partB)) return false;

            string normArtist = NormalizeTitle(StripTopicSuffix(targetArtist));
            bool hasKnownArtist = normArtist.Length >= 2 && !IsLikelyGenericChannel(targetArtist);

            List<LrclibCandidate> candsA = ScoreLrclibCandidates(jsonArrayA, partA, targetArtist, 0.0, false, true);
            List<LrclibCandidate> candsB = ScoreLrclibCandidates(jsonArrayB, partB, targetArtist, 0.0, false, true);

            LrclibCandidate bestA = null;
            LrclibCandidate bestB = null;
            int bestScore = int.MinValue;
            double bestDiff = double.MaxValue;
            int bestLines = -1;

            for (int i = 0; i < candsA.Count; i++)
            {
                var a = candsA[i];
                if (a.DurationSec < 30.0 || a.DurationSec >= targetDurationSec - 25.0) continue;
                string normTrackA = NormalizeTitle(a.TrackName);
                string normArtA = NormalizeTitle(StripTopicSuffix(a.ArtistName));
                string syncA = a.Synced.Trim();

                for (int j = 0; j < candsB.Count; j++)
                {
                    var b = candsB[j];
                    if (b.DurationSec < 30.0) continue;

                    // Reject self/duplicate track stitching
                    if (a.Id > 0 && a.Id == b.Id) continue;
                    if (string.Equals(syncA, b.Synced.Trim(), StringComparison.Ordinal)) continue;
                    if (normTrackA == NormalizeTitle(b.TrackName) &&
                        normArtA == NormalizeTitle(StripTopicSuffix(b.ArtistName)) &&
                        Math.Abs(a.DurationSec - b.DurationSec) < 2.0)
                    {
                        continue;
                    }

                    // Without a known target artist, require A and B artists to match so we never stitch unrelated tracks.
                    if (!hasKnownArtist && !ArtistsMatch(a.ArtistName, b.ArtistName))
                        continue;

                    double diff = Math.Abs((a.DurationSec + b.DurationSec) - targetDurationSec);
                    if (diff > 6.0) continue;

                    int totalScore = a.Score + b.Score;
                    int totalLines = a.LineCount + b.LineCount;
                    bool better = (bestA == null) ||
                                  (totalScore > bestScore) ||
                                  (totalScore == bestScore && diff < bestDiff - 0.1) ||
                                  (totalScore == bestScore && Math.Abs(diff - bestDiff) <= 0.1 && totalLines > bestLines);
                    if (better)
                    {
                        bestA = a;
                        bestB = b;
                        bestScore = totalScore;
                        bestDiff = diff;
                        bestLines = totalLines;
                    }
                }
            }

            if (bestA == null || bestB == null) return false;

            LyricCue[] cuesA = ParseLrcToEditCues(bestA.Synced, bestA.DurationSec);
            LyricCue[] cuesB = ParseLrcToEditCues(bestB.Synced, bestB.DurationSec);
            if (cuesA.Length == 0 || cuesB.Length == 0) return false;

            // Tight back-to-back anchor (offsetB = bestA.DurationSec): only stitch within +-6.0s so we never
            // guess split interlude/outro padding on heavily padded YouTube uploads.
            double offsetB = bestA.DurationSec;
            var merged = new List<LyricCue>(cuesA.Length + cuesB.Length);
            merged.AddRange(cuesA);
            for (int i = 0; i < cuesB.Length; i++)
            {
                LyricCue c = cuesB[i];
                c.StartSec = Math.Round(c.StartSec + offsetB, 3);
                c.EndSec = Math.Round(c.EndSec + offsetB, 3);
                merged.Add(c);
            }
            merged.Sort((x, y) => x.StartSec.CompareTo(y.StartSec));
            var clean = new List<LyricCue>(merged.Count);
            for (int i = 0; i < merged.Count; i++)
            {
                LyricCue c = merged[i];
                if (i + 1 < merged.Count && c.EndSec > merged[i + 1].StartSec)
                    c.EndSec = merged[i + 1].StartSec;
                if (c.EndSec > c.StartSec)
                    clean.Add(c);
            }
            if (clean.Count == 0) return false;

            stitchedCues = clean.ToArray();
            string artist = !string.IsNullOrEmpty(bestA.ArtistName) ? bestA.ArtistName : bestB.ArtistName;
            matchedMeta = (bestA.TrackName + " + " + bestB.TrackName + (string.IsNullOrEmpty(artist) ? "" : " - " + artist)).Trim();
            return true;
        }
    }
}
