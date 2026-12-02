# Contributing

The source of this package is a private Haabiz Games repository. This repository is a filtered mirror of it. Pull requests here are welcome. Accepted changes are applied to the source and mirrored back.

## Tests

Core tests, no Unity needed:

```bash
dotnet test Tests/DotNet~/AdTrack.Core.Tests.csproj
```

The `ci` workflow runs these tests on every push and pull request.

## Unity CI

The `unity` workflow uses [GameCI](https://game-ci.com) with Unity `6000.0.58f2` on Linux. It imports the package into the minimal project in `.ci/TestProject` (Unity ignores dot-folders, so games never import it) and runs two jobs:

- `editmode`: compiles the package and runs the EditMode tests in `Tests/Editor`.
- `android`: builds an empty Android player with the package plugins (`CiBuild.Android`).

The jobs need these repository secrets:

| Secret | Value |
| --- | --- |
| `UNITY_LICENSE` | The full text of a Unity license file (`.ulf`). |
| `UNITY_EMAIL` | The email of the Unity account that owns the license. |
| `UNITY_PASSWORD` | The password of that Unity account. |

When one of them is missing, the `license` job writes a notice and the Unity jobs are skipped. Pull requests from forks do not get secrets, so their Unity jobs are always skipped.

### Activate a Personal license

1. Use a Unity account for CI only. Two-factor login must be off for that account, because CI cannot enter a code.
2. Install Unity Hub on your computer and sign in with that account.
3. In Unity Hub, open **Preferences > Licenses > Add**, and select **Get a free personal license**.
4. Find the license file:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`
5. In this repository, open **Settings > Secrets and variables > Actions** and add `UNITY_LICENSE` (the full file text), `UNITY_EMAIL`, and `UNITY_PASSWORD`.
6. Run the `unity` workflow from the **Actions** tab, or push a commit.

Do not commit the license file. Do not print secret values in workflow logs.

For a Plus or Pro license, use `UNITY_SERIAL` instead of `UNITY_LICENSE`. See the [GameCI activation guide](https://game-ci.com/docs/github/activation). The workflow then needs a small change to the `license` job.
