# Changelog

All notable changes to this package are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow [Semantic Versioning](https://semver.org/).

## [0.0.1] - 2026-12-02

First public version of Haabiz AdTrack, the Haabiz Games ad attribution SDK for Unity games. Package name `games.haabiz.adtrack`.

### Added

- Primary API `HaabizGames.AdTrack.HaabizAdTrack` (assembly `HaabizGames.AdTrack`): `InitSdk`, `Start`, `Stop`, `SetCustomerUserId`, `LogEvent`, `SetSteamId`, conversion and deep link events.
- `install.record` and `event.record` with the public dev key in `x-dev-key`. Retry with backoff.
- Android: Play Install Referrer and Meta Install Referrer.
- iOS: IDFV, Apple Search Ads attribution token, and SKAdNetwork conversion values. No ATT prompt and no IDFA.
- Standalone: launch URL, launch arguments, and Steam id.
- Optional AppsFlyer-compatible API layer in `Compat/AppsFlyer` (assembly `AppsFlyer`, namespace `AppsFlyerSDK`). It is a thin wrapper over the public `HaabizAdTrack` API. Not affiliated with AppsFlyer.
- Basic sample. EditMode tests for both APIs. The core and mapping tests also run with `dotnet test`.

[0.0.1]: https://github.com/HAABIZ-GAME/adtrack-unity-sdk/releases/tag/v0.0.1
