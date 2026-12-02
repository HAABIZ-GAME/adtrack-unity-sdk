using System;
using System.Collections.Generic;

namespace HaabizGames.AdTrack
{
    /// <summary>
    /// Server origin. Endpoint has no trailing slash.
    /// DevKey is the public per-app key. It is sent as x-dev-key.
    /// Do not put the adtrack API key here. HeaderProvider is optional.
    /// MetaAppId is the Facebook app id for the Meta Install Referrer on Android.
    /// Empty reads com.facebook.sdk.ApplicationId from the Android manifest.
    /// </summary>
    public sealed class AdTrackConfig
    {
        public string Endpoint = "";
        public string DevKey = "";
        public string ApiKey = "";
        public string GameVersion = "";
        public string GamePlatform = "";
        public Action<Action<string, string>> HeaderProvider;
        public string MetaAppId = "";
        public bool Debug;
        public float SignalTimeoutSeconds = 10f;
        /// <summary>
        /// SkanConversionValues maps "first_launch" and LogEvent names to an iOS conversion value.
        /// Empty sends no conversion value. See SkanPlan for the rules.
        /// </summary>
        public Dictionary<string, SkanValue> SkanConversionValues = new Dictionary<string, SkanValue>();
    }

    /// <summary>
    /// When set, the SDK calls this sink instead of SKAdNetwork with each conversion value it picks.
    /// </summary>
    public interface ISkanSink
    {
        void UpdateConversionValue(int value);
    }

    /// <summary>
    /// Attribution SDK. Call InitSdk once, then Start. When the game has a player id, call SetCustomerUserId.
    /// </summary>
    public static class HaabizAdTrack
    {
        public const string Version = "0.0.1";

        static AdTrackHost _host;
        static bool _debug;
        static bool _startRequested;
        static string _pendingPlayerId = "";
        static string _pendingSteamId = "";
        static float _attTimeout = -1f;
        static ISkanSink _skan;
        static Dictionary<string, SkanValue> _skanValues = new Dictionary<string, SkanValue>();
        const string SkanFineKey = "adtrack.skan.fine";

        public static event Action<ConversionData> ConversionDataReceived;
        public static event Action<string> ConversionDataFailed;
        public static event Action<DeepLinkData> DeepLinkReceived;
        public static event Action<string, IReadOnlyDictionary<string, string>> EventLogged;

        public static string SdkVersion { get { return Version; } }

        public static ConversionData LatestConversion
        {
            get { return _host == null || _host.Flow == null ? null : _host.Flow.LatestConversion; }
        }

        public static DeepLinkData LatestDeepLink
        {
            get { return _host == null || _host.Flow == null ? null : _host.Flow.LatestDeepLink; }
        }

        public static bool IsInstallRecorded
        {
            get { return _host != null && _host.Flow != null && _host.Flow.State.InstallSent; }
        }

        /// <summary>
        /// Route conversion values to sink instead of SKAdNetwork. Null uses SKAdNetwork.
        /// </summary>
        public static void SetSkanSink(ISkanSink sink)
        {
            _skan = sink;
        }

        public static void SetIsDebug(bool enabled)
        {
            _debug = enabled;
            AdTrackDebug.Enabled = enabled;
        }

        /// <summary>
        /// Ask for App Tracking Transparency before the install snapshot is taken.
        /// Call this before InitSdk. timeoutSeconds is the longest wait.
        /// IDFA is read only when the player allows tracking. The server has no IDFA field, so the value stays on device.
        /// </summary>
        public static void WaitForAttUserAuthorization(float timeoutSeconds)
        {
            if (timeoutSeconds < 0f) timeoutSeconds = 0f;
            _attTimeout = timeoutSeconds;
        }

        public static void SetSteamId(string steamId)
        {
            _pendingSteamId = steamId ?? "";
            if (_host != null && _host.Flow != null) _host.Flow.SetSteamId(_pendingSteamId);
        }

        public static void InitSdk(AdTrackConfig config)
        {
            if (config == null) throw new ArgumentNullException("config");
            string endpoint = config.Endpoint == null ? "" : config.Endpoint.Trim().TrimEnd('/');
            if (endpoint.Length == 0) throw new ArgumentException("Endpoint is required.", "config");
            if (_host != null) 
            {
                AdTrackDebug.Log("InitSdk ignored because the SDK is already on.");
                return;
            }

            SetIsDebug(config.Debug || _debug);
            float timeout = config.SignalTimeoutSeconds;
            if (timeout < 0f) timeout = 0f;
            var normalized = new AdTrackConfig
            {
                Endpoint = endpoint,
                DevKey = ArpcClient.CleanDevKey(config.DevKey),
                ApiKey = "",
                GameVersion = config.GameVersion ?? "",
                GamePlatform = config.GamePlatform ?? "",
                HeaderProvider = config.HeaderProvider,
                SkanConversionValues = config.SkanConversionValues ?? new Dictionary<string, SkanValue>(),
                MetaAppId = config.MetaAppId ?? "",
                Debug = AdTrackDebug.Enabled,
                SignalTimeoutSeconds = timeout
            };

            _skanValues = normalized.SkanConversionValues;
            _host = AdTrackHost.Create(normalized, _attTimeout);
            InstallCoordinator flow = _host.Flow;
            flow.ConversionReceived += OnConversion;
            flow.ConversionFailed += OnConversionFailed;
            flow.DeepLinkReceived += OnDeepLink;
            flow.EventLogged += OnEventLogged;

            if (_pendingSteamId.Length > 0) flow.SetSteamId(_pendingSteamId);
            if (_startRequested) flow.Start();
            if (_pendingPlayerId.Length > 0) flow.SetCustomerUserId(_pendingPlayerId);
        }

        public static void Start()
        {
            _startRequested = true;
            if (_host != null && _host.Flow != null) _host.Flow.Start();
        }

        public static void Stop(bool stopped)
        {
            if (!stopped) _startRequested = true;
            if (_host != null && _host.Flow != null) _host.Flow.Stop(stopped);
        }

        /// <summary>
        /// Store the game's player id and send install.record once.
        /// The server requires 16 characters. A rejected id does not retry until you pass a new id.
        /// </summary>
        public static void SetCustomerUserId(string playerId)
        {
            _pendingPlayerId = playerId ?? "";
            if (_host != null && _host.Flow != null) _host.Flow.SetCustomerUserId(_pendingPlayerId);
        }

        /// <summary>
        /// Queue a client event for event.record.
        /// af_purchase is analytics only. Revenue stays on revenue.ingest.
        /// </summary>
        public static void LogEvent(string eventName, Dictionary<string, string> eventValues)
        {
            if (_host == null || _host.Flow == null)
            {
                AdTrackDebug.Log("LogEvent ignored before InitSdk.");
                return;
            }
            _host.Flow.LogEvent(eventName, eventValues);
        }

        internal static ISkanSink SkanSink { get { return _skan; } }

        /// <summary>
        /// Send the conversion value mapped to key on iOS. The last fine value is kept in PlayerPrefs.
        /// </summary>
        internal static void ApplySkan(string key)
        {
#if UNITY_IOS && !UNITY_EDITOR
            int last = UnityEngine.PlayerPrefs.GetInt(SkanFineKey, -1);
            SkanValue value = SkanPlan.Pick(_skanValues, key, last);
            if (value == null) return;
            if (_skan != null) _skan.UpdateConversionValue(value.Fine);
            else IosSignals.UpdateConversionValue(value);
            UnityEngine.PlayerPrefs.SetInt(SkanFineKey, value.Fine);
            UnityEngine.PlayerPrefs.Save();
            AdTrackDebug.Log("conversion value " + value.Fine + " " + value.Coarse);
#else
            _ = key;
#endif
        }

        static void OnConversion(ConversionData data)
        {
            Action<ConversionData> handler = ConversionDataReceived;
            if (handler != null) handler(data);
        }

        static void OnConversionFailed(string message)
        {
            Action<string> handler = ConversionDataFailed;
            if (handler != null) handler(message);
        }

        static void OnDeepLink(DeepLinkData data)
        {
            Action<DeepLinkData> handler = DeepLinkReceived;
            if (handler != null) handler(data);
        }

        static void OnEventLogged(LoggedEvent logged)
        {
            ApplySkan(logged.Name);
            Action<string, IReadOnlyDictionary<string, string>> handler = EventLogged;
            if (handler != null) handler(logged.Name, logged.Values);
        }
    }

    static class AdTrackDebug
    {
        public static bool Enabled;

        public static void Log(string message)
        {
            if (!Enabled || string.IsNullOrEmpty(message)) return;
            UnityEngine.Debug.Log("[AdTrack] " + message);
        }
    }
}
