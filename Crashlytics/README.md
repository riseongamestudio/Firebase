# RiseOn Firebase Crashlytics

Find where a released Android or iOS game crashed. Native crashes, Android ANRs and uncaught C# exceptions reach Firebase Crashlytics; release symbols upload automatically. Bootstrap starts reporting in the background after Firebase and Consent. There is no component or extra player dialog to add.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [First report](#first-report)
- [Consent and data](#consent-and-data)
- [Failed symbol uploads](#failed-symbol-uploads)
- [Settings and CLI](#settings-and-cli)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

Use Unity 6000.7.0f1, Odin Inspector, Android or iOS, and the Firebase files already configured in your project. Consent must also be configured, including its platform AdMob app IDs and privacy policy URL. Firebase cannot provide those AdMob IDs.

| Dependency | How to provide it | Purpose |
|---|---|---|
| RiseOn Firebase | Automatic UPM dependency | Firebase startup and configuration |
| Google Firebase Crashlytics | Automatic UPM dependency | Native reports |
| RiseOn Consent | Automatic UPM dependency | Collection permission |
| RiseOn Bootstrap | Automatic UPM dependency | Background startup |
| RiseOn Core | Automatic UPM dependency | Settings and CLI |
| UniTask | Automatic UPM dependency | Asynchronous startup |
| Newtonsoft JSON | Automatic UPM dependency | Build configuration parsing |
| Odin Inspector | Import your licensed copy | Required Editor integration |
| RiseOn Ads / Debug | Optional UPM packages | Ad logs / test commands |

## Installation

Add this dependency, keeping your existing packages and registries:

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

Git: `https://github.com/riseongamestudio/Firebase.git?path=/Crashlytics`. Local: `"com.riseon.firebase.crashlytics": "file:D:/path/to/Firebase/Crashlytics"`. Keep the registries for transitive dependencies. Firebase, Consent, Bootstrap, Core, UniTask and Newtonsoft JSON install automatically. Ads and Debug are optional; the package does not install them.

## Overview

Native crashes are reported on the next launch. Android ANRs require Android 11 or later. Uncaught C# exceptions count as fatal by default; the settings page can classify them as nonfatal instead. Caught exceptions are nonfatal and need an explicit API call. Editor previews send no native reports.

With Ads installed, Displayed and Paid callbacks each add one log line and update `last_ad_format`, `last_ad_network`, `last_ad_placement` and `last_ad_mediation`. These record the latest callback and remain after the ad closes. Displayed has no network or mediation data and records `unknown`; Paid supplies those values.

## Quick start

```csharp
using RiseOn.Firebase.Crashlytics;

FirebaseCrashlyticsSdk.Log("Opened the level");
FirebaseCrashlyticsSdk.SetKey("level", "12");
FirebaseCrashlyticsSdk.SetUserId("opaque-game-account-id");
try {
    LoadLevel();
} catch (System.Exception error) {
    FirebaseCrashlyticsSdk.ReportException(error);
}
```

Call on Unity's main thread. Calls before startup keep their order until reporting is allowed. Refusal or withdrawal discards pending calls. Logs and keys accompany reports; a log alone does not create an issue. An empty user id clears it. Avoid names, email addresses, tokens and other private data.

## First report

1. Open **Project Settings > RiseOn > Firebase > Crashlytics**, check the Firebase configuration and click **Open Crashlytics console**.
2. Build and install a player, then let Consent finish. Send a caught exception with `ReportException`, or use the optional Debug pack's **Throw a test exception** / **Crash the app** commands.
3. After a native crash, reopen the game. On iOS, test without the Xcode debugger attached. Wait a few minutes and check the dashboard for a report with readable frames and no missing-symbol warning.

An iOS export must still be built/archived in Xcode on macOS. A successful symbol upload does not itself prove that Google received a crash report. See [Google's first-report guide](https://firebase.google.com/docs/crashlytics/unity/get-started).

## Consent and data

Native collection starts off. The pack uses Consent's device-storage permission: collection is allowed for a non-child player outside GDPR regions or after their consent in a GDPR region. Your notice must cover diagnostics. Managed calls stop immediately on withdrawal; Google's persisted native collection override takes effect on the next launch, and stored reports can be sent after re-enabling. See [Google's collection behavior](https://firebase.google.com/docs/crashlytics/unity/customize-crash-reports#enable_opt-in_reporting).

Google receives crash stacks, device/app/OS metadata, installation identifiers and the logs, keys, user id and exceptions you supply. Symbols contain function names and source paths. Firebase Analytics is also a vendor dependency; this switch does not govern its separate collection. Complete your store disclosures using [Firebase privacy information](https://firebase.google.com/support/privacy).

## Failed symbol uploads

Release builds upload native symbols without a Firebase login. Android symbol settings change only for the build and are restored afterward, including failed builds. Development builds skip automatic upload.

If an upload fails, the build continues and the Console gives its cause and exact retry command. Keep that generated build folder and symbols, restore the connection and run the printed command, or rebuild the release. Check the dashboard for missing symbols. Turning **Upload symbols** off can leave unreadable native frames.

## Settings and CLI

Open **Project Settings > RiseOn > Firebase > Crashlytics**. Core's action CLI offers the same operations:

| Page operation | Core action |
|---|---|
| Read config, switches, last upload and console URL | `crashlytics.status` with `{}` |
| Set fatal classification and symbol uploads | `crashlytics.settings.set` with `{"uncaughtExceptionsFatal":true,"uploadSymbols":true}` |
| Move misplaced settings into Resources | `crashlytics.settings.move` with `{}` |
| Open the dashboard | `crashlytics.console.open` with `{}` |

Use Core's preview/apply flow for mutations. Defaults need no settings asset; edits save under `Assets/RiseOn/Resources`. Upload status is local to this machine.

## Components

No runtime component is required.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

See [LICENSE.md](LICENSE.md).
