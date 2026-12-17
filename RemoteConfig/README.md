# RiseOn Firebase Remote Config

Typed Firebase Remote Config values with Bootstrap startup and generated keys.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

Unity 6000.7.0f1, Firebase 8.0.4, Core 8.0.4, Bootstrap 6.0.2, UniTask 2.5.11, and Odin Inspector installed from the Asset Store.

## Installation

Add the RiseOn registry and install the package. The Git and local installation forms use the package folder as shown below.

<!-- riseon:self-install -->
```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon","com.google.firebase"]}],"dependencies":{"com.riseon.firebase.remoteconfig":"4.2.0"}}
```
<!-- /riseon:self-install -->

Git installation uses `https://github.com/riseongamestudio/Firebase.git?path=/RemoteConfig`; local installation uses `"com.riseon.firebase.remoteconfig": "file:D:/path/to/Firebase/RemoteConfig"`.

## Overview

The package declares typed parameters in Project Settings, starts through `FirebaseRemoteConfigSdk.Boot`, and keeps in-app defaults when Firebase is unavailable.

## Quick start

```csharp
using RiseOn.Firebase.RemoteConfig;
var result = await FirebaseRemoteConfigSdk.Boot.WhenReady();
```

## Components

`FirebaseRemoteConfigSdk`, `RemoteKeys`, `RemoteKey`, `RemoteValue<T>`, and the generated key source are the public integration surface.

## Change log

Version 4.2.0 restores the Firebase package identity for Core 8 and Bootstrap 6.0.2.

## License

MIT; see [LICENSE.md](LICENSE.md).
