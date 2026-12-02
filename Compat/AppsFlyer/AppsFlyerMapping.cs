using System;
using System.Globalization;
using System.Text;
using HaabizGames.AdTrack;

namespace AppsFlyerSDK
{
    static class EndpointMap
    {
        public const string DefaultHost = "http://localhost:8080";
        public const string HostResource = "AdTrackHost";

        public struct Choice
        {
            public string Endpoint;
            public string DevKey;
        }

        public static Choice Resolve(string devKey, string hostOverride, string resourceText)
        {
            string legacy = Normalize(devKey);
            if (legacy.Length > 0)
                return new Choice { Endpoint = legacy, DevKey = "" };

            string key = CleanDevKey(devKey);
            if (!string.IsNullOrWhiteSpace(hostOverride))
                return new Choice { Endpoint = Normalize(hostOverride), DevKey = key };

            string host = Normalize(resourceText);
            if (host.Length == 0)
                host = Normalize(DefaultHost);
            return new Choice { Endpoint = host, DevKey = key };
        }

        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string value = text.Trim();
            if (value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return value.TrimEnd('/');
            return "";
        }

        static string CleanDevKey(string devKey)
        {
            if (string.IsNullOrEmpty(devKey)) return "";
            string key = devKey.Trim();
            if (key.IndexOf('\r') >= 0 || key.IndexOf('\n') >= 0) return "";
            return key;
        }
    }

    static class AttributionJson
    {
        public static string FromConversion(ConversionData data)
        {
            bool organic = data == null || data.IsOrganic;
            string status = organic ? "Organic" : "Non-organic";
            string source = data == null ? "" : data.MediaSource ?? "";
            string campaign = data == null ? "" : data.Campaign ?? "";
            string click = data == null ? "" : data.ClickId ?? "";
            string match = data == null ? "" : data.MatchType ?? "";
            return "{"
                + Quote("af_status") + ":" + Quote(status)
                + "," + Quote("media_source") + ":" + Quote(source)
                + "," + Quote("campaign") + ":" + Quote(campaign)
                + "," + Quote("click_id") + ":" + Quote(click)
                + "," + Quote("campaign_id") + ":" + Quote(data == null ? "" : data.CampaignId ?? "")
                + "," + Quote("adset_id") + ":" + Quote(data == null ? "" : data.AdsetId ?? "")
                + "," + Quote("ad_id") + ":" + Quote(data == null ? "" : data.AdId ?? "")
                + "," + Quote("is_view_through") + ":" + (data != null && data.ViewThrough ? "true" : "false")
                + "," + Quote("match_type") + ":" + Quote(match)
                + "," + Quote("is_organic") + ":" + (organic ? "true" : "false")
                + "}";
        }

        static string Quote(string value)
        {
            if (value == null) value = "";
            var sb = new StringBuilder(value.Length + 2);
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
