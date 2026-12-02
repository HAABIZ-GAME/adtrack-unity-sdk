using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace HaabizGames.AdTrack
{
    sealed class PlayerPrefsInstallStateStore : IInstallStateStore
    {
        public const string Key = "haabiz.adtrack.install";

        public InstallState Load()
        {
            string raw = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(raw)) return null;
            try
            {
                return InstallState.Deserialize(raw);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Save(InstallState state)
        {
            if (state == null) return;
            PlayerPrefs.SetString(Key, state.Serialize());
            PlayerPrefs.Save();
        }
    }

    sealed class UnityTransport : ITransport
    {
        readonly string _endpoint;
        readonly string _devKey;
        readonly string _gameVersion;
        readonly string _gamePlatform;
        readonly Action<Action<string, string>> _headers;
        readonly MonoBehaviour _runner;
        string _userAgent = "";
        bool _busy;

        public UnityTransport(string endpoint, string devKey, string gameVersion, string gamePlatform, Action<Action<string, string>> headers, MonoBehaviour runner)
        {
            _endpoint = endpoint ?? "";
            _devKey = devKey ?? "";
            _gameVersion = gameVersion ?? "";
            _gamePlatform = gamePlatform ?? "";
            _headers = headers;
            _runner = runner;
        }

        public void SetUserAgent(string userAgent)
        {
            _userAgent = userAgent ?? "";
        }

        public bool TryPost(string route, string json, Action<TransportResponse> onDone)
        {
            if (_busy || _runner == null || onDone == null) return false;
            _busy = true;
            _runner.StartCoroutine(Send(route, json, onDone));
            return true;
        }

        IEnumerator Send(string route, string json, Action<TransportResponse> onDone)
        {
            string url = _endpoint + (route ?? "");
            byte[] bytes = Encoding.UTF8.GetBytes(json ?? "");
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(bytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 30;
                ArpcClient.WriteHeaders(
                    delegate (string name, string value) { request.SetRequestHeader(name, value); },
                    _userAgent,
                    _gameVersion,
                    _gamePlatform,
                    _devKey,
                    _headers);
                yield return request.SendWebRequest();

                var response = new TransportResponse();
                response.StatusCode = (int)request.responseCode;
                response.Body = request.downloadHandler == null ? "" : request.downloadHandler.text;
                response.NetworkError = request.result == UnityWebRequest.Result.ConnectionError;
                _busy = false;
                onDone(response);
            }
        }
    }

    static class AndroidSignals
    {
        const string MetaBridge = "games.haabiz.adtrack.MetaReferrerBridge";
        static bool _failed;
        static bool _metaFailed;

        public static void Begin()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_failed) return;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("games.haabiz.adtrack.ReferrerBridge"))
                {
                    bridge.CallStatic("start", activity);
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                AdTrackDebug.Log("referrer start failed: " + ex.Message);
            }
#endif
        }

        public static bool IsFinished
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (_failed) return true;
                try
                {
                    using (var bridge = new AndroidJavaClass("games.haabiz.adtrack.ReferrerBridge"))
                    {
                        return bridge.CallStatic<bool>("isFinished");
                    }
                }
                catch (Exception ex)
                {
                    _failed = true;
                    AdTrackDebug.Log("referrer poll failed: " + ex.Message);
                    return true;
                }
#else
                return true;
#endif
            }
        }

        public static string Referrer
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (_failed) return "";
                try
                {
                    using (var bridge = new AndroidJavaClass("games.haabiz.adtrack.ReferrerBridge"))
                    {
                        return bridge.CallStatic<string>("referrer") ?? "";
                    }
                }
                catch (Exception)
                {
                    return "";
                }
#else
                return "";
#endif
            }
        }

        public static string Failure
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using (var bridge = new AndroidJavaClass("games.haabiz.adtrack.ReferrerBridge"))
                    {
                        return bridge.CallStatic<string>("failure") ?? "";
                    }
                }
                catch (Exception)
                {
                    return "";
                }
#else
                return "";
#endif
            }
        }

        public static void BeginMeta(string appId)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_metaFailed) return;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass(MetaBridge))
                {
                    bridge.CallStatic("start", activity, appId ?? "");
                }
            }
            catch (Exception ex)
            {
                _metaFailed = true;
                AdTrackDebug.Log("meta referrer start failed: " + ex.Message);
            }
#endif
        }

        public static bool IsMetaFinished
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (_metaFailed) return true;
                try
                {
                    using (var bridge = new AndroidJavaClass(MetaBridge))
                    {
                        return bridge.CallStatic<bool>("isFinished");
                    }
                }
                catch (Exception ex)
                {
                    _metaFailed = true;
                    AdTrackDebug.Log("meta referrer poll failed: " + ex.Message);
                    return true;
                }
#else
                return true;
#endif
            }
        }

        public static List<MetaReferrerRow> MetaReferrers()
        {
            var rows = new List<MetaReferrerRow>();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_metaFailed) return rows;
            try
            {
                using (var bridge = new AndroidJavaClass(MetaBridge))
                {
                    int count = bridge.CallStatic<int>("count");
                    for (int i = 0; i < count; i++)
                    {
                        rows.Add(new MetaReferrerRow
                        {
                            Source = bridge.CallStatic<string>("source", i) ?? "",
                            InstallReferrer = bridge.CallStatic<string>("referrer", i) ?? "",
                            IsClickThrough = bridge.CallStatic<bool>("isClickThrough", i),
                            ActualTimestamp = bridge.CallStatic<long>("timestamp", i)
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                AdTrackDebug.Log("meta referrer read failed: " + ex.Message);
            }
#endif
            return rows;
        }

        public static string TimeZoneId()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var zoneClass = new AndroidJavaClass("java.util.TimeZone"))
                using (var zone = zoneClass.CallStatic<AndroidJavaObject>("getDefault"))
                {
                    return zone.Call<string>("getID") ?? "";
                }
            }
            catch (Exception)
            {
                return "";
            }
#else
            return "";
#endif
        }
    }

    static class IosSignals
    {
        public static void RequestAtt()
        {
        }

        public static bool IsAttFinished(bool requested)
        {
            return true;
        }

        public static string Idfv()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return Copy(AdTrackCopyIdfv);
#else
            return "";
#endif
        }

        public static string TimeZoneId()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return Copy(AdTrackCopyTimeZone);
#else
            return "";
#endif
        }

        public static string IdfaIfAuthorized()
        {
            return "";
        }

        public static void BeginAttributionToken()
        {
#if UNITY_IOS && !UNITY_EDITOR
            AdTrackStartAttributionToken();
#endif
        }

        public static bool IsAttributionTokenFinished
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return AdTrackAttributionTokenFinished() != 0;
#else
                return true;
#endif
            }
        }

        public static string AttributionToken()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return Copy(AdTrackCopyAttributionToken);
#else
            return "";
#endif
        }

        public static void UpdateConversionValue(SkanValue value)
        {
#if UNITY_IOS && !UNITY_EDITOR
            AdTrackUpdateConversionValue(value.Fine, value.Coarse, value.LockWindow ? 1 : 0);
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern System.IntPtr AdTrackCopyIdfv();

        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern System.IntPtr AdTrackCopyTimeZone();

        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void AdTrackFree(System.IntPtr pointer);

        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void AdTrackStartAttributionToken();

        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int AdTrackAttributionTokenFinished();

        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern System.IntPtr AdTrackCopyAttributionToken();

        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void AdTrackUpdateConversionValue(int fine, string coarse, int lockWindow);

        static string Copy(System.Func<System.IntPtr> read)
        {
            System.IntPtr pointer = read();
            if (pointer == System.IntPtr.Zero) return "";
            string text = System.Runtime.InteropServices.Marshal.PtrToStringAnsi(pointer);
            AdTrackFree(pointer);
            return text ?? "";
        }
#endif
    }

    static class LaunchSignals
    {
        public static string Query()
        {
            string fromUrl = "";
            string absolute = Application.absoluteURL;
            if (!string.IsNullOrEmpty(absolute))
            {
                int question = absolute.IndexOf('?');
                if (question >= 0 && question < absolute.Length - 1)
                {
                    fromUrl = absolute.Substring(question + 1);
                    int hash = fromUrl.IndexOf('#');
                    if (hash >= 0) fromUrl = fromUrl.Substring(0, hash);
                }
            }
            if (fromUrl.Length > 0) return fromUrl;
            return LaunchArguments.FromArguments(Environment.GetCommandLineArgs());
        }
    }
}
