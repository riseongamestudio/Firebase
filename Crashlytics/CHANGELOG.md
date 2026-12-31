# Change log

All significant changes to `com.riseon.firebase.crashlytics` follow [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/).

## [1.0.1] - 2027-01-01

- Player builds keep the bridge to RiseOn Ads. Nothing refers to its assembly, so the build stripped it and crash reports carried no ad network and ad response ID.

## [1.0.0] - 2026-12-31

- Start crash handlers in the background after Firebase, with fatal uncaught C# exceptions by default; games use Google's API directly.
- Write collection-off native defaults and apply Consent results without resetting the remembered SDK value at startup.
- Attach optional loaded-ad response IDs and network keys per format; add optional Debug test commands.
- Upload Android release native symbols without account login; temporarily set and restore Unity symbol settings even after failed builds.
- Show upload status, failure reasons, background retry and logs in settings and Core CLI actions. Google's plugin owns iOS symbol uploading.
