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
            @"\s*(?:-\s*youtube|\|\s*youtube|-\s*topic|\|\s*lyrics?|-\s*lyrics?|official\s+(?:music\s+)?video|official\s+audio|full\s+song|lyric(?:s)?\s+video)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex NonWordRegex = new Regex(@"[^\p{L}\p{N}\s]+", RegexOptions.Compiled);
        static readonly Regex MultiSpaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        static readonly Regex LrcTagRegex = new Regex(@"\[(\d{1,2}):(\d{2})(?:[\.:](\d{1,3}))?\]", RegexOptions.Compiled);
        static readonly Regex LrcOffsetRegex = new Regex(@"^\s*\[offset\s*:\s*([+-]?\d+)\s*\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);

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

        // Chrome YouTube quirk fix:
        // GSMTC TimelineProperties.Position goes stale between seeks/pauses, so advance by (UtcNow - LastUpdatedTime).
        public static double ComputeEffectivePositionSec(MediaSnapshot snap, DateTime utcNow)
        {
            double pos = snap.PositionSec;
            if (double.IsNaN(pos) || double.IsInfinity(pos) || pos < 0) pos = 0;

            if (snap.IsPlaying)
            {
                DateTimeOffset nowOffset = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), TimeSpan.Zero);
                if (snap.LastUpdatedUtc.Year >= 2000)
                {
                    double elapsed = (nowOffset - snap.LastUpdatedUtc).TotalSeconds;
                    if (elapsed > 0 && elapsed < 3600)
                        pos += elapsed;
                }
                else if (snap.CapturedUtc.Year >= 2000)
                {
                    double elapsed = (utcNow - snap.CapturedUtc).TotalSeconds;
                    if (elapsed > 0 && elapsed < 3600)
                        pos += elapsed;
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
            string[] parts = Regex.Split(s, @"\s*(?:,|&|\bfeat\.?\b|\bft\.?\b|\band\b|\bx\b)\s*", RegexOptions.IgnoreCase);
            foreach (string p in parts)
            {
                string t = p.Trim();
                if (t.Length >= 2) return t;
            }
            return s;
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

        // Parses a synced .lrc string into crisp 2-3 word edit-style cues evenly timed across each line's window.
        public static LyricCue[] ParseLrcToEditCues(string lrcText, double durationSec = 0)
        {
            if (string.IsNullOrWhiteSpace(lrcText)) return new LyricCue[0];

            double lrcOffsetMs = 0.0;
            var rawLines = new List<KeyValuePair<double, string>>();
            string[] lines = lrcText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            foreach (string rawLine in lines)
            {
                if (string.IsNullOrWhiteSpace(rawLine)) continue;
                var om = LrcOffsetRegex.Match(rawLine);
                if (om.Success)
                {
                    double parsed;
                    if (double.TryParse(om.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                        lrcOffsetMs = parsed;
                    continue;
                }

                var matches = LrcTagRegex.Matches(rawLine);
                if (matches.Count == 0) continue;

                int textStart = matches[matches.Count - 1].Index + matches[matches.Count - 1].Length;
                string lyric = rawLine.Substring(textStart).Trim();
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
                    rawLines.Add(new KeyValuePair<double, string>(ts, lyric));
                }
            }

            if (rawLines.Count == 0) return new LyricCue[0];
            rawLines.Sort((a, b) => a.Key.CompareTo(b.Key));

            var cues = new List<LyricCue>();
            for (int i = 0; i < rawLines.Count; i++)
            {
                double start = rawLines[i].Key;
                double nextStart = (i + 1 < rawLines.Count)
                    ? rawLines[i + 1].Key
                    : (durationSec > start + 0.5 ? Math.Min(durationSec, start + 4.5) : start + 3.6);
                double window = nextStart - start;
                if (window < 0.25) window = 0.25;
                // Cap single line duration so long instrumental breaks show musical notes instead of frozen text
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
                for (int c = 0; c < chunks.Count; c++)
                {
                    double dur = window * (weights[c] / totalWeight);
                    double end = (c == chunks.Count - 1) ? (start + window - 0.03) : (cursor + dur - 0.02);
                    if (end <= cursor + 0.12) end = cursor + 0.12;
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
            return cues.ToArray();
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

        // Rejects clearly broken/incomplete synced LRCs (e.g. a 7-line upload for a 4-minute track).
        public static bool IsSparseOrBrokenLrc(string lrcText, double durationSec)
        {
            if (string.IsNullOrWhiteSpace(lrcText)) return true;
            if (durationSec < 60.0) return false;

            int lyricLines = 0;
            string[] lines = lrcText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string rawLine = lines[i];
                if (string.IsNullOrWhiteSpace(rawLine)) continue;
                var matches = LrcTagRegex.Matches(rawLine);
                if (matches.Count == 0) continue;
                int textStart = matches[matches.Count - 1].Index + matches[matches.Count - 1].Length;
                string lyric = rawLine.Substring(textStart).Trim().Trim('\u266A', '\u266B', ' ', '\t');
                if (lyric.Length > 0) lyricLines += matches.Count;
            }

            if (lyricLines < 10) return true;
            double linesPerMin = (lyricLines * 60.0) / durationSec;
            return linesPerMin < 5.0;
        }

        // Chooses the best synced lyrics entry from a LRCLIB /api/search JSON array.
        public static string SelectBestLrclibSynced(string jsonArray, string targetTitle, string targetArtist, double targetDurationSec, out string matchedMeta, bool rejectSparse = false)
        {
            matchedMeta = "";
            if (string.IsNullOrWhiteSpace(jsonArray)) return null;
            object parsed = Json.Parse(jsonArray);
            var arr = parsed as System.Collections.IEnumerable;
            if (arr == null || parsed is string) return null;

            string normTitle = NormalizeTitle(targetTitle);
            string normArtist = NormalizeTitle(StripTopicSuffix(targetArtist));
            var titleTokens = SignificantTokens(normTitle);

            string bestSynced = null;
            int bestScore = 0;
            string bestMeta = "";

            foreach (object item in arr)
            {
                var d = item as IDictionary<string, object>;
                if (d == null) continue;
                string synced = Json.Str(d, "syncedLyrics");
                if (string.IsNullOrWhiteSpace(synced)) continue;

                string trackName = Json.Str(d, "trackName");
                string artistName = Json.Str(d, "artistName");
                double dur = ReadDouble(d, "duration", 0);
                if (rejectSparse && IsSparseOrBrokenLrc(synced, dur > 10 ? dur : targetDurationSec)) continue;

                string nTrack = NormalizeTitle(trackName);
                string nArtist = NormalizeTitle(artistName);

                int score = 0;
                if (nTrack.Length > 0 && nTrack == normTitle) score += 1000;
                else if (nTrack.Length >= 3 && (normTitle.Contains(nTrack) || nTrack.Contains(normTitle))) score += 550;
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

                bool hasKnownArtist = normArtist.Length >= 2 && !IsLikelyGenericChannel(targetArtist);
                if (hasKnownArtist)
                {
                    bool artistMatched = false;
                    if (nArtist == normArtist) { score += 450; artistMatched = true; }
                    else if (nArtist.Contains(normArtist) || normArtist.Contains(nArtist)) { score += 250; artistMatched = true; }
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

                if (targetDurationSec > 10 && dur > 10)
                {
                    double diff = Math.Abs(targetDurationSec - dur);
                    if (diff <= 3.0) score += 350;
                    else if (diff <= 8.0) score += 200;
                    else if (diff <= 20.0) score += 50;
                    else if (diff > 45.0) score -= 500;
                }

                if (score > bestScore && score >= 500)
                {
                    bestScore = score;
                    bestSynced = synced;
                    bestMeta = (trackName + (string.IsNullOrEmpty(artistName) ? "" : " - " + artistName)).Trim();
                }
            }

            matchedMeta = bestMeta;
            return bestSynced;
        }
    }
}
