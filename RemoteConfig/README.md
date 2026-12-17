# RiseOn Firebase Remote Config

Typed Firebase Remote Config values with Bootstrap startup and generated keys. The package uses the `RiseOn.Firebase.RemoteConfig` namespace.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](CHANGELOG.md)
- [License](LICENSE.md)

## Requirements

Unity 6000.7.0f1, Firebase 8.0.0, Core 8.0.0, Bootstrap 6.0.2, and UniTask 2.5.11.

## Installation

Add the RiseOn registry and install `com.riseon.firebase.remoteconfig` version `4.0.4`.

```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon","com.google.firebase"]}],"dependencies":{"com.riseon.firebase.remoteconfig":"4.0.4"}}
```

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

See [CHANGELOG.md](CHANGELOG.md).

## License

See [LICENSE.md](LICENSE.md).
