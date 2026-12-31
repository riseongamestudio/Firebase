# RiseOn Firebase Crashlytics

Start Crashlytics after Firebase, apply the player's Consent choice, and upload Android release symbols automatically. Uncaught C# exceptions count as crashes by default. Google's plugin handles iOS symbols in Xcode.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [First report](#first-report)
- [Consent and data](#consent-and-data)
- [Settings and CLI](#settings-and-cli)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

Unity 6000.7.0f1, licensed Odin Inspector, Android or iOS. Configure [Firebase](https://github.com/riseongamestudio/Firebase/blob/main/Core/README.md) and [Consent](https://github.com/riseongamestudio/Consent#readme) once in your project.

## Installation

Keep existing packages and registries:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon", "com.google.firebase"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.google", "com.cysharp", "com.annulusgames"] }
  ],
  "dependencies": {
    "com.riseon.firebase.crashlytics": "1.0.0"
  }
}
```
<!-- /riseon:self-install -->

Git: `https://github.com/riseongamestudio/Firebase.git?path=/Crashlytics`. Local: `"com.riseon.firebase.crashlytics": "file:D:/path/to/Firebase/Crashlytics"`. Dependencies install automatically; Ads and Debug remain optional. Check **Project Settings > RiseOn > Bootstrap** includes **Firebase Crashlytics**; its default runs in the background after Firebase.

## Overview

Reports include native crashes, uncaught C# exceptions and Android ANRs (Android 11+). Editor previews send no reports. With Ads installed, the latest loaded ad supplies `<format>_ad_response_id` and `<format>_ad_network` keys, for example `native_interstitial_ad_network`.

## Quick start

Log, keys and caught exceptions: use [Google's API](https://firebase.google.com/docs/crashlytics/unity/customize-crash-reports) after `await FirebaseCrashlyticsSdk.Boot.WhenReady()` succeeds:

```csharp
using Firebase.Crashlytics;

Crashlytics.Log("Opened level");
Crashlytics.SetCustomKey("level", "12");
Crashlytics.SetUserId("opaque-game-account-id");
try { LoadLevel(); }
catch (System.Exception error) { Crashlytics.LogException(error); }
```

Calling Google's API before Boot starts Firebase ahead of our dependency checks and can throw during initialization. Call from Unity's main thread. A log alone creates no issue; avoid private data in logs, keys and user IDs.

## First report

1. Open **Project Settings > RiseOn > Firebase > Crashlytics** and **Open Crashlytics console**.
2. Build a player, let Consent complete, then call `Crashlytics.LogException` or use Debug's test exception/native crash commands.
3. Reopen after a native crash. Test iOS without the Xcode debugger attached. Allow a few minutes for [the first report](https://firebase.google.com/docs/crashlytics/unity/get-started) and check its frames are readable.

## Consent and data

The first launch starts collection off. Reporting is allowed for non-child players when GDPR does not apply or they consent, matching Firebase Analytics. Later launches preserve Google's remembered collection choice until Consent answers again; the pack never resets it at startup. Google's SDK can keep native crash reports locally while collection is off and send them after enabling; on Android it discards C# exceptions that happen while collection is off. See [Google's collection behavior](https://firebase.google.com/docs/crashlytics/unity/customize-crash-reports#enable_opt-in_reporting).

Google receives stacks, app/device/OS metadata, installation identifiers and supplied context. Symbols include function names and source paths. Cover diagnostics in your privacy notice and store disclosures; see [Firebase privacy information](https://firebase.google.com/support/privacy).

## Settings and CLI

Two switches: count uncaught C# exceptions as crashes, and upload Android symbols. Android release builds temporarily select the required symbols and restore your settings afterward. If upload fails the build continues: restore connectivity, click **Retry upload**, and use **Open log** for details. Keep the generated build and symbols; otherwise **Build again to upload**. Development builds skip uploading. iOS uploads run in Xcode.

For a Firebase app that has never sent a report, run a test build and send one crash first. In our device tests on both platforms, symbols uploaded before the app's first report were not applied; symbols uploaded after it were readable within a few minutes. If that happens, build again.

| Page operation | Core CLI action |
|---|---|
| Config, automatic behavior, switches, last upload, dashboard URL | `crashlytics.status` |
| Retry failed upload; batch mode waits | `crashlytics.symbols.retry` |
| Open full command/output log | `crashlytics.symbols.log.open` |
| Set both switches | `crashlytics.settings.set` with `{"uncaughtExceptionsFatal":true,"uploadAndroidSymbols":true}` |
| Move misplaced settings to Resources | `crashlytics.settings.move` |
| Open dashboard | `crashlytics.console.open` |

Empty inputs are `{}`. Use Core's preview/apply flow for mutations. Upload status is local to this developer and project.

## Components

No component is required.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

See [LICENSE.md](LICENSE.md).
