# Contributing to Firebase

Authors and reviewers follow the [RiseOn revision 1 rules](https://github.com/riseongamestudio/upm/blob/037294ee1a34e3f02cc15eb1889a5635dacb79ed/CONTRIBUTING.md). Launcher, lint, and release use the same immutable tooling SHA `aaf247b2f062e299945a67000425bd593d700074`; update SHA and digest only after reviewing the tooling diff.

Use Python 3.11+, run `python tools/riseon.py bootstrap`, and install requirements from the returned path. The launcher verifies SHA/digest; an exact UPM clone can be supplied with `--tooling-root <clone-upm>`. Verify bootstrap in a fresh copy without cache and confirm the pin is public before accepting CI.

```text
python tools/riseon.py check --all --worktree --repository riseongamestudio/Firebase
python tools/riseon.py check --all --ref HEAD --repository riseongamestudio/Firebase
```

Record behavior and migration in `[Unreleased]`; check links, dependencies, C# BOM/CRLF/no final newline, and preserve existing GUIDs. Review Odin/no-Odin Editor/Android/iOS logs from a [fresh sandbox](https://github.com/riseongamestudio/upm/blob/037294ee1a34e3f02cc15eb1889a5635dacb79ed/docs/sandbox.md); UI/native changes also need relevant images, interaction, build, or device evidence. Lint does not replace those checks.

Publishers follow the [release process](https://github.com/riseongamestudio/upm/blob/037294ee1a34e3f02cc15eb1889a5635dacb79ed/docs/standards/release.md), commit code first, verify dependency closure, and dry-run before authorized remote actions. Lint reads the repository without secrets. Export-ignore excludes launcher, workflows, and tooling configuration from package archives.

## Crashlytics symbol verification

Android release preprocessing temporarily selects Full symbols and ZIP output before Unity generates its native build. Postprocessing restores the previous machine-local values; an Editor delay callback also restores them when a failed build skips postprocessing, and the quit callback covers immediate batch Editor shutdown. Verify this by starting with symbols disabled, checking the generated ELF debug sections and ZIP, and checking both values again after success and failure.

The generated Gradle task uses Google's public buildtools JAR and the app ID from google-services data, following the [Firebase CLI source](https://github.com/firebase/firebase-tools/blob/master/src/commands/crashlytics-symbols-upload.ts) without account login. For fixtures only, `-PriseonCrashlyticsDryRun=true` checks wiring without generation/upload; `-PriseonCrashlyticsGenerateOnly=true` generates without upload. Receipts distinguish these outcomes. Normal builds use neither flag. Each generation clears only .riseon-crashlytics-symbols: the JAR uploads all cached files, deletes successful uploads and leaves failed uploads behind.

On iOS the only export change is the mandatory collection-off plist flag. Google's plugin owns its Xcode script phases, inputs and dSYM upload. Do not patch or wrap them.

The settings page shows a versioned Android upload outcome and short reason. Retry runs the same generated Gradle task with redirected output, progress and no process window. Full commands/output are stored under Logs/RiseOn/Crashlytics; a removed build disables retry. Batch CLI retries wait. Test hidden process decisions with a local stub, then verify actual success and unreachable-network builds in the authorized test app.

Runtime follows Firebase Analytics' collection rule: non-child and either outside GDPR or consented. The first result in ConsentSdk is currently assigned without StateChanged, so a nonblocking observer applies it once available; later changes use StateChanged. Starting Crashlytics must never reset the SDK's remembered collection value. Test consent before/after startup, missing results and withdrawal with a fake SDK. No pending queue or Google API pass-through methods belong here.
