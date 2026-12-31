# Change log

All significant changes to `com.riseon.firebase.crashlytics` follow [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/).

## [1.0.0] - 2026-12-31

- Add background Crashlytics startup after Firebase and Consent, with fatal uncaught C# exceptions by default.
- Queue context calls in order, gate dispatch on consent and write native collection-off build defaults.
- Add optional Ads callback logs and persistent last-ad keys, plus Debug crash commands.
- Add native release symbol tasks without a Firebase login, temporary Android symbol settings with restoration after failed builds, Xcode script completion, settings and typed Core actions.
