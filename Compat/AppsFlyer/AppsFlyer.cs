using System;
using System.Collections.Generic;
using HaabizGames.AdTrack;
using UnityEngine;

namespace AppsFlyerSDK
{
    /// <summary>
    /// AppsFlyer-shaped entry points. Calls outside iOS and Android do nothing.
    /// </summary>
    public class AppsFlyer : MonoBehaviour
    {
        static MonoBehaviour _target;
        static Action<Action<string, string>> _provider;
        static string _host = "";
        static string _metaAppId = "";
        static bool _hooked;
        static bool _debug;

        /// <summary>
        /// Set the adtrack origin. Call this before initSDK.
        /// Example: https://adtrack.example
        /// A Resources text asset named AdTrackHost is used when this is empty.
        /// The default is http://localhost:8080.
        /// </summary>
        public static void SetHost(string host)
        {
            _host = host ?? "";
        }

        /// <summary>
        /// Set the Facebook app id for the Meta Install Referrer on Android. Call this before initSDK.
        /// Empty reads com.facebook.sdk.ApplicationId from the Android manifest.
        /// </summary>
        public static void SetMetaAppId(string appId)
        {
            _metaAppId = appId ?? "";
        }

        public static void setIsDebug(bool shouldEnable)
        {
#if UNITY_IOS || UNITY_ANDROID
            _debug = shouldEnable;
            HaabizAdTrack.SetIsDebug(shouldEnable);
#endif
        }

        public static void initSDK(string devKey, string appID)
        {
            initSDK(devKey, appID, null);
        }

        public static void initSDK(string devKey, string appID, MonoBehaviour gameObject)
        {
#if UNITY_IOS || UNITY_ANDROID
            _target = gameObject;
            EndpointMap.Choice choice = EndpointMap.Resolve(devKey, _host, LoadResource(EndpointMap.HostResource));
            if (choice.Endpoint.Length == 0)
            {
                AFLog("initSDK", "host is not an http url");
                return;
            }
            if (!_hooked)
            {
                HaabizAdTrack.ConversionDataReceived += OnConversion;
                HaabizAdTrack.ConversionDataFailed += OnFail;
                HaabizAdTrack.DeepLinkReceived += OnDeepLink;
                _hooked = true;
            }
            HaabizAdTrack.InitSdk(new AdTrackConfig
            {
                Endpoint = choice.Endpoint,
                DevKey = choice.DevKey,
                GameVersion = Application.version ?? "",
                GamePlatform = PlatformName(),
                HeaderProvider = ApplyHeaders,
                MetaAppId = _metaAppId,
                Debug = false
            });
#else
            _ = devKey;
            _ = appID;
            _ = gameObject;
            _ = _host;
            _ = _metaAppId;
#endif
        }

        public static void startSDK()
        {
#if UNITY_IOS || UNITY_ANDROID
            HaabizAdTrack.Start();
#endif
        }

        public static void setCustomerUserId(string id)
        {
#if UNITY_IOS || UNITY_ANDROID
            HaabizAdTrack.SetCustomerUserId(id);
#endif
        }

        public static void sendEvent(string eventName, Dictionary<string, string> eventValues)
        {
#if UNITY_IOS || UNITY_ANDROID
            HaabizAdTrack.LogEvent(eventName, eventValues);
#endif
        }

        public static void AFLog(string methodName, string str)
        {
#if UNITY_IOS || UNITY_ANDROID
            if (!_debug) return;
            Debug.Log("[AdTrack] " + (methodName ?? "") + " " + (str ?? ""));
#endif
        }

        /// <summary>
        /// Add optional request headers. Call this before initSDK.
        /// Direct adtrack calls do not need this. The SDK sends x-dev-key.
        /// </summary>
        public static void SetHeaderProvider(Action<Action<string, string>> provider)
        {
            _provider = provider;
        }

        public static void waitForATTUserAuthorizationWithTimeoutInterval(int timeoutInterval)
        {
        }

        public static string getAppsFlyerId()
        {
            return "";
        }

        public static void stopSDK(bool isSDKStopped)
        {
        }

        public static void setConsentData(object consentData)
        {
        }

#if UNITY_IOS || UNITY_ANDROID
        static void ApplyHeaders(Action<string, string> set)
        {
            if (_provider != null) _provider(set);
        }

        static string LoadResource(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            TextAsset asset = Resources.Load<TextAsset>(key);
            return asset == null ? "" : asset.text ?? "";
        }

        static string PlatformName()
        {
#if UNITY_IOS
            return "ios";
#else
            return "android";
#endif
        }

        static void OnConversion(ConversionData data)
        {
            Send("onConversionDataSuccess", AttributionJson.FromConversion(data));
        }

        static void OnFail(string message)
        {
            Send("onConversionDataFail", message ?? "");
        }

        static void OnDeepLink(DeepLinkData link)
        {
            if (link == null || link.IsDeferred) return;
            Send("onAppOpenAttribution", AttributionJson.FromConversion(new ConversionData
            {
                ClickId = link.ClickId ?? "",
                IsOrganic = false,
                MatchType = "click"
            }));
        }

        static void Send(string method, string payload)
        {
            if (_target == null) return;
            _target.SendMessage(method, payload ?? "", SendMessageOptions.DontRequireReceiver);
        }
#endif
    }
}
