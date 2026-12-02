using System;
using System.Collections.Generic;
using System.Text;

namespace HaabizGames.AdTrack
{
    /// <summary>
    /// Result of a stored install. MatchType is referrer, meta_referrer, google_referrer, click, idfv, fingerprint, or none.
    /// </summary>
    public sealed class ConversionData
    {
        public string InstallId = "";
        public string ClickId = "";
        public string MatchType = "";
        public bool IsOrganic;
        public string MediaSource = "";
        public string Campaign = "";
        public string CampaignId = "";
        public string AdsetId = "";
        public string AdId = "";
        public bool ViewThrough;
    }

    /// <summary>
    /// One Meta Install Referrer row. InstallReferrer stays encrypted. The server decrypts it.
    /// </summary>
    sealed class MetaReferrerRow
    {
        public string Source = "";
        public string InstallReferrer = "";
        public bool IsClickThrough;
        public long ActualTimestamp;
    }

    /// <summary>
    /// A Play install referrer or a launch URL. IsDeferred is true for the Play referrer.
    /// </summary>
    public sealed class DeepLinkData
    {
        public bool IsDeferred;
        public string Raw = "";
        public string ClickId = "";
        public IReadOnlyDictionary<string, string> Parameters;
    }

    sealed class DeviceFacts
    {
        public string Platform = "pc";
        public string DeviceId = "";
        public string AppVersion = "";
        public string UserAgent = "";
        public string AcceptLanguage = "";
        public string Timezone = "";
        public string Screen = "";
        public string Referrer = "";
        public bool ReferrerIsDeferred;
        public List<MetaReferrerRow> MetaReferrers = new List<MetaReferrerRow>();
        public string Idfv = "";
        public string AdServicesToken = "";
    }

    /// <summary>
    /// One SKAdNetwork or AdAttributionKit conversion value. Fine is 0 to 63. Coarse is low, medium, or high.
    /// LockWindow ends the current postback window early.
    /// </summary>
    public sealed class SkanValue
    {
        public int Fine;
        public string Coarse = "low";
        public bool LockWindow;
    }

    /// <summary>
    /// Picks the conversion value to send. The key "first_launch" is used on the first launch.
    /// Other keys are event names from LogEvent. A value is sent only when Fine is higher than the last sent value.
    /// </summary>
    static class SkanPlan
    {
        public const string FirstLaunch = "first_launch";

        public static SkanValue Pick(IDictionary<string, SkanValue> map, string key, int lastFine)
        {
            if (map == null || string.IsNullOrEmpty(key)) return null;
            SkanValue value;
            if (!map.TryGetValue(key, out value) || value == null) return null;
            if (value.Fine < 0 || value.Fine > 63) return null;
            if (key != FirstLaunch && value.Fine <= lastFine) return null;
            return new SkanValue
            {
                Fine = value.Fine,
                Coarse = Coarse(value.Coarse),
                LockWindow = value.LockWindow
            };
        }

        public static string Coarse(string value)
        {
            switch ((value ?? "").Trim().ToLowerInvariant())
            {
                case "medium": return "medium";
                case "high": return "high";
                default: return "low";
            }
        }
    }

    static class Platforms
    {
        public static string Normalize(string platform)
        {
            if (string.IsNullOrEmpty(platform)) return "pc";
            switch (platform.Trim().ToLowerInvariant())
            {
                case "android": return "android";
                case "ios": return "ios";
                case "steam": return "steam";
                default: return "pc";
            }
        }
    }

    static class SignalText
    {
        public static string UserAgent(string sdkVersion, string unityVersion, string platform, string operatingSystem)
        {
            return TrimJoin(new[]
            {
                "AdTrack/" + (sdkVersion ?? ""),
                "Unity/" + (unityVersion ?? ""),
                platform ?? "",
                operatingSystem ?? ""
            });
        }

        public static string Screen(int width, int height)
        {
            if (width <= 0 || height <= 0) return "";
            return width.ToString() + "x" + height.ToString();
        }

        public static string ChooseReferrer(string playReferrer, string launchQuery)
        {
            if (!string.IsNullOrEmpty(playReferrer)) return playReferrer;
            return launchQuery ?? "";
        }

        static string TrimJoin(string[] parts)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i] == null ? "" : parts[i].Trim();
                if (part.Length == 0) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(part);
            }
            return sb.ToString();
        }
    }

    static class LanguageTag
    {
        public static string FromUnityName(string name)
        {
            switch (name)
            {
                case "English": return "en";
                case "Thai": return "th";
                case "Japanese": return "ja";
                case "Korean": return "ko";
                case "Chinese":
                case "ChineseSimplified": return "zh-Hans";
                case "ChineseTraditional": return "zh-Hant";
                case "French": return "fr";
                case "German": return "de";
                case "Spanish": return "es";
                case "Portuguese": return "pt";
                case "Russian": return "ru";
                case "Indonesian": return "id";
                case "Vietnamese": return "vi";
                case "Arabic": return "ar";
                case "Hindi": return "hi";
                case "Italian": return "it";
                case "Turkish": return "tr";
                case "Dutch": return "nl";
                case "Polish": return "pl";
                case "Swedish": return "sv";
                case "Finnish": return "fi";
                case "Danish": return "da";
                case "Norwegian": return "no";
                case "Czech": return "cs";
                case "Hungarian": return "hu";
                case "Romanian": return "ro";
                case "Ukrainian": return "uk";
                case "Greek": return "el";
                case "Hebrew": return "he";
                default: return "";
            }
        }
    }

    static class QueryString
    {
        public static Dictionary<string, string> Parse(string text)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return map;
            string query = text.Trim();
            int scheme = query.IndexOf("://", StringComparison.Ordinal);
            int question = query.IndexOf('?');
            if (scheme >= 0 && question >= 0) query = query.Substring(question + 1);
            else if (query.StartsWith("?", StringComparison.Ordinal)) query = query.Substring(1);
            int hash = query.IndexOf('#');
            if (hash >= 0) query = query.Substring(0, hash);

            string[] pairs = query.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                string pair = pairs[i];
                if (pair.Length == 0) continue;
                int eq = pair.IndexOf('=');
                string rawKey = eq >= 0 ? pair.Substring(0, eq) : pair;
                string rawValue = eq >= 0 ? pair.Substring(eq + 1) : "";
                string key = Decode(rawKey);
                if (key.Length == 0) continue;
                map[key] = Decode(rawValue);
            }
            return map;
        }

        public static string ClickId(string referrer)
        {
            return ClickId(referrer, 0);
        }

        public static void PaidIds(string text, out string fbclid, out string gclid, out string ttclid)
        {
            fbclid = "";
            gclid = "";
            ttclid = "";
            PaidIds(text, 0, ref fbclid, ref gclid, ref ttclid);
        }

        static void PaidIds(string text, int depth, ref string fbclid, ref string gclid, ref string ttclid)
        {
            if (string.IsNullOrEmpty(text) || depth > 2) return;
            Dictionary<string, string> map = Parse(text);
            string value;
            if (fbclid.Length == 0 && map.TryGetValue("fbclid", out value)) fbclid = value ?? "";
            if (gclid.Length == 0 && map.TryGetValue("gclid", out value)) gclid = value ?? "";
            if (ttclid.Length == 0 && map.TryGetValue("ttclid", out value)) ttclid = value ?? "";
            string nested;
            if (map.TryGetValue("referrer", out nested))
                PaidIds(nested, depth + 1, ref fbclid, ref gclid, ref ttclid);
        }

        static string ClickId(string referrer, int depth)
        {
            if (string.IsNullOrEmpty(referrer) || depth > 2) return "";
            Dictionary<string, string> map = Parse(referrer);
            string id;
            if (map.TryGetValue("adtrack_click", out id) && !string.IsNullOrEmpty(id)) return id;
            string nested;
            if (map.TryGetValue("referrer", out nested) && !string.IsNullOrEmpty(nested) && nested != referrer)
                return ClickId(nested, depth + 1);
            return "";
        }

        public static string Decode(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string text = raw.Replace("+", " ");
            try
            {
                return Uri.UnescapeDataString(text);
            }
            catch (UriFormatException)
            {
                return text;
            }
        }
    }

    static class LaunchArguments
    {
        static readonly string[] TrackedKeys =
        {
            "adtrack_click",
            "utm_source",
            "utm_medium",
            "utm_campaign",
            "utm_content",
            "utm_term",
            "fbclid",
            "gclid",
            "ttclid"
        };

        public static string FromArguments(string[] args)
        {
            if (args == null || args.Length == 0) return "";
            var parts = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.IsNullOrEmpty(arg)) continue;
                if (arg.IndexOf("://", StringComparison.Ordinal) >= 0 || arg.StartsWith("?", StringComparison.Ordinal))
                {
                    string query = QueryOf(arg);
                    if (query.Length > 0) return query;
                }
                string trimmed = arg.TrimStart('-');
                int eq = trimmed.IndexOf('=');
                if (eq <= 0) continue;
                string key = trimmed.Substring(0, eq);
                if (!IsTracked(key)) continue;
                string value = trimmed.Substring(eq + 1);
                parts.Add(Uri.EscapeDataString(key) + "=" + Uri.EscapeDataString(value));
            }
            return string.Join("&", parts.ToArray());
        }

        static string QueryOf(string url)
        {
            int question = url.IndexOf('?');
            if (question < 0 || question == url.Length - 1) return "";
            string query = url.Substring(question + 1);
            int hash = query.IndexOf('#');
            if (hash >= 0) query = query.Substring(0, hash);
            return query;
        }

        static bool IsTracked(string key)
        {
            for (int i = 0; i < TrackedKeys.Length; i++)
            {
                if (string.Equals(TrackedKeys[i], key, StringComparison.Ordinal)) return true;
            }
            return false;
        }
    }

    static class DeepLinkRead
    {
        public static DeepLinkData FromRaw(string raw, bool deferred)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            Dictionary<string, string> map = QueryString.Parse(raw);
            if (map.Count == 0) return null;
            return new DeepLinkData
            {
                IsDeferred = deferred,
                Raw = raw,
                ClickId = QueryString.ClickId(raw),
                Parameters = map
            };
        }
    }
}
