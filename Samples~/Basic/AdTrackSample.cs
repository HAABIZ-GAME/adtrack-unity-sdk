using System;
using System.Collections.Generic;
using HaabizGames.AdTrack;
using UnityEngine;

/// <summary>
/// Sample init. Set the adtrack origin and the public dev key.
/// Leave the API key empty. Revenue stays on the game server.
/// </summary>
public sealed class AdTrackSample : MonoBehaviour
{
    public string Endpoint = "http://localhost:8080";
    public string DevKey = "";
    public string ApiKey = "";
    public bool DebugLog = true;
    public string SteamId = "";

    string _playerId = "";
    string _status = "idle";

    void Start()
    {
        HaabizAdTrack.SetIsDebug(DebugLog);
        HaabizAdTrack.ConversionDataReceived += OnConversion;
        HaabizAdTrack.ConversionDataFailed += OnFailed;
        HaabizAdTrack.DeepLinkReceived += OnDeepLink;
        try
        {
            if (!string.IsNullOrEmpty(SteamId)) HaabizAdTrack.SetSteamId(SteamId);
            HaabizAdTrack.InitSdk(new AdTrackConfig
            {
                Endpoint = Endpoint,
                DevKey = DevKey,
                ApiKey = ApiKey,
                Debug = DebugLog
            });
            HaabizAdTrack.Start();
            _status = "started";
        }
        catch (Exception ex)
        {
            _status = ex.Message;
        }
    }

    void OnGUI()
    {
        const float width = 420f;
        GUILayout.BeginArea(new Rect(16f, 16f, width, 280f));
        GUILayout.Label("AdTrack sample");
        GUILayout.Label("Status: " + _status);
        GUILayout.Label("Player id (16 characters)");
        _playerId = GUILayout.TextField(_playerId ?? "", 16);
        if (GUILayout.Button("Set player id"))
        {
            HaabizAdTrack.SetCustomerUserId(_playerId);
            _status = "player id set";
        }
        if (GUILayout.Button("Log client event"))
        {
            var values = new Dictionary<string, string>();
            values["step"] = "sample";
            HaabizAdTrack.LogEvent("sample_tap", values);
            _status = "event kept on device";
        }
        ConversionData latest = HaabizAdTrack.LatestConversion;
        if (latest != null)
            GUILayout.Label("Match: " + latest.MatchType + " click: " + latest.ClickId);
        DeepLinkData link = HaabizAdTrack.LatestDeepLink;
        if (link != null)
            GUILayout.Label("Link: " + link.ClickId);
        GUILayout.EndArea();
    }

    static void OnConversion(ConversionData data)
    {
        Debug.Log("[AdTrack sample] " + data.MatchType + " " + data.ClickId);
    }

    static void OnFailed(string message)
    {
        Debug.LogWarning("[AdTrack sample] " + message);
    }

    static void OnDeepLink(DeepLinkData link)
    {
        Debug.Log("[AdTrack sample] link " + link.ClickId);
    }
}
