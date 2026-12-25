# RiseOn Firebase

Configure the pack at **Project Settings > RiseOn > Firebase**, and startup at **RiseOn > Bootstrap**. Click **Create settings** to create an asset; opening the page only reads state.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Project settings](#project-settings)
- [App Check](#app-check)
- [Console access](#console-access)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.7.0f1 or newer | Unity Hub | Editor and builds |
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Settings page |
| `com.google.firebase.app` | Automatic, RiseOn registry | Native Firebase app |
| `com.riseon.core` | Automatic, RiseOn registry | Editor controls and refactoring |
| `com.cysharp.unitask` | Automatic, OpenUPM registry | Async API |
| `com.riseon.bootstrap` | Automatic, RiseOn registry | Boot steps and startup order |
| `com.unity.nuget.newtonsoft-json` | Automatic, Unity registry | Reads configuration files |

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon", "com.google.firebase"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.google", "com.cysharp", "com.annulusgames"] }
  ],
  "dependencies": {
    "com.riseon.firebase": "10.0.1"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Firebase.git?path=/Core`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.firebase": "file:D:/path/to/Firebase/Core"`. Keep the registries above: the dependencies come from them.

The `com.google.firebase` scope on RiseOn wins over `com.google` on OpenUPM, because Unity uses the longest matching scope.

## Headless Core actions

The package registers offline typed actions for Firebase settings authoring. They inspect only project-owned settings, never read or print credentials, call Firebase networking, sign requests, provision services, or open native UI:

- `firebase.settings.create` creates the Resources settings asset when absent and refuses occupied paths.
- `firebase.settings.validate` validates settings location and optional App Check package support without reading project credentials or config files.

Firebase project config, credentials and provisioning remain explicit consumer/release workflows.

## Overview

Bootstrap discovers `FirebaseSdk.Boot`, enabled and blocking gameplay by default. Adapters declare `Requires(FirebaseSdk.Boot)`; use native Firebase only when IsReady and not IsSimulated. Editor simulation Success tests Boot without contacting Firebase; Failure tests recovery; Native uses the real SDK and project configuration.

## Quick start

```csharp
using RiseOn.Bootstrap;
using RiseOn.Firebase;
using UnityEngine;

public sealed class FirebaseUser : MonoBehaviour {
    private async void Start() {
        var result = await FirebaseSdk.Boot.WhenReady();
        if (result.Outcome is BootOutcome.Succeeded && !FirebaseSdk.IsSimulated) {
            // Use a Firebase module here.
        }
    }
}
```

On Failed, inspect Failure.Domain/Code/Phase/Exception. **On failure** in the Firebase step on the Bootstrap page decides what follows; by default the game continues, and steps that require Firebase are skipped.

`Boot.WhenReady(token)` returns the outcome of the Boot attempt and `IsReady` says whether it succeeded; canceling one caller does not cancel Firebase or other callers.

Obtain a new `Boot.WhenReady()` after another attempt.

## Other platforms

Desktop/WebGL builds are not blocked by mobile configuration validation. On those Players, FirebaseSdk.Boot returns NotApplicable with an Android/iOS support reason and exactly one Firebase error log. IsReady remains false and no native SDK is called. Disabling the step produces Bootstrap Skipped with a reason; adapters must not treat it as native readiness.

## Project settings

Create settings saves `Assets/RiseOn/Firebase/Resources/RiseOnFirebaseSettings.asset`. Field edits save immediately with Undo; no pending Apply buffer or leave-page prompt exists. Configure startup opens Bootstrap order, progress, and recovery.

Download Android/iOS configuration from Firebase Console into Assets. App IDs must match Player Settings; mobile builds report missing/conflicting configuration. Keep project/app IDs as strings. Build, settings, and sender share validation; duplicate keys, missing identity, and wrongly typed plist values require re-downloading configuration. The [Google Cloud project ID](https://cloud.google.com/resource-manager/docs/creating-managing-projects) has 6-30 characters, starts with a lowercase letter, contains lowercase letters/digits/hyphens, and cannot end with a hyphen.

Use Native for real Editor service tests; Success/Failure create no native app. Configure Log level before Boot. The native step sets App Check before all Firebase calls, checks Google Play services, then creates the default app.

## App Check

Enable App Check when needed, install `com.google.firebase.app-check` from RiseOn, and register the app in Firebase Console. Use App Attest or DeviceCheck on iOS; the SDK uses DeviceCheck before iOS 14 for App Attest. Debug in Dev Builds enables the debug provider for Development Builds; Editor Native uses that provider and a separate token in UserSettings. Enforce in Console only after token-providing builds reach players. Keep tokens and service-account keys outside repositories and build assets.

## Console access

Choose Access under **RiseOn > Firebase**; EditorUserSettings stores the selection per user.

| Access | Notification Cloud send/validate | Setup |
|---|---|---|
| Firebase CLI | Unsupported; Cloud links to the following alternatives | `npm install -g firebase-tools`, Sign in, Refresh; supported tools such as Remote Config use it |
| Google Cloud CLI | Supported with the developer's Google account; no service-account key | Install [Google Cloud CLI](https://cloud.google.com/sdk/docs/install), select the mode, Sign in opens `gcloud auth application-default login`; complete login then Refresh |
| Service Account | Supported | Choose JSON outside the project with permissions on the target; also supported by Remote Config |

Push tools use ADC. Remote Config currently supports only Firebase CLI and Service Account. Firebase CLI sign-in or `gcloud auth login` does not replace ADC. The tool runs `gcloud auth application-default print-access-token`, obtains email/expiry through tokeninfo, and caches in memory until one minute before expiry. Without an email it shows `gcloud ADC`. Refresh rechecks credentials after account changes. No set-quota-project is required: ADC requests use `x-goog-user-project` for the verified target project.

Sending needs `cloudmessaging.messages.create`, for example **Firebase Cloud Messaging API Admin**. ADC also needs `serviceusage.services.use`, for example **Service Usage Consumer**, on the target. Enable **Firebase Cloud Messaging API** (`fcm.googleapis.com`). Problems for missing CLI/ADC, rejected tokens, missing permission, or disabled API provide repair guidance. [ADC and REST](https://cloud.google.com/docs/authentication/rest) and [quota project permissions](https://cloud.google.com/docs/quotas/set-quota-project). The Firebase page shows configuration/access errors and buttons to their repair location.

## Components

| API | Contract |
|---|---|
| FirebaseSdk.Boot | Await its outcome; adapters declare Requires |
| FirebaseSdk.IsReady | Check current-attempt readiness |
| FirebaseSdk.IsSimulated | Distinguish simulation from a native app |
| FirebaseSdk.IsSupported | Check Editor/Android/iOS before Firebase operations |

## Change log

Upgraders read [CHANGELOG.md](CHANGELOG.md) and the Unreleased migration notes.

## Boot profiles

Configure enabled state, blocking/background execution, predecessors, weight, text, failure actions, and slow thresholds per profile in **Project Settings > RiseOn > Bootstrap**. The pack declares only `CreateDefaults()` and required dependencies; business settings stay here.

Auto starts Boot once from the first scene (unassigned scenes use Default). For explicit start, disable Auto and call `BootstrapSdk.Start(BootProfiles.Gameplay)` after applying profile keys. It returns immediately and returns the same BootRun for repeated calls with the same profile. Await `BootstrapSdk.WhenReady()` for blocking steps or the pack BootStep's `WhenReady()` for its outcome. Waiting before activation or on a disabled step fails explicitly; another profile after activation is rejected. Snapshot/Report includes background steps.

## License

Distributors read the MIT [LICENSE.md](LICENSE.md).
