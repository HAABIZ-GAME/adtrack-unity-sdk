using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HaabizGames.AdTrack
{
    interface IClock
    {
        long UnixMs { get; }
    }

    sealed class SystemClock : IClock
    {
        public long UnixMs
        {
            get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }
        }
    }

    interface IInstallStateStore
    {
        InstallState Load();
        void Save(InstallState state);
    }

    sealed class MemoryInstallStateStore : IInstallStateStore
    {
        InstallState _state;

        public InstallState Load()
        {
            return _state == null ? null : _state.Copy();
        }

        public void Save(InstallState state)
        {
            _state = state == null ? null : state.Copy();
        }
    }

    sealed class InstallState
    {
        public string PlayerId = "";
        public string SteamId = "";
        public bool Started;
        public bool Stopped;
        public bool FactsReady;
        public bool InstallSent;
        public bool PermanentlyFailed;
        public int Attempts;
        public long NextAttemptUnixMs;
        public string Platform = "pc";
        public string DeviceId = "";
        public string AppVersion = "";
        public string UserAgent = "";
        public string AcceptLanguage = "";
        public string Timezone = "";
        public string Screen = "";
        public string Referrer = "";
        public bool ReferrerIsDeferred;
        public string Idfv = "";
        public string AdServicesToken = "";
        public bool DeepLinkDelivered;
        public string ResultInstallId = "";
        public string ClickId = "";
        public string MatchType = "";
        public bool IsOrganic;
        public string MediaSource = "";
        public string Campaign = "";
        public string CampaignId = "";
        public string AdsetId = "";
        public string AdId = "";
        public bool ViewThrough;
        public List<MetaReferrerRow> MetaReferrers = new List<MetaReferrerRow>();
        public string EventBlob = "";

        public InstallState Copy()
        {
            return new InstallState
            {
                PlayerId = PlayerId,
                SteamId = SteamId,
                Started = Started,
                Stopped = Stopped,
                FactsReady = FactsReady,
                InstallSent = InstallSent,
                PermanentlyFailed = PermanentlyFailed,
                Attempts = Attempts,
                NextAttemptUnixMs = NextAttemptUnixMs,
                Platform = Platform,
                DeviceId = DeviceId,
                AppVersion = AppVersion,
                UserAgent = UserAgent,
                AcceptLanguage = AcceptLanguage,
                Timezone = Timezone,
                Screen = Screen,
                Referrer = Referrer,
                ReferrerIsDeferred = ReferrerIsDeferred,
                Idfv = Idfv,
                AdServicesToken = AdServicesToken,
                DeepLinkDelivered = DeepLinkDelivered,
                ResultInstallId = ResultInstallId,
                ClickId = ClickId,
                MatchType = MatchType,
                IsOrganic = IsOrganic,
                MediaSource = MediaSource,
                Campaign = Campaign,
                CampaignId = CampaignId,
                AdsetId = AdsetId,
                AdId = AdId,
                ViewThrough = ViewThrough,
                MetaReferrers = MetaReferrerText.Copy(MetaReferrers),
                EventBlob = EventBlob
            };
        }

        public void ApplyFacts(DeviceFacts facts)
        {
            if (facts == null) facts = new DeviceFacts();
            if (!string.IsNullOrEmpty(SteamId))
            {
                Platform = "steam";
                DeviceId = SteamId;
            }
            else
            {
                Platform = Platforms.Normalize(facts.Platform);
                DeviceId = facts.DeviceId ?? "";
            }
            AppVersion = facts.AppVersion ?? "";
            UserAgent = facts.UserAgent ?? "";
            AcceptLanguage = facts.AcceptLanguage ?? "";
            Timezone = facts.Timezone ?? "";
            Screen = facts.Screen ?? "";
            Referrer = facts.Referrer ?? "";
            ReferrerIsDeferred = facts.ReferrerIsDeferred && Referrer.Length > 0;
            MetaReferrers = MetaReferrerText.Copy(facts.MetaReferrers);
            Idfv = facts.Idfv ?? "";
            AdServicesToken = facts.AdServicesToken ?? "";
            FactsReady = true;
        }

        public InstallRecordRequest ToRequest()
        {
            string platform = string.IsNullOrEmpty(SteamId) ? Platform : "steam";
            string deviceId = string.IsNullOrEmpty(SteamId) ? DeviceId : SteamId;
            string fbclid;
            string gclid;
            string ttclid;
            QueryString.PaidIds(Referrer, out fbclid, out gclid, out ttclid);
            // A Play referrer gclid is the store-referrer id. The server reads it from referrer.
            // gclid here is only the deeplink id, so the two stay apart.
            if (ReferrerIsDeferred) gclid = "";
            return new InstallRecordRequest
            {
                PlayerId = PlayerId ?? "",
                Platform = platform ?? "",
                EventType = "install",
                DeviceId = deviceId ?? "",
                AppVersion = AppVersion ?? "",
                UserAgent = UserAgent ?? "",
                AcceptLanguage = AcceptLanguage ?? "",
                Timezone = Timezone ?? "",
                Screen = Screen ?? "",
                Referrer = Referrer ?? "",
                Fbclid = fbclid ?? "",
                Gclid = gclid ?? "",
                Ttclid = ttclid ?? "",
                MetaInstallReferrers = MetaReferrerText.Copy(MetaReferrers),
                Idfv = Platform == "ios" ? Idfv ?? "" : "",
                AdServicesToken = Platform == "ios" ? AdServicesToken ?? "" : ""
            };
        }

        public ConversionData ToConversion()
        {
            return new ConversionData
            {
                InstallId = ResultInstallId ?? "",
                ClickId = ClickId ?? "",
                MatchType = MatchType ?? "",
                IsOrganic = IsOrganic,
                MediaSource = MediaSource ?? "",
                Campaign = Campaign ?? "",
                CampaignId = CampaignId ?? "",
                AdsetId = AdsetId ?? "",
                AdId = AdId ?? "",
                ViewThrough = ViewThrough
            };
        }

        public string Serialize()
        {
            var sb = new StringBuilder(384);
            sb.Append('{');
            Field(sb, "playerId", PlayerId, true);
            Field(sb, "steamId", SteamId, false);
            Bool(sb, "started", Started);
            Bool(sb, "stopped", Stopped);
            Bool(sb, "factsReady", FactsReady);
            Bool(sb, "installSent", InstallSent);
            Bool(sb, "permanentlyFailed", PermanentlyFailed);
            Number(sb, "attempts", Attempts);
            Number(sb, "nextAttemptUnixMs", NextAttemptUnixMs);
            Field(sb, "platform", Platform, false);
            Field(sb, "deviceId", DeviceId, false);
            Field(sb, "appVersion", AppVersion, false);
            Field(sb, "userAgent", UserAgent, false);
            Field(sb, "acceptLanguage", AcceptLanguage, false);
            Field(sb, "timezone", Timezone, false);
            Field(sb, "screen", Screen, false);
            Field(sb, "referrer", Referrer, false);
            Bool(sb, "referrerIsDeferred", ReferrerIsDeferred);
            Field(sb, "idfv", Idfv, false);
            Field(sb, "adServicesToken", AdServicesToken, false);
            Bool(sb, "deepLinkDelivered", DeepLinkDelivered);
            Field(sb, "resultInstallId", ResultInstallId, false);
            Field(sb, "clickId", ClickId, false);
            Field(sb, "matchType", MatchType, false);
            Bool(sb, "isOrganic", IsOrganic);
            Field(sb, "mediaSource", MediaSource, false);
            Field(sb, "campaign", Campaign, false);
            Field(sb, "campaignId", CampaignId, false);
            Field(sb, "adsetId", AdsetId, false);
            Field(sb, "adId", AdId, false);
            Bool(sb, "viewThrough", ViewThrough);
            Field(sb, "metaReferrers", MetaReferrerText.Format(MetaReferrers), false);
            Field(sb, "eventBlob", EventBlob, false);
            sb.Append('}');
            return sb.ToString();
        }

        public static InstallState Deserialize(string json)
        {
            JsonValue root;
            if (!JsonText.TryParse(json, out root) || root == null || root.Kind != JsonKind.Object)
                throw new FormatException("state");
            var state = new InstallState();
            state.PlayerId = root.String("playerId");
            state.SteamId = root.String("steamId");
            state.Started = root.Bool("started");
            state.Stopped = root.Bool("stopped");
            state.FactsReady = root.Bool("factsReady");
            state.InstallSent = root.Bool("installSent");
            state.PermanentlyFailed = root.Bool("permanentlyFailed");
            state.Attempts = (int)root.Long("attempts");
            state.NextAttemptUnixMs = root.Long("nextAttemptUnixMs");
            state.Platform = root.String("platform");
            if (state.Platform.Length == 0) state.Platform = "pc";
            state.DeviceId = root.String("deviceId");
            state.AppVersion = root.String("appVersion");
            state.UserAgent = root.String("userAgent");
            state.AcceptLanguage = root.String("acceptLanguage");
            state.Timezone = root.String("timezone");
            state.Screen = root.String("screen");
            state.Referrer = root.String("referrer");
            state.ReferrerIsDeferred = root.Bool("referrerIsDeferred");
            state.Idfv = root.String("idfv");
            state.AdServicesToken = root.String("adServicesToken");
            state.DeepLinkDelivered = root.Bool("deepLinkDelivered");
            state.ResultInstallId = root.String("resultInstallId");
            state.ClickId = root.String("clickId");
            state.MatchType = root.String("matchType");
            state.IsOrganic = root.Bool("isOrganic");
            state.MediaSource = root.String("mediaSource");
            state.Campaign = root.String("campaign");
            state.CampaignId = root.String("campaignId");
            state.AdsetId = root.String("adsetId");
            state.AdId = root.String("adId");
            state.ViewThrough = root.Bool("viewThrough");
            state.MetaReferrers = MetaReferrerText.Parse(root.String("metaReferrers"));
            state.EventBlob = root.String("eventBlob");
            return state;
        }

        static void Field(StringBuilder sb, string name, string value, bool first)
        {
            if (!first) sb.Append(',');
            sb.Append(JsonText.Quote(name));
            sb.Append(':');
            sb.Append(JsonText.Quote(value ?? ""));
        }

        static void Bool(StringBuilder sb, string name, bool value)
        {
            sb.Append(',');
            sb.Append(JsonText.Quote(name));
            sb.Append(value ? ":true" : ":false");
        }

        static void Number(StringBuilder sb, string name, long value)
        {
            sb.Append(',');
            sb.Append(JsonText.Quote(name));
            sb.Append(':');
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
        }
    }

    sealed class LoggedEvent
    {
        public string Name = "";
        public Dictionary<string, string> Values = new Dictionary<string, string>();
        public long UnixMs;
    }

    /// <summary>
    /// Sends install.record once. Network failures retry. A bad payload does not.
    /// HTTP 401 blocks the current session only, so the next launch can try again.
    /// </summary>
    sealed class InstallCoordinator
    {
        readonly IInstallStateStore _store;
        readonly ITransport _transport;
        readonly IClock _clock;
        readonly Action<string> _log;
        readonly List<LoggedEvent> _events = new List<LoggedEvent>();
        readonly List<QueuedEvent> _queue = new List<QueuedEvent>();
        InstallState _state;
        bool _inFlight;
        bool _authBlocked;

        public InstallCoordinator(IInstallStateStore store, ITransport transport, IClock clock, Action<string> log)
        {
            _store = store ?? new MemoryInstallStateStore();
            _transport = transport;
            _clock = clock ?? new SystemClock();
            _log = log;
            _state = _store.Load() ?? new InstallState();
            if (_state.InstallSent)
                LatestConversion = _state.ToConversion();
            if (_state.DeepLinkDelivered && _state.Referrer.Length > 0)
                LatestDeepLink = DeepLinkRead.FromRaw(_state.Referrer, _state.ReferrerIsDeferred);
            _queue.AddRange(EventQueueText.Parse(_state.EventBlob));
        }

        public InstallState State { get { return _state; } }
        public ConversionData LatestConversion { get; private set; }
        public DeepLinkData LatestDeepLink { get; private set; }
        public IList<LoggedEvent> Events { get { return _events; } }

        public event Action<ConversionData> ConversionReceived;
        public event Action<string> ConversionFailed;
        public event Action<DeepLinkData> DeepLinkReceived;
        public event Action<LoggedEvent> EventLogged;

        public void Capture(DeviceFacts facts)
        {
            if (_state.FactsReady) return;
            _state.ApplyFacts(facts);
            RaiseDeepLink();
            Save();
            TrySend();
        }

        /// <summary>
        /// Fill the Play referrer when it arrives after the first snapshot and before the upload.
        /// </summary>
        public void UpdateReferrer(string referrer, bool deferred)
        {
            if (_state.InstallSent || string.IsNullOrEmpty(referrer)) return;
            if (_state.Referrer == referrer) return;
            if (_state.Referrer.Length > 0 && _state.ReferrerIsDeferred) return;
            _state.Referrer = referrer;
            _state.ReferrerIsDeferred = deferred;
            _state.DeepLinkDelivered = false;
            RaiseDeepLink();
            Save();
        }

        /// <summary>
        /// Fill the Meta Install Referrer rows when they arrive after the first snapshot and before the upload.
        /// </summary>
        public void UpdateMetaReferrers(IList<MetaReferrerRow> rows)
        {
            if (_state.InstallSent || rows == null || rows.Count == 0) return;
            if (_state.MetaReferrers.Count > 0) return;
            _state.MetaReferrers = MetaReferrerText.Copy(rows);
            Save();
        }

        public void SetCustomerUserId(string playerId)
        {
            if (_state.InstallSent) return;
            string next = playerId == null ? "" : playerId.Trim();
            if (next == _state.PlayerId && !_state.PermanentlyFailed) return;
            _state.PlayerId = next;
            _state.PermanentlyFailed = false;
            _state.Attempts = 0;
            _state.NextAttemptUnixMs = 0;
            _authBlocked = false;
            Save();
            TrySend();
        }

        public void SetSteamId(string steamId)
        {
            if (_state.InstallSent) return;
            _state.SteamId = steamId == null ? "" : steamId.Trim();
            if (_state.SteamId.Length > 0)
            {
                _state.Platform = "steam";
                _state.DeviceId = _state.SteamId;
            }
            Save();
        }

        public void Start()
        {
            _state.Started = true;
            _state.Stopped = false;
            Save();
            TrySend();
        }

        public void Stop(bool stopped)
        {
            _state.Stopped = stopped;
            if (!stopped) _state.Started = true;
            Save();
            if (!stopped) TrySend();
        }

        public void Tick()
        {
            TrySend();
            TrySendEvent();
        }

        public void LogEvent(string name, IDictionary<string, string> values)
        {
            if (string.IsNullOrEmpty(name)) return;
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            if (values != null)
            {
                foreach (KeyValuePair<string, string> pair in values)
                {
                    if (pair.Key == null) continue;
                    copy[pair.Key] = pair.Value ?? "";
                }
            }
            var logged = new LoggedEvent
            {
                Name = name,
                Values = copy,
                UnixMs = _clock.UnixMs
            };
            _events.Add(logged);
            if (_events.Count > 50) _events.RemoveAt(0);
            _queue.Add(new QueuedEvent
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                Values = copy
            });
            SaveQueue();
            Action<LoggedEvent> handler = EventLogged;
            if (handler != null) handler(logged);
            TrySendEvent();
        }

        void RaiseDeepLink()
        {
            if (_state.DeepLinkDelivered || _state.Referrer.Length == 0) return;
            DeepLinkData link = DeepLinkRead.FromRaw(_state.Referrer, _state.ReferrerIsDeferred);
            _state.DeepLinkDelivered = true;
            if (link == null) return;
            LatestDeepLink = link;
            Action<DeepLinkData> handler = DeepLinkReceived;
            if (handler != null) handler(link);
        }

        void TrySend()
        {
            if (_inFlight || _authBlocked || _transport == null) return;
            if (_state.Stopped || !_state.Started || !_state.FactsReady) return;
            if (_state.InstallSent || _state.PermanentlyFailed) return;
            if (string.IsNullOrEmpty(_state.PlayerId)) return;
            long now = _clock.UnixMs;
            if (now < _state.NextAttemptUnixMs) return;

            string json = ArpcClient.WriteRecord(_state.ToRequest());
            _inFlight = true;
            bool accepted = _transport.TryPost(ArpcClient.InstallRoute, json, OnResponse);
            if (!accepted) _inFlight = false;
        }

        void TrySendEvent()
        {
            if (_inFlight || _authBlocked || _transport == null) return;
            if (_state.Stopped || !_state.Started || !_state.FactsReady) return;
            if (string.IsNullOrEmpty(_state.PlayerId)) return;
            if (_queue.Count == 0) return;
            QueuedEvent next = _queue[0];
            if (_clock.UnixMs < next.NextAttemptUnixMs) return;
            string json = ArpcClient.WriteEvent(next.Id, _state.PlayerId, next.Name, next.Values);
            _inFlight = true;
            bool accepted = _transport.TryPost(ArpcClient.EventRoute, json, OnEventResponse);
            if (!accepted) _inFlight = false;
        }

        void OnEventResponse(TransportResponse response)
        {
            _inFlight = false;
            if (_queue.Count == 0) return;
            QueuedEvent current = _queue[0];
            ParsedRecord parsed = ArpcClient.Read(response);
            if (parsed.Unauthorized)
            {
                _authBlocked = true;
                Log("event unauthorized");
                return;
            }
            if (parsed.Retry)
            {
                current.Attempts++;
                current.NextAttemptUnixMs = _clock.UnixMs + RetrySchedule.DelayMs(current.Attempts);
                SaveQueue();
                return;
            }
            if (!parsed.Ok)
            {
                _queue.RemoveAt(0);
                SaveQueue();
                Log("event rejected");
                return;
            }
            _queue.RemoveAt(0);
            SaveQueue();
        }

        void SaveQueue()
        {
            _state.EventBlob = EventQueueText.Format(_queue);
            Save();
        }

        void OnResponse(TransportResponse response)
        {
            _inFlight = false;
            ParsedRecord parsed = ArpcClient.Read(response);
            if (parsed.Unauthorized)
            {
                _authBlocked = true;
                Log("install unauthorized");
                Fail(parsed.ErrorMessage);
                return;
            }
            if (parsed.Retry)
            {
                _state.Attempts++;
                long delay = RetrySchedule.DelayMs(_state.Attempts);
                _state.NextAttemptUnixMs = _clock.UnixMs + delay;
                Save();
                Log("install retry in " + delay.ToString(CultureInfo.InvariantCulture) + " ms");
                return;
            }
            if (!parsed.Ok)
            {
                _state.PermanentlyFailed = true;
                Save();
                Log("install rejected");
                Fail(parsed.ErrorMessage);
                return;
            }
            ConversionData data = parsed.Result ?? new ConversionData();
            _state.InstallSent = true;
            _state.PermanentlyFailed = false;
            _state.ResultInstallId = data.InstallId ?? "";
            _state.ClickId = data.ClickId ?? "";
            _state.MatchType = data.MatchType ?? "";
            _state.IsOrganic = data.IsOrganic;
            _state.MediaSource = data.MediaSource ?? "";
            _state.Campaign = data.Campaign ?? "";
            _state.CampaignId = data.CampaignId ?? "";
            _state.AdsetId = data.AdsetId ?? "";
            _state.AdId = data.AdId ?? "";
            _state.ViewThrough = data.ViewThrough;
            Save();
            LatestConversion = _state.ToConversion();
            Log("install recorded");
            Action<ConversionData> ok = ConversionReceived;
            if (ok != null) ok(LatestConversion);
            TrySendEvent();
        }

        void Fail(string message)
        {
            Action<string> handler = ConversionFailed;
            if (handler != null) handler(message ?? "");
        }

        void Save()
        {
            _store.Save(_state);
        }

        void Log(string message)
        {
            if (_log != null) _log(message);
        }
    }

    sealed class QueuedEvent
    {
        public string Id = "";
        public string Name = "";
        public Dictionary<string, string> Values = new Dictionary<string, string>();
        public int Attempts;
        public long NextAttemptUnixMs;
    }

    static class EventQueueText
    {
        public static string Format(IList<QueuedEvent> items)
        {
            if (items == null || items.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < items.Count; i++)
            {
                QueuedEvent item = items[i];
                if (i > 0) sb.Append('\n');
                sb.Append('{');
                sb.Append(JsonText.Quote("id"));
                sb.Append(':');
                sb.Append(JsonText.Quote(item.Id ?? ""));
                sb.Append(',');
                sb.Append(JsonText.Quote("name"));
                sb.Append(':');
                sb.Append(JsonText.Quote(item.Name ?? ""));
                sb.Append(',');
                sb.Append(JsonText.Quote("attempts"));
                sb.Append(':');
                sb.Append(item.Attempts.ToString(CultureInfo.InvariantCulture));
                sb.Append(',');
                sb.Append(JsonText.Quote("next"));
                sb.Append(':');
                sb.Append(item.NextAttemptUnixMs.ToString(CultureInfo.InvariantCulture));
                sb.Append(',');
                sb.Append(JsonText.Quote("params"));
                sb.Append(':');
                sb.Append(ArpcClient.WriteStringMap(item.Values));
                sb.Append('}');
            }
            return sb.ToString();
        }

        public static List<QueuedEvent> Parse(string text)
        {
            var list = new List<QueuedEvent>();
            if (string.IsNullOrEmpty(text)) return list;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                JsonValue root;
                if (!JsonText.TryParse(lines[i], out root) || root == null) continue;
                JsonValue paramsNode = root.ObjectValue("params");
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                if (paramsNode != null && paramsNode.Object != null)
                {
                    foreach (KeyValuePair<string, JsonValue> pair in paramsNode.Object)
                    {
                        values[pair.Key] = pair.Value == null ? "" : pair.Value.Text ?? "";
                    }
                }
                list.Add(new QueuedEvent
                {
                    Id = root.String("id"),
                    Name = root.String("name"),
                    Attempts = (int)root.Long("attempts"),
                    NextAttemptUnixMs = root.Long("next"),
                    Values = values
                });
            }
            return list;
        }
    }

    /// <summary>
    /// Stores Meta Install Referrer rows in the install state as one JSON object per line.
    /// </summary>
    static class MetaReferrerText
    {
        public static List<MetaReferrerRow> Copy(IList<MetaReferrerRow> rows)
        {
            var list = new List<MetaReferrerRow>();
            if (rows == null) return list;
            for (int i = 0; i < rows.Count; i++)
            {
                MetaReferrerRow row = rows[i];
                if (row == null || string.IsNullOrEmpty(row.InstallReferrer)) continue;
                list.Add(new MetaReferrerRow
                {
                    Source = row.Source ?? "",
                    InstallReferrer = row.InstallReferrer,
                    IsClickThrough = row.IsClickThrough,
                    ActualTimestamp = row.ActualTimestamp
                });
            }
            return list;
        }

        public static string Format(IList<MetaReferrerRow> rows)
        {
            if (rows == null || rows.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(ArpcClient.WriteMetaReferrer(rows[i]));
            }
            return sb.ToString();
        }

        public static List<MetaReferrerRow> Parse(string text)
        {
            var list = new List<MetaReferrerRow>();
            if (string.IsNullOrEmpty(text)) return list;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                JsonValue root;
                if (lines[i].Length == 0 || !JsonText.TryParse(lines[i], out root) || root == null) continue;
                list.Add(new MetaReferrerRow
                {
                    Source = root.String("source"),
                    InstallReferrer = root.String("installReferrer"),
                    IsClickThrough = root.Bool("isClickThrough"),
                    ActualTimestamp = root.Long("actualTimestamp")
                });
            }
            return list;
        }
    }
}
