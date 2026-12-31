# RiseOn Firebase Crashlytics

Crashlytics tells you where a released game crashed. Install this pack in a project that already uses RiseOn Firebase and Consent. Bootstrap starts it in the background after those services. There is no component to add and no separate player dialog.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Readable native crashes](#readable-native-crashes)
- [Settings and CLI](#settings-and-cli)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

Use Unity 6000.7.0f1, Odin Inspector 4.1, Android or iOS. Keep the Firebase config files already used by your project. The Firebase Unity products must use matching SDK versions; this package uses Google's 13.17.0 SDK.

Consent must be configured too. Its current build checks require platform AdMob app IDs and a privacy policy URL, including in a project that adds Crashlytics without Ads. A Firebase-only project therefore has this existing Consent setup step; the pack cannot derive an AdMob app ID from the Firebase app ID.

## Installation

Add the package while keeping your existing dependencies and registries:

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

On Android and iOS, Google's SDK captures native crashes and uncaught C# exceptions. Uncaught C# exceptions count as fatal by default, even if Unity continues running. Change **Uncaught exceptions are fatal** under **Project Settings > RiseOn > Firebase > Crashlytics** to classify them as nonfatal. Exceptions you catch yourself are reported only when you call `ReportException`; they remain nonfatal.

Android ANRs are collected on Android 11 and later and delivered on a later launch. iOS does not provide the same ANR reporting through this SDK. Native crashes are sent after the player opens the game again. Caught exceptions, logs and keys accompany reports; logging a line does not create a standalone issue.

`FirebaseCrashlyticsSdk.Boot` requires `FirebaseSdk.Boot` and `ConsentSdk.Boot`. Its default is background execution with Bootstrap's continue branch on failure. A failure returns a `BootFailure`; the game can inspect it and explicitly retry through Bootstrap. Startup never waits for a network upload. In the Editor there are no native reports. Desktop and WebGL players return unsupported and log one initialization error.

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

Call on Unity's main thread. Calls made before startup retain their order and are delivered after startup and permission. A refusal or withdrawal discards pending calls and drops new calls; granting again does not replay that data. Pass an empty user id to clear it. Keep keys and messages short: Google's SDK limits keys and its log buffer. Avoid names, email addresses, authentication tokens and other private data.

With Ads installed, the optional assembly sets `ad_format`, `ad_network`, `ad_placement` and `ad_sdk` from its display/impression events. `ad_sdk` is the mediation identifier. Network and SDK keys are cleared when a new full-screen ad displays and filled by its paid callback. Full-screen ads take priority over banner/MRec context; the integration observes screen ownership and slot insets to clear or restore keys when the ad closes. In-feed and collapsible native ads do not expose enough public visibility information for the same guarantee. The current Ads public events do not expose Google's response ID, so this package cannot attach it without an Ads contract change.

## Consent and data sent to Google

The pack writes `firebase_crashlytics_collection_enabled=false` to the generated Android launcher manifest and `FirebaseCrashlyticsCollectionEnabled=false` to the exported iOS plist. These are native defaults before C# startup. Runtime overrides persist and take precedence over these defaults on subsequent launches.

It applies the same policy as Firebase Analytics: `!ChildDirected && (!GdprApplies || HasUserConsent)`. `HasUserConsent` is the Consent pack's device-storage permission (TCF Purpose 1). `CanRequestAds` only says a decision exists; ATT is permission for tracking, so neither is used to authorize crash reports. This is the consent signal available in the existing pack, not a separate crash-report purpose. The game's privacy notice/CMP must cover crash diagnostics and Google's processing; an advertising permission alone does not establish that notice.

Withdrawal closes this wrapper's managed dispatch immediately and calls Google's collection switch. Google's native switch takes full effect on the next launch; it does not undo already transmitted data. The SDK can keep reports locally while automatic collection is disabled and can send them after collection is enabled again. This pack cannot promise immediate deletion or immediate cessation of all native reporting in the current process. See [Google's collection API](https://firebase.google.com/docs/reference/unity/class/firebase/crashlytics/crashlytics) and [opt-in reporting](https://firebase.google.com/docs/crashlytics/unity/customize-crash-reports#enable_opt-in_reporting).

Google receives crash stacks, device/app/OS metadata and installation identifiers, plus the custom keys, logs, user id and exceptions the game supplies. Crashlytics includes Firebase Installations/Sessions dependencies. The vendor dependency also includes Firebase Analytics, so assess its separate collection and breadcrumb policy with the Analytics pack; this wrapper's switch does not govern Analytics. Complete your store's privacy disclosures using [Firebase's data collection information](https://firebase.google.com/support/privacy) and [Crashlytics terms](https://firebase.google.com/terms/crashlytics).

Release symbol uploads also send native debugging metadata, including function names and source paths used for symbolication.

## Readable native crashes

Release symbols must match the exact binary and architecture. Keep the release artifacts.

**Android:** the page reports a build issue and offers **Fix** when Unity's symbols are not **Debugging** with **ZIP** output. This explicitly changes the project's Android build settings. The pack does not silently rewrite persistent project settings. Release builds then run `:unityLibrary:riseonUploadCrashlyticsSymbols` automatically. It generates Breakpad symbols from `unityLibrary/symbols` and uploads with Google's Crashlytics buildtools JAR, using the Firebase app id from the matching `google-services.json` client. No Firebase CLI, account login or service-account key is required. This follows the [Firebase CLI implementation](https://github.com/firebase/firebase-tools/blob/master/src/commands/crashlytics-symbols-upload.ts) and its [buildtools helper](https://github.com/firebase/firebase-tools/blob/master/src/crashlytics/buildToolsJarHelper.ts).

If generation, dependency download or upload fails, the build continues with a Console warning, the failure and a retry command. From the generated Gradle project run `gradlew.bat :unityLibrary:riseonUploadCrashlyticsSymbols --console=plain` on Windows, or `./gradlew :unityLibrary:riseonUploadCrashlyticsSymbols --console=plain` elsewhere. Keep that project and its `symbols` directory until upload succeeds. `-PriseonCrashlyticsDryRun=true` exercises task wiring without generating or uploading symbols; `-PriseonCrashlyticsGenerateOnly=true` generates the real symbol files but skips upload. Both record that nothing was uploaded. Gradle writes `riseon-crashlytics-upload.txt` beside its settings file. The task uses Gradle's current process API, including the Gradle bundled with Unity 6000.7.

**iOS:** Google's Unity plugin already adds the Crashlytics upload phase to both the app and UnityFramework targets and enables DWARF with dSYM. The pack updates those existing phases; it does not add duplicate uploaders. It retains the five Xcode 15 input files and includes the debug-dylib input when user script sandboxing and debug dylibs are enabled. The phase runs for release builds. Google's [run script](https://github.com/firebase/firebase-ios-sdk/blob/main/Crashlytics/run) backgrounds upload and discards errors; the pack keeps its Pods/SPM path selection but calls the adjacent `upload-symbols` synchronously. Upload failures then warn with a retry command and leave the Xcode build successful. Each target writes its own declared output receipt. A successful uploader exit does not prove server processing: check the dashboard for missing symbols. Unity export alone cannot produce the final dSYMs. Build/archive in Xcode on macOS. See [Apple symbol setup](https://firebase.google.com/docs/crashlytics/ios/get-deobfuscated-reports).

**Upload release symbols** defaults on. Turning it off skips automatic upload; crashes still arrive but native stacks may be unreadable. Development builds do not auto-upload.

## First report

1. Open the project's **Crashlytics** dashboard with the settings-page button and select the app that matches this build's Firebase config. No separate Crashlytics login or credentials are needed in the project; the first test report completes setup.
2. Build and install an Android or iOS player with the existing Firebase files. Let the Consent flow complete and allow collection.
3. Report a caught test exception with `ReportException`, or install Debug and use **Throw a test exception** / **Crash the app**. Debug tools require the Debug pack's normal tool build setup. Native test crashes are disabled in the Editor.
4. For a native crash, reopen the game. On iOS, disconnect the Xcode debugger before testing a crash. Allow a few minutes, then open the dashboard. Confirm native frames are readable and that no missing-symbol warning remains.

No device crash or report is sent by the package's tests or build checks. A build with dummy Firebase config proves wiring only; it cannot prove Google received a report.

## Settings and CLI

The settings page shows Firebase configuration state, fatal classification, symbol uploads, the last local upload result and the console link. The same operations are registered with the Core action CLI:

| Action | Input / result |
|---|---|
| `crashlytics.status` | `{}`; returns config state, switches, last upload result and console URL |
| `crashlytics.settings.set` | `{"uncaughtExceptionsFatal":true,"uploadSymbols":true}` |
| `crashlytics.symbols.fix` | `{}`; sets Android Debugging + ZIP; available on Android target |
| `crashlytics.settings.move` | `{}`; moves an existing settings asset into Resources |
| `crashlytics.console.open` | `{}`; opens the dashboard in interactive Editor sessions |

Use the Core CLI's action preview/apply flow for mutations. No settings asset is required for defaults; editing saves one under `Assets/RiseOn/Resources`. Upload status is local under `UserSettings/RiseOn` and the generated build folder.

## Failure handling

| Failure point | Result and recovery |
|---|---|
| Firebase or Consent did not start | Prerequisite is not satisfied; Bootstrap owns the result and retry |
| Native initialization or consent call throws | Boot returns failure, or a later consent failure logs its exception with the managed gate closed; explicitly retry startup/consent |
| A custom context call throws | Exception reaches the caller; remaining queued calls retain order |
| Settings outside Resources | Build issue with move action; move the asset and rebuild |
| Android symbols missing | Clear build error and settings/CLI fix before release |
| Android generation/upload unavailable | Build continues, warning and retry command saved |
| Google's Xcode phase missing | Export stops with reimport instructions; do not ship a silently unconfigured uploader |
| Xcode symbol upload fails | Xcode warns; retry with `upload-symbols` or rebuild/archive online |

## Components

No runtime component is required. The Debug integration creates a temporary test component only when its exception command is selected.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

See [LICENSE.md](LICENSE.md).
