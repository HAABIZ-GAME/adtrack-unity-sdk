using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HaabizGames.AdTrack
{
    /// <summary>
    /// One install.record body. Field names match the server JSON.
    /// </summary>
    sealed class InstallRecordRequest
    {
        public string PlayerId = "";
        public string Platform = "";
        public string EventType = "install";
        public string DeviceId = "";
        public string AppVersion = "";
        public string UserAgent = "";
        public string AcceptLanguage = "";
        public string Timezone = "";
        public string Screen = "";
        public string Referrer = "";
        public string Fbclid = "";
        public string Gclid = "";
        public string Ttclid = "";
        public List<MetaReferrerRow> MetaInstallReferrers = new List<MetaReferrerRow>();
        public string Idfv = "";
        public string AdServicesToken = "";
    }

    /// <summary>
    /// Parsed install.record result. Unauthorized is HTTP 401 and is not saved.
    /// </summary>
    sealed class ParsedRecord
    {
        public bool Ok;
        public bool Retry;
        public bool Unauthorized;
        public string ErrorMessage = "";
        public ConversionData Result;
    }

    sealed class TransportResponse
    {
        public bool NetworkError;
        public int StatusCode;
        public string Body = "";
    }

    interface ITransport
    {
        bool TryPost(string route, string json, Action<TransportResponse> onDone);
    }

    /// <summary>
    /// The only place that knows the install.record path, bearer header, and JSON shape.
    /// </summary>
    static class ArpcClient
    {
        public const string InstallRoute = "/install.record";
        public const string EventRoute = "/event.record";
        public const string AuthorizationHeader = "Authorization";
        public const string DevKeyHeader = "x-dev-key";

        public static string CleanDevKey(string devKey)
        {
            if (string.IsNullOrEmpty(devKey)) return "";
            string key = devKey.Trim();
            if (key.Length == 0) return "";
            if (key.IndexOf('\r') >= 0 || key.IndexOf('\n') >= 0) return "";
            return key;
        }

        public static string AuthorizationValue(string apiKey)
        {
            if (string.IsNullOrEmpty(apiKey)) return "";
            string key = apiKey.Trim();
            if (key.IndexOf('\r') >= 0 || key.IndexOf('\n') >= 0) return "";
            const string prefix = "Bearer ";
            if (key.Length >= prefix.Length &&
                string.Compare(key, 0, prefix, 0, prefix.Length, StringComparison.OrdinalIgnoreCase) == 0)
            {
                key = key.Substring(prefix.Length).Trim();
            }
            if (key.Length == 0 || key.IndexOf('\r') >= 0 || key.IndexOf('\n') >= 0) return "";
            return prefix + key;
        }

        public static void WriteHeaders(Action<string, string> set, string userAgent, string gameVersion, string gamePlatform, string devKey, Action<Action<string, string>> extra)
        {
            if (set == null) return;
            set("Content-Type", "application/json; charset=utf-8");
            set("Accept", "application/json");
            if (!string.IsNullOrEmpty(userAgent)) set("User-Agent", userAgent);
            if (!string.IsNullOrEmpty(gameVersion)) set("x-game-version", gameVersion);
            if (!string.IsNullOrEmpty(gamePlatform)) set("x-game-platform", gamePlatform);
            if (extra != null) extra(set);
            string key = CleanDevKey(devKey);
            if (key.Length > 0) set(DevKeyHeader, key);
        }

        public static string WriteEvent(string clientEventId, string playerId, string name, IDictionary<string, string> values)
        {
            var sb = new StringBuilder(128);
            sb.Append('{');
            WritePair(sb, "clientEventId", clientEventId, true);
            WritePair(sb, "playerId", playerId, false);
            WritePair(sb, "name", name, false);
            sb.Append(',');
            sb.Append(JsonText.Quote("params"));
            sb.Append(':');
            sb.Append(WriteStringMap(values));
            sb.Append('}');
            return sb.ToString();
        }

        public static string WriteStringMap(IDictionary<string, string> values)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            if (values != null)
            {
                foreach (KeyValuePair<string, string> pair in values)
                {
                    if (pair.Key == null) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(JsonText.Quote(pair.Key));
                    sb.Append(':');
                    sb.Append(JsonText.Quote(pair.Value ?? ""));
                }
            }
            sb.Append('}');
            return sb.ToString();
        }

        public static string WriteRecord(InstallRecordRequest request)
        {
            if (request == null) request = new InstallRecordRequest();
            var sb = new StringBuilder(256);
            sb.Append('{');
            WritePair(sb, "playerId", request.PlayerId, true);
            WritePair(sb, "platform", request.Platform, false);
            WritePair(sb, "eventType", request.EventType, false);
            WritePair(sb, "deviceId", request.DeviceId, false);
            WritePair(sb, "appVersion", request.AppVersion, false);
            WritePair(sb, "userAgent", request.UserAgent, false);
            WritePair(sb, "acceptLanguage", request.AcceptLanguage, false);
            WritePair(sb, "timezone", request.Timezone, false);
            WritePair(sb, "screen", request.Screen, false);
            WritePair(sb, "referrer", request.Referrer, false);
            WritePair(sb, "fbclid", request.Fbclid, false);
            WritePair(sb, "gclid", request.Gclid, false);
            WritePair(sb, "ttclid", request.Ttclid, false);
            if (!string.IsNullOrEmpty(request.Idfv)) WritePair(sb, "idfv", request.Idfv, false);
            if (!string.IsNullOrEmpty(request.AdServicesToken)) WritePair(sb, "adServicesToken", request.AdServicesToken, false);
            sb.Append(',');
            sb.Append(JsonText.Quote("metaInstallReferrers"));
            sb.Append(":[");
            if (request.MetaInstallReferrers != null)
            {
                for (int i = 0; i < request.MetaInstallReferrers.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(WriteMetaReferrer(request.MetaInstallReferrers[i]));
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static string WriteMetaReferrer(MetaReferrerRow row)
        {
            if (row == null) row = new MetaReferrerRow();
            var sb = new StringBuilder(128);
            sb.Append('{');
            WritePair(sb, "source", row.Source, true);
            WritePair(sb, "installReferrer", row.InstallReferrer, false);
            sb.Append(',');
            sb.Append(JsonText.Quote("isClickThrough"));
            sb.Append(row.IsClickThrough ? ":true" : ":false");
            sb.Append(',');
            sb.Append(JsonText.Quote("actualTimestamp"));
            sb.Append(':');
            sb.Append(row.ActualTimestamp.ToString(CultureInfo.InvariantCulture));
            sb.Append('}');
            return sb.ToString();
        }

        public static ParsedRecord Read(TransportResponse response)
        {
            if (response == null || response.NetworkError || response.StatusCode == 0)
                return Retry("network");
            if (response.StatusCode == 401 || response.StatusCode == 403)
                return Unauthorized();
            if (response.StatusCode == 413)
                return Fail("payload too large");
            if (response.StatusCode == 408 || response.StatusCode == 429 || response.StatusCode >= 500)
                return Retry("status " + response.StatusCode.ToString(CultureInfo.InvariantCulture));
            if (response.StatusCode == 400)
                return Fail("bad request");
            if (response.StatusCode != 200)
                return Retry("status " + response.StatusCode.ToString(CultureInfo.InvariantCulture));

            JsonValue root;
            if (!JsonText.TryParse(response.Body, out root) || root == null || root.Kind != JsonKind.Object)
                return Retry("bad response");

            if (!root.Bool("ok"))
            {
                JsonValue error = root.ObjectValue("error");
                string code = error == null ? "" : error.String("code");
                string message = error == null ? "" : error.String("message");
                if (code == "unknown" || (code.Length == 0 && message.Length == 0))
                    return Retry(message.Length == 0 ? "unknown" : message);
                return Fail(message.Length == 0 ? code : message);
            }

            JsonValue result = root.ObjectValue("result");
            var data = new ConversionData();
            if (result != null)
            {
                data.InstallId = result.String("id");
                data.ClickId = result.String("clickId");
                data.MatchType = result.String("matchType");
                data.IsOrganic = result.Bool("isOrganic");
                data.MediaSource = result.String("mediaSource");
                data.Campaign = result.String("campaign");
                data.CampaignId = result.String("campaignId");
                data.AdsetId = result.String("adsetId");
                data.AdId = result.String("adId");
                data.ViewThrough = result.Bool("viewThrough");
            }
            return new ParsedRecord { Ok = true, Result = data };
        }

        static void WritePair(StringBuilder sb, string name, string value, bool first)
        {
            if (!first) sb.Append(',');
            sb.Append(JsonText.Quote(name));
            sb.Append(':');
            sb.Append(JsonText.Quote(value ?? ""));
        }

        static ParsedRecord Retry(string message)
        {
            return new ParsedRecord { Retry = true, ErrorMessage = message ?? "" };
        }

        static ParsedRecord Fail(string message)
        {
            return new ParsedRecord { ErrorMessage = message ?? "" };
        }

        static ParsedRecord Unauthorized()
        {
            return new ParsedRecord { Unauthorized = true, ErrorMessage = "unauthorized" };
        }
    }

    static class RetrySchedule
    {
        public const long CapMs = 5L * 60L * 1000L;

        public static long DelayMs(int attempts)
        {
            if (attempts < 1) attempts = 1;
            long ms = 1000;
            for (int i = 1; i < attempts; i++)
            {
                if (ms > CapMs / 2) return CapMs;
                ms *= 2;
            }
            return ms > CapMs ? CapMs : ms;
        }
    }

    enum JsonKind
    {
        Null,
        Bool,
        String,
        Number,
        Object
    }

    sealed class JsonValue
    {
        public JsonKind Kind;
        public bool BoolValue;
        public string Text = "";
        public Dictionary<string, JsonValue> Object;

        public bool Bool(string key)
        {
            JsonValue value;
            if (Object == null || !Object.TryGetValue(key, out value) || value == null) return false;
            return value.Kind == JsonKind.Bool && value.BoolValue;
        }

        public string String(string key)
        {
            JsonValue value;
            if (Object == null || !Object.TryGetValue(key, out value) || value == null) return "";
            if (value.Kind == JsonKind.String || value.Kind == JsonKind.Number) return value.Text ?? "";
            return "";
        }

        public JsonValue ObjectValue(string key)
        {
            JsonValue value;
            if (Object == null || !Object.TryGetValue(key, out value) || value == null) return null;
            if (value.Kind != JsonKind.Object) return null;
            return value;
        }

        public long Long(string key)
        {
            string text = String(key);
            long number;
            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                return number;
            return 0;
        }
    }

    static class JsonText
    {
        public static string Quote(string value)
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

        public static bool TryParse(string text, out JsonValue value)
        {
            value = null;
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                var parser = new JsonParser(text);
                value = parser.Parse();
                return value != null;
            }
            catch (FormatException)
            {
                value = null;
                return false;
            }
        }

        sealed class JsonParser
        {
            readonly string _text;
            int _index;

            public JsonParser(string text)
            {
                _text = text ?? "";
            }

            public JsonValue Parse()
            {
                JsonValue value = ReadValue();
                Skip();
                if (_index != _text.Length) throw new FormatException("trailing");
                return value;
            }

            JsonValue ReadValue()
            {
                Skip();
                if (_index >= _text.Length) throw new FormatException("end");
                char c = _text[_index];
                if (c == '{') return ReadObject();
                if (c == '"') return new JsonValue { Kind = JsonKind.String, Text = ReadString() };
                if (c == 't')
                {
                    ReadLiteral("true");
                    return new JsonValue { Kind = JsonKind.Bool, BoolValue = true };
                }
                if (c == 'f')
                {
                    ReadLiteral("false");
                    return new JsonValue { Kind = JsonKind.Bool, BoolValue = false };
                }
                if (c == 'n')
                {
                    ReadLiteral("null");
                    return new JsonValue { Kind = JsonKind.Null };
                }
                if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                throw new FormatException("value");
            }

            JsonValue ReadObject()
            {
                Expect('{');
                var map = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
                Skip();
                if (Peek('}'))
                {
                    _index++;
                    return new JsonValue { Kind = JsonKind.Object, Object = map };
                }
                while (true)
                {
                    Skip();
                    string key = ReadString();
                    Skip();
                    Expect(':');
                    JsonValue child = ReadValue();
                    map[key] = child;
                    Skip();
                    if (Peek('}'))
                    {
                        _index++;
                        break;
                    }
                    Expect(',');
                }
                return new JsonValue { Kind = JsonKind.Object, Object = map };
            }

            JsonValue ReadNumber()
            {
                int start = _index;
                if (Peek('-')) _index++;
                while (_index < _text.Length)
                {
                    char c = _text[_index];
                    if ((c >= '0' && c <= '9') || c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-')
                    {
                        _index++;
                        continue;
                    }
                    break;
                }
                if (_index == start) throw new FormatException("number");
                return new JsonValue { Kind = JsonKind.Number, Text = _text.Substring(start, _index - start) };
            }

            string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (_index < _text.Length)
                {
                    char c = _text[_index++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (_index >= _text.Length) throw new FormatException("escape");
                    char esc = _text[_index++];
                    switch (esc)
                    {
                        case '"':
                        case '\\':
                        case '/':
                            sb.Append(esc);
                            break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_index + 4 > _text.Length) throw new FormatException("unicode");
                            int code = int.Parse(_text.Substring(_index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            sb.Append((char)code);
                            _index += 4;
                            break;
                        default:
                            throw new FormatException("escape");
                    }
                }
                throw new FormatException("string");
            }

            void ReadLiteral(string literal)
            {
                if (_index + literal.Length > _text.Length ||
                    string.Compare(_text, _index, literal, 0, literal.Length, StringComparison.Ordinal) != 0)
                    throw new FormatException("literal");
                _index += literal.Length;
            }

            void Expect(char c)
            {
                if (_index >= _text.Length || _text[_index] != c) throw new FormatException("expect");
                _index++;
            }

            bool Peek(char c)
            {
                return _index < _text.Length && _text[_index] == c;
            }

            void Skip()
            {
                while (_index < _text.Length)
                {
                    char c = _text[_index];
                    if (c != ' ' && c != '\t' && c != '\n' && c != '\r') return;
                    _index++;
                }
            }
        }
    }
}
