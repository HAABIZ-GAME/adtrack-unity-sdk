# Haabiz AdTrack Unity SDK

Haabiz AdTrack is the Haabiz Games ad attribution SDK for Unity games. It tells you which ad or tracked link brought each player. It sends install and event data to an adtrack server.

The primary API is `HaabizGames.AdTrack.HaabizAdTrack`. An optional AppsFlyer-compatible API layer (`AppsFlyerSDK.AppsFlyer`) is in `Compat/AppsFlyer`. A game that already calls the AppsFlyer Unity API can switch to adtrack without code changes.

This project is not affiliated with, endorsed by, or sponsored by AppsFlyer. "AppsFlyer" is a trademark of its owner. The compatible layer only keeps the same method names so existing game code compiles.

Unity 6000.0 or newer. Android minSdk 24. iOS target 18. The SDK does not show the ATT prompt and does not read the IDFA. It reads the IDFV on iOS.

## Install

In Unity, open **Window > Package Manager**, select **+ > Add package from git URL**, and enter:

```text
https://github.com/HAABIZ-GAME/adtrack-unity-sdk.git#v0.0.1
```

Or add this line to `Packages/manifest.json`:

```json
"appsflyer-unity-plugin": "https://github.com/HAABIZ-GAME/adtrack-unity-sdk.git#v0.0.1"
```

Pin a tag. Without `#v0.0.1`, Unity installs the latest `main`.

The package name is `appsflyer-unity-plugin`. It stays the same so that a project that switches from AppsFlyer keeps the same manifest key. If the project has the AppsFlyer plugin, follow [Migrating from appsflyer-unity-plugin](#migrating-from-appsflyer-unity-plugin) first.

## Layout

| Folder | Assembly | Contents |
| --- | --- | --- |
| `Runtime` | `HaabizGames.AdTrack` | Primary API (`HaabizAdTrack`, `AdTrackConfig`, `ConversionData`, `DeepLinkData`, `SkanValue`). |
| `Runtime/Plugins/Android` | (native) | `AdTrack.androidlib`: Play Install Referrer and Meta Install Referrer bridges. |
| `Runtime/Plugins/iOS` | (native) | `AdTrackIos.mm`: IDFV, AdServices token, SKAdNetwork. |
| `Compat/AppsFlyer` | `AppsFlyer` | Optional AppsFlyer-compatible layer: `AppsFlyerSDK.AppsFlyer`, `IAppsFlyerConversionData`, `AFInAppEvents`. It calls only the public `HaabizAdTrack` API. |
| `Editor` | - | `AdTrackDependencies.xml` for External Dependency Manager. |
| `Tests/Editor` | test assemblies | EditMode tests for both APIs. |
| `Tests/DotNet~` | - | The same core tests for `dotnet test`. |
| `Samples~/Basic` | - | Sample scene for the primary API. |

## Quick start

Subscribe before `InitSdk` when you need the first callback.

```csharp
using System.Collections.Generic;
using HaabizGames.AdTrack;

HaabizAdTrack.SetIsDebug(true);
HaabizAdTrack.ConversionDataReceived += data =>
{
    Debug.Log(data.MatchType + " " + data.ClickId);
};
HaabizAdTrack.ConversionDataFailed += message => Debug.LogWarning(message);
HaabizAdTrack.DeepLinkReceived += link => Debug.Log(link.ClickId);

HaabizAdTrack.InitSdk(new AdTrackConfig
{
    Endpoint = "https://adtrack.example",
    DevKey = "publicDevKey",
    GameVersion = Application.version,
    GamePlatform = "android",
    Debug = true
});
HaabizAdTrack.Start();

// After the game has a player id. The server requires 16 characters.
HaabizAdTrack.SetCustomerUserId(playerId);
```

`Endpoint` is the adtrack origin with no trailing slash. `DevKey` is the public key. The SDK posts to `{Endpoint}/install.record` with header `x-dev-key`.

Call `SetSteamId` before `SetCustomerUserId` when the game has a Steam id. The platform is then `steam`, and the device id is that Steam id.

`InitSdk` reads the install signals on the first launch and stores them. `SetCustomerUserId` sends the install once. Later launches do not send it again.

`Start` allows the upload. `Stop(true)` blocks it. `Stop(false)` allows it again.

The dev key is public. A copy of the key can store false attribution. It cannot call `revenue.ingest`. That route accepts only the server `API_KEY`. Do not put `API_KEY` in the game.

The SDK always adds `x-game-version` and `x-game-platform`. `AdTrackConfig.HeaderProvider` can add more headers. The SDK writes `x-dev-key` after the provider.

## Client events

`HaabizAdTrack.LogEvent` queues `event.record`. The queue waits for the player id. A network failure retries the same `clientEventId`. A repeat of `clientEventId` does not create a second row on the server.

Client events are analytics only. Revenue goes from the game server to `revenue.ingest` with `transactionId`, `playerId`, `provider`, `amount`, `currency`, and `eventTime`. Do not turn a client purchase event into revenue.

## Retries

`install.record` requires a 16 character `playerId`. A rejected player id does not retry until you pass a new id. A network failure retries with backoff. HTTP 429 retries. HTTP 413 does not. The first delay is 1 second. The delay doubles. The cap is 5 minutes. HTTP 401 stops sends for that session and tries again on the next launch.

## Platforms

### Android

`Editor/AdTrackDependencies.xml` asks External Dependency Manager for `com.android.installreferrer:installreferrer:2.1`. Install External Dependency Manager for Unity if the project does not have it. This package does not add `com.google.android.gms.permission.AD_ID`.

`AdTrack.androidlib` reads the referrer string. minSdk is 24. The SDK sends that string. It includes `adtrack_click` and other click ids when the store link carried them.

The Play referrer can also carry Meta GPIR data in `utm_content` and a Google Ads `gclid` or `gbraid`. The SDK sends the referrer unchanged. The server decrypts and reads them. A Play referrer `gclid` is not sent as the deeplink `gclid`.

`MetaReferrerBridge` reads the Meta Install Referrer from the Facebook, Instagram, and Facebook Lite ContentProviders. The plugin manifest adds `<queries>` for those apps. Set the Facebook app id with `AdTrackConfig.MetaAppId`. Empty reads `com.facebook.sdk.ApplicationId` from the manifest. The rows stay encrypted. The SDK sends them in `metaInstallReferrers`. The decryption key is on the server only.

The SDK does not read the Google advertising id, the Android id, or the IMEI. The device id is a random id created on the first launch and kept in `PlayerPrefs`.

### iOS

The SDK reads the IDFV and uses it as the device id. It does not request ATT and it does not read the IDFA. The game may still show ATT itself.

The SDK sends the IDFV as `idfv` so the server can match a repeat install on the same device.

On iOS 14.3 and later the SDK reads `AAAttribution.attributionToken()` on a background queue before the first upload and sends it as `adServicesToken`. The server resolves it with Apple. The plugin opens AdServices and StoreKit at run time, so the Xcode project does not need to link them.

SKAdNetwork: set `AdTrackConfig.SkanConversionValues`. The key `first_launch` is sent on the first launch. Other keys are `LogEvent` names. A value is sent only when its fine value is higher than the last one sent. iOS 16.1 and later get the fine value, the coarse value, and `LockWindow`. iOS 15.4 to 16.0 get the fine value only. iOS 14 uses `updateConversionValue`. `SetSkanSink` sends the values to your own code instead of SKAdNetwork.

```csharp
config.SkanConversionValues = new Dictionary<string, SkanValue>
{
    { "first_launch", new SkanValue { Fine = 1, Coarse = "low" } },
    { "tutorial_done", new SkanValue { Fine = 8, Coarse = "medium" } },
};
```

To receive SKAdNetwork and AdAttributionKit postback copies, set these `Info.plist` keys to the adtrack origin:

- `NSAdvertisingAttributionReportEndpoint`: SKAdNetwork posts to `POST /.well-known/skadnetwork/report-attribution/`.
- `AttributionCopyEndpoint`: AdAttributionKit posts to `POST /.well-known/appattribution/report-attribution/`.

```xml
<key>NSAdvertisingAttributionReportEndpoint</key>
<string>https://adtrack.example</string>
<key>AttributionCopyEndpoint</key>
<string>https://adtrack.example</string>
```

Apple uses only the registrable domain. Check the current Apple documentation for the AdAttributionKit key location. The SDK does not write these keys. Add them in a post-build step or in Xcode.

### Standalone and Steam

The SDK reads `Application.absoluteURL` and the launch arguments. It keeps `adtrack_click`, `utm_source`, `utm_medium`, `utm_campaign`, `utm_content`, `utm_term`, `fbclid`, `gclid`, and `ttclid`.

A custom URL such as `mygame://play?adtrack_click=abc` is sent as the referrer string.

Pass the Steam id with `SetSteamId`. The SDK does not call the Steamworks library.

On Windows, `TimeZoneInfo.Local.Id` may be a Windows time zone id, not an IANA id. Android and iOS send an IANA id.

## What the server stores

The body fields are `playerId`, `platform`, `eventType`, `deviceId`, `appVersion`, `userAgent`, `acceptLanguage`, `timezone`, `screen`, `referrer`, `fbclid`, `gclid`, and `ttclid`.

The SDK copies `fbclid`, `gclid`, and `ttclid` from the referrer string when those keys are present. The client sends `x-dev-key`. It does not send `API_KEY`.

`platform` is `android`, `ios`, `steam`, or `pc`. This SDK sends `eventType` `install` only.

A success body looks like this:

```json
{"ok":true,"result":{"id":"...","clickId":"...","matchType":"click","isOrganic":false,"mediaSource":"facebook","campaign":"summer"}}
```

`matchType` is `referrer`, `click`, `fingerprint`, or `none`. `isOrganic` is true when the matched click has no paid signal. The same object is `ConversionData`. `LatestConversion` keeps the last result.

The game user agent is not the browser user agent from the ad click. Fingerprint match still needs the same IP, then language, time zone, and screen.

## Deep link

Subscribe to `DeepLinkReceived`, or read `LatestDeepLink` after init.

The Play install referrer is a deferred link (`IsDeferred` is true). A launch URL is a direct link. When both exist, the upload uses the Play referrer.

## AppsFlyer-compatible layer (optional)

`Compat/AppsFlyer` is a thin wrapper over `HaabizAdTrack`. Use it only when the game already calls the AppsFlyer Unity API. New code should call `HaabizAdTrack`.

### Migrating from appsflyer-unity-plugin

Only one package in the project can define `AppsFlyerSDK`. If the AppsFlyer plugin and this package are both installed, the types collide and the project does not compile. Remove every copy of the AppsFlyer plugin before you add this package.

1. Close Unity.
2. Edit `Packages/manifest.json`. This package also has the name `appsflyer-unity-plugin`, so change the value of the existing entry. Do not add a second entry.

   Before:

   ```json
   "appsflyer-unity-plugin": "https://github.com/AppsFlyerSDK/appsflyer-unity-plugin.git#upm"
   ```

   After:

   ```json
   "appsflyer-unity-plugin": "https://github.com/HAABIZ-GAME/adtrack-unity-sdk.git#v0.0.1"
   ```

   If the AppsFlyer plugin is in the manifest under a different key, or from a scoped registry, remove that entry. Then add the line above. Remove the AppsFlyer scoped registry if no other package uses it.
3. If the AppsFlyer plugin was imported as a `.unitypackage`, delete its files under `Assets`. Usually these are `Assets/AppsFlyer`, AppsFlyer files in `Assets/Plugins/Android` and `Assets/Plugins/iOS`, and `AppsFlyerDependencies.xml` in an `Editor` folder. Search the project for `AppsFlyer` and delete each leftover AppsFlyer file. Keep your own game scripts that call `AppsFlyerSDK.AppsFlyer`.
4. If Unity still resolves the old AppsFlyer version, delete the `appsflyer-unity-plugin` entry in `Packages/packages-lock.json`. Unity writes it again on the next start.
5. Open Unity. Make sure `AppsFlyerSDK` is defined only once. Then run External Dependency Manager **Android Resolver > Force Resolve** to remove the AppsFlyer Android libraries.
6. Set the adtrack origin and the dev key, as shown below.

What stays the same:

- `AppsFlyerSDK.AppsFlyer` and the calls `setIsDebug`, `initSDK`, `startSDK`, `setCustomerUserId`, `sendEvent`, and `AFLog`.
- `initSDK` has the 2-argument and 3-argument forms.
- `AFInAppEvents` stays in the global namespace, including `REGSITRATION_METHOD` and `REGISTRATION_METHOD`.
- The four callback names of `IAppsFlyerConversionData` on the behaviour you pass to `initSDK`.
- The assembly name `AppsFlyer`, so asmdef references keep working.
- Calls stay inside `#if UNITY_IOS || UNITY_ANDROID`. The layer does nothing on other platforms.

What you change in data, not in code:

- `initSDK(devKey, appID)`: `devKey` is the public adtrack dev key. The SDK sends it as `x-dev-key`.
- `appID` has the same meaning as in AppsFlyer. On iOS it is the numeric App Store id of the app (for example `123456789`), not the bundle id. On Android, pass an empty string or any value. The layer accepts `appID` and does not send it, because the server binds the dev key to the app.
- Set the adtrack origin before `initSDK`. Call `AppsFlyer.SetHost("https://adtrack.example")`, or add a `Resources` text asset named `AdTrackHost` whose text is that origin.
- When both are missing, the host is `http://localhost:8080`.
- `AppsFlyer.SetMetaAppId` sets `AdTrackConfig.MetaAppId`. `AppsFlyer.SetHeaderProvider` sets `AdTrackConfig.HeaderProvider`.

```csharp
AppsFlyerSDK.AppsFlyer.SetHost("https://adtrack.example");
#if UNITY_IOS
AppsFlyerSDK.AppsFlyer.initSDK("YOUR_DEV_KEY", "123456789", this); // numeric App Store id
#else
AppsFlyerSDK.AppsFlyer.initSDK("YOUR_DEV_KEY", "", this);
#endif
AppsFlyerSDK.AppsFlyer.startSDK();
```

Legacy path. If `devKey` starts with `http://` or `https://`, the layer treats it as the host and does not send `x-dev-key`. Use that only for an old proxy that adds `Authorization: Bearer API_KEY` itself.

`waitForATTUserAuthorizationWithTimeoutInterval`, `getAppsFlyerId`, `stopSDK`, and `setConsentData` exist and do nothing. Do not call them.

| AppsFlyer-compatible call | Haabiz AdTrack |
| --- | --- |
| `initSDK` | `HaabizAdTrack.InitSdk`; `devKey` is the public adtrack key; `appID` (iOS numeric App Store id) is not sent; host comes from `SetHost` |
| `startSDK` | `HaabizAdTrack.Start` |
| `setCustomerUserId` | `HaabizAdTrack.SetCustomerUserId`; sends `install.record` once |
| `sendEvent` | `HaabizAdTrack.LogEvent`; sends `event.record` |
| `onConversionDataSuccess` | `ConversionDataReceived`; JSON has `af_status`, `media_source`, `campaign` |
| `onConversionDataFail` | `ConversionDataFailed` |
| `onAppOpenAttribution` | `DeepLinkReceived` for a direct link |
| `setIsDebug` | `HaabizAdTrack.SetIsDebug` |
| `waitForATTUserAuthorizationWithTimeoutInterval` | does nothing |
| Purchase validation | Not in this SDK. Use `revenue.ingest` on the game server. |

## Privacy

The SDK stores the install snapshot and the player id in `PlayerPrefs` under `haabiz.adtrack.install`. Corrupt data can cause a second install upload. The server stores each upload as its own row.

The SDK sends the snapshot only to `Endpoint`. Debug logs do not print `API_KEY` or the IDFA value. The dev key is public. Do not treat it as a secret.

## Sample

Import the Basic sample. Open `AdTrackSample.unity`, or add `AdTrackSample` to a GameObject. Press Play. Enter the 16 character player id. Press the button.

## Tests

From the repository root:

```bash
dotnet test Tests/DotNet~/AdTrack.Core.Tests.csproj
```

This runs the core tests and the AppsFlyer-compatible mapping tests. In Unity, add `appsflyer-unity-plugin` to the `testables` array in `Packages/manifest.json` to run all EditMode tests in `Tests/Editor`, including the API signature tests for both layers.
