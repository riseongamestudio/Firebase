# Change log

All significant changes to `com.riseon.firebase` follow [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/).

## [10.0.3] - 2026-12-31

- Expose Firebase configuration diagnostics for service pack editors and place the Firebase menu at RiseOn > Firebase > Core.
- Version 10.0.2 was tagged but never published.

## [10.0.1] - 2026-12-25

- The popup for a failed start, when chosen in the step's settings, has its own words instead of a general message.

## [10.0.0] - 2026-12-23

- **Breaking:** needs RiseOn.Bootstrap 9. What happens when the step fails is now chosen in the step's own settings on the Bootstrap page. The default is to continue, as before.

## [9.0.0] - 2026-12-23

- **Breaking:** needs RiseOn.Bootstrap 7, whose boot steps return `UniTask`.
- **Breaking:** `FirebaseSdk.WaitUntilReadyAsync(token)` is removed: `await FirebaseSdk.Boot.WhenReady(token)` and check `FirebaseSdk.IsReady`.
- **Breaking:** `WaitUntilCompleteAsync` and `WaitUntilFirstAttemptFinishedAsync` are removed: `await FirebaseSdk.Boot.WhenReady(token)` and check `FirebaseSdk.IsReady`.
- Name the FirebaseSdk source file after its type and retain its Unity GUID.
- The link to Bootstrap is the shared one, in the same place on every settings page.

## [8.0.10] - 2026-12-20

- Add offline typed Core actions for Firebase settings creation and validation without credentials, networking, signing, provisioning or native UI.\n- Pin RiseOn Core 8.0.21 for the current Unity 6.7 package graph.

## [8.0.9] - 2026-12-19

- Correct package metadata for the Core subpackage release.

## [8.0.8] - 2026-12-19

- Publish the corrected Odin 4.1 and Unity 6.7 dependency closure.

## [8.0.2] - 2026-12-19

- Republish the corrected Odin 4.1 and Unity 6.7 dependency closure.

## [8.0.1] - 2026-12-19

- Update the Unity 6.7 dependency closure to Core 8.0.19 and Bootstrap 6.0.11.
- Keep the Odin Inspector requirement at `ODIN_INSPECTOR_4_1`.

## [8.0.0] - 2026-12-18

- Retarget Unity 6000.7.0f1 with RiseOn Core 8.0.0 and Bootstrap 6.0.2; no legacy Bootstrapper/Utils dependency remains.
- Keep FirebaseSdk.Boot, retry, Editor simulation, App Check and native dependency checks unchanged.

## [7.0.0] - 2026-12-17

### Changed

- Migration for `com.riseon.firebase@7.0.0`: the package ID remains `com.riseon.firebase`. Use namespace `RiseOn.Firebase` and `FirebaseSdk`. Update assembly references and singular RiseOn settings/resource paths together. No compatibility aliases are provided.


## [6.1.0] - 2026-12-12

- Added `FirebaseInit.WaitUntilReadyAsync(token)` for adapter startup through the existing per-attempt completion contract. UniTask supplies .NET Task conversion and caller cancellation; no separate readiness state or polling loop.
- The plist helper uses a static local function with an explicit dictionary, preserving type/structure checks.
- Build, Firebase settings, and the FCM facade share identity validation. Newtonsoft.Json rejects duplicate keys; plist checks key/value pairs and string types. Configuration snapshots resist external input-list mutation.
- Google Cloud project IDs have 6-30 characters, start with a lowercase letter, and cannot end with a hyphen; the sender uses the shared verified identity.
- Editor integrations use `GetAccessAsync` instead of `GetBearerAsync`, receiving bearer and quota project; add `x-goog-user-project` when the latter is non-null. Cloud uses this contract in the same 6.1.0 release wave.
- Google Cloud CLI (ADC) sends push through a Google account and terminal login; bearer cache uses tokeninfo and requests carry the quota project. Firebase CLI and Service Account remain available.
- FCM tools verify all existing mobile configurations, accept Android-only/iOS-only games, and reject malformed or cross-project configurations.
- Added Editor APIs for project verification and FCM send access for Notifications Cloud (introduced in the unreleased 10 December draft).
- Use served Utils 6.1.3 and Bootstrapper 4.0.2.

## [6.0.0] - 2026-12-08

### Changed

- Configure Boot through Bootstrapper 4.0.0 profiles; the pack declares `CreateDefaults()` and keeps business settings separate.
- Waiting before activation or on a disabled step fails explicitly. RiseOn dependencies match the versions verified in the local sandbox.

## [5.0.1] - 2026-12-07

### Changed

- Install Bootstrapper 3.0.1 and Utils 5.1.3 as listed in README. Narrow Firebase settings ellipsize Google account with a tooltip, matching Debug in Dev Builds and configuration filenames.
- Boot Failed with Retry logs startup failure once; `WaitUntilCompleteAsync` still propagates the exception.

## [5.0.0] - 2026-12-06

- Configure Firebase error title/message in Bootstrapper while reports retain SDK failures. Editor simulation appears under Startup.
- Integrate through `FirebaseInit.Boot`, enabled and blocking by default with BootResult outcomes.
- Remove PopResultAsync and result Retry/Continue callbacks; use Bootstrapper recovery and obtain a fresh WhenReady task after Retry.
- Minimum Bootstrapper 3.0.0 and Utils 5.1.1; pre-Boot API calls fail explicitly.
- Settings live in `Assets/RiseOn/Firebase/Resources/`. Move older assets from `Assets/RiseOn/Resources/` in the Project window, preserving .meta, before mobile builds.
- Editor simulation supports Success/Failure/Native; call native only when IsReady and not IsSimulated. Startup failure offers Retry only.
- Observe WaitUntilFirstAttemptFinishedAsync after Boot without treating it as readiness. Desktop/WebGL return NotApplicable without native calls.
- Create settings is explicit; field edits save immediately with Undo and no pending Apply buffer.

## [4.1.0] - 2026-12-05

### Added APIs

- `FirebaseInit.WaitUntilFirstAttemptFinishedAsync()` lets multiple adapters observe the first success, explicit failure, or unsupported result without consuming the game result. Retry does not reset it; each launch creates a milestone even without domain reload.
- Move pre-Consent adapter gates to that milestone. Keep `WaitUntilCompleteAsync()` and `IsSupported` for SDK calls. Failures still return FirebaseInitFailed to the owner, and readiness waits for successful RetryAsync. Both tasks wait while the SDK has not answered.

### Fixed

- Desktop/WebGL need no mobile/App Check configuration; runtime logs one startup error, returns FirebaseInitUnsupported, and makes no SDK calls. Android/iOS still reject invalid configuration.
- Minimum Utils 4.2.0 matches current local Editor tooling.

## [4.0.1] - 2026-12-05

### Dependencies and documentation

- Use registry Utils 4.1.0 with the release wave.
- Remote Config moves to `com.riseon.remoteconfig` 1.0.0; README points to current instructions.

## [4.0.0] - 2026-12-05

### Breaking API changes

- Remote Config uses separate `com.riseon.remoteconfig` 5.0.0 and `RiseOn.RemoteConfig`. Core grants console-access integration to the new Editor assembly; `RiseOn.Firebase.RemoteConfig.Editor` is no longer granted access.
- Follow RemoteConfig README for dependency, namespace, and serialized type-name migration. Firebase retains app startup, App Check, and shared console access.

## [3.0.3] - 2026-12-04

### Maintenance

- RSA decoding helpers live inside `ReadRsaPem`; DER parsing and key-component normalization are unchanged.
- Minimum Utils 4.0.1 matches current Editor APIs without changes to game Firebase calls.

## [3.0.2] - 2026-12-03

### Fixed

- Narrow Project Settings ellipsize configuration filenames with full-name tooltips; icon/value columns and click/double-click remain unchanged.

## [3.0.1] - 2026-12-03

### Fixed

- Duplicate/cross-project configuration problems offer **Select files**; unreadable files offer **Open file**. Errors remain at page top and invalid builds remain blocked.
- App Check enabled without its SDK returns FirebaseInitFailed while modules wait. Install the SDK or explicitly disable unused App Check, then Retry.

## [3.0.0] - 2026-12-03

### Shared alignment

- Sibling documentation links use full GitHub URLs in independently installed tarballs.
- Launcher, checklist, and lint/release workflows share one SHA/digest-checked UPM revision. Run `python tools/riseon.py check` through CONTRIBUTING; tooling stays outside package archives.
- Package metadata identifies the source; self-install examples match manifests. Maintainers inspect C# worktree/blob/archive bytes before release; versions remain unchanged until release.

### Changed

- Player builds support Android/iOS only; prebuild rejects other targets. Remove Firebase/dependents from desktop/WebGL projects when upgrading this version.
- Use Utils 3.0.0 for corrected Editor helpers; package versions remain unchanged until release.

### Fixed

- Missing App Check SDK fails the attempt without marking configured or opening WaitUntilCompleteAsync; install then Retry.
- Console-access warnings and Browse appear at page top. Access/App Check children indent one level; Editor uses nameof while preserving serialized keys.
- Single-use helpers are static local functions.
- C# source keeps BOM, CRLF, and no final newline in Git/archives; .gitattributes prevents conversion during add.

## [2.0.0] - 2026-11-28

### Added

- WebGL/desktop build without removing the pack: builds warn rather than stop. FirebaseInit logs one runtime error and finishes; PopResultAsync returns FirebaseInitUnsupported. See Other platforms in README.
- FirebaseInit.IsSupported reports platform support.

### Changed

- WaitUntilCompleteAsync returns UniTask instead of FirebaseApp, keeping vendor types out of pack APIs so callers compile on WebGL without that SDK. On Android/iOS, obtain FirebaseApp.DefaultInstance after waiting.

### Removed

- FirebaseInitException.Status; the message still records Google Play services check results.

## [1.0.4] - 2026-11-27

### Changed

- Config files rows show filename (`google-services.json`, `GoogleService-Info.plist`) and a Unity platform icon instead of Android/iOS labels.
- Utils dependency 2.1.0.

## [1.0.3] - 2026-11-26

### Changed

- Configuration rows resemble object fields with their Firebase project. Click selects in Project; double-click opens. Missing files offer Open Firebase, targeting known Project settings when the other configuration identifies the project; app-ID mismatch offers Player Settings.
- Missing App Check package errors move to page top instead of the collapsed section. The section remains editable while disabled for preparation.
- Narrow Google account rows use one-line ellipsis and full tooltips instead of overflowing.
- RiseOn release-wave Utils dependency 2.0.0.

## [1.0.2] - 2026-11-20

### Changed

- Unity minimum becomes the tested development version 6000.3 instead of untested 6000.0. Package Manager rejects older projects through package.json unity metadata.
- RiseOn release-wave Utils dependency 1.0.18.

## [1.0.1] - 2026-11-20

### Fixed

- Without Odin, all Odin-dependent assemblies are excluded and one Requirements error remains, avoiding a compiler cascade.

## [1.0.0] - 2026-11-20

Initial release.
