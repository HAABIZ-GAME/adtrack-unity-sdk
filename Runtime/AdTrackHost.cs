using System;
using UnityEngine;

namespace HaabizGames.AdTrack
{
    sealed class AdTrackHost : MonoBehaviour
    {
        UnityTransport _transport;
        float _deadline;
        bool _attRequested;
        bool _captured;
        bool _loggedReferrerFailure;
        bool _referrerSettled;
        bool _metaSettled;
        string _idfa = "";

        public InstallCoordinator Flow { get; private set; }

        public static AdTrackHost Create(AdTrackConfig config, float attTimeout)
        {
            var go = new GameObject("AdTrack");
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            var host = go.AddComponent<AdTrackHost>();
            host.Boot(config, attTimeout);
            return host;
        }

        void Boot(AdTrackConfig config, float attTimeout)
        {
            _transport = new UnityTransport(config.Endpoint, config.DevKey, config.GameVersion, config.GamePlatform, config.HeaderProvider, this);
            var store = new PlayerPrefsInstallStateStore();
            Flow = new InstallCoordinator(store, _transport, new SystemClock(), AdTrackDebug.Log);
            _captured = Flow.State.FactsReady;
            _referrerSettled = _captured;
            _metaSettled = _captured;
            if (_captured) _transport.SetUserAgent(Flow.State.UserAgent);

            _attRequested = attTimeout >= 0f;
            float wait = config.SignalTimeoutSeconds;
            if (_attRequested && attTimeout > wait) wait = attTimeout;
            _deadline = Time.unscaledTime + wait;

            if (!_captured)
            {
                AndroidSignals.Begin();
                AndroidSignals.BeginMeta(config.MetaAppId);
                IosSignals.BeginAttributionToken();
                if (_attRequested) IosSignals.RequestAtt();
            }

            if (!string.IsNullOrEmpty(config.ApiKey))
                AdTrackDebug.Log("ApiKey is ignored. The game server adds the adtrack key.");
        }

        void Update()
        {
            bool timedOut = Time.unscaledTime >= _deadline;
            if (!_captured && (SignalsReady(timedOut) || timedOut))
                FinishCapture();
            if (_captured)
            {
                TryLateReferrer();
                TryLateMeta();
            }
            if (Flow != null) Flow.Tick();
        }

        bool SignalsReady(bool timedOut)
        {
            if (!AndroidSignals.IsFinished) return false;
            if (!AndroidSignals.IsMetaFinished) return false;
            if (!IosSignals.IsAttFinished(_attRequested)) return false;
            if (!IosSignals.IsAttributionTokenFinished) return false;
            if (Screen.width <= 0 || Screen.height <= 0) return false;
#if UNITY_IOS && !UNITY_EDITOR
            if (!timedOut && string.IsNullOrEmpty(IosSignals.Idfv())) return false;
#endif
            return true;
        }

        void FinishCapture()
        {
            _captured = true;
            string playReferrer = AndroidSignals.Referrer;
            if (!_loggedReferrerFailure)
            {
                string failure = AndroidSignals.Failure;
                if (!string.IsNullOrEmpty(failure)) AdTrackDebug.Log(failure);
                _loggedReferrerFailure = true;
            }

            string launch = LaunchSignals.Query();
            string referrer = SignalText.ChooseReferrer(playReferrer, launch);
            bool deferred = !string.IsNullOrEmpty(playReferrer);

            string idfv = IosSignals.Idfv();
            string deviceId = string.IsNullOrEmpty(idfv) ? Guid.NewGuid().ToString("N") : idfv;
            string timezone = AndroidSignals.TimeZoneId();
            if (string.IsNullOrEmpty(timezone)) timezone = IosSignals.TimeZoneId();
            if (string.IsNullOrEmpty(timezone))
            {
                try
                {
                    timezone = TimeZoneInfo.Local.Id;
                }
                catch (Exception)
                {
                    timezone = "";
                }
            }

            _referrerSettled = AndroidSignals.IsFinished;
            _idfa = IosSignals.IdfaIfAuthorized();
            if (_idfa.Length > 0) AdTrackDebug.Log("IDFA is present and stays on device.");

            string platform = RuntimePlatformName();
            var facts = new DeviceFacts
            {
                Platform = platform,
                DeviceId = deviceId,
                AppVersion = Application.version ?? "",
                UserAgent = SignalText.UserAgent(HaabizAdTrack.Version, Application.unityVersion, platform, SystemInfo.operatingSystem),
                AcceptLanguage = LanguageTag.FromUnityName(Application.systemLanguage.ToString()),
                Timezone = timezone ?? "",
                Screen = SignalText.Screen(Screen.width, Screen.height),
                Referrer = referrer,
                ReferrerIsDeferred = deferred,
                MetaReferrers = AndroidSignals.MetaReferrers(),
                Idfv = idfv ?? "",
                AdServicesToken = IosSignals.AttributionToken()
            };
            _metaSettled = AndroidSignals.IsMetaFinished;
            _transport.SetUserAgent(facts.UserAgent);
            Flow.Capture(facts);
            if (platform == "ios") HaabizAdTrack.ApplySkan(SkanPlan.FirstLaunch);
        }

        void TryLateMeta()
        {
            if (_metaSettled || Flow == null) return;
            if (Flow.State.InstallSent || AndroidSignals.IsMetaFinished)
            {
                _metaSettled = true;
                if (!Flow.State.InstallSent) Flow.UpdateMetaReferrers(AndroidSignals.MetaReferrers());
            }
        }

        void TryLateReferrer()
        {
            if (_referrerSettled || Flow == null) return;
            if (Flow.State.InstallSent)
            {
                _referrerSettled = true;
                return;
            }
            if (!AndroidSignals.IsFinished) return;
            _referrerSettled = true;
            string failure = AndroidSignals.Failure;
            if (!_loggedReferrerFailure && !string.IsNullOrEmpty(failure))
            {
                AdTrackDebug.Log(failure);
                _loggedReferrerFailure = true;
            }
            string playReferrer = AndroidSignals.Referrer;
            if (string.IsNullOrEmpty(playReferrer)) return;
            Flow.UpdateReferrer(playReferrer, true);
        }

        static string RuntimePlatformName()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return "android";
#elif UNITY_IOS && !UNITY_EDITOR
            return "ios";
#else
            return "pc";
#endif
        }
    }
}
