// Google ships the Firebase SDK for these alone: a WebGL player, among others, has none of its assemblies.
#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS || UNITY_STANDALONE
#define HAS_FIREBASE_SDK
#endif
using System;
using System.Threading;
using System.Threading.Tasks;
using RiseOn.Bootstrap;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if HAS_FIREBASE_SDK
using Firebase;
#endif
#if HAS_FIREBASE_SDK && FIREBASE_SUPPORT_APPCHECK
using Firebase.AppCheck;
#endif

namespace RiseOn.Firebase {
    /// <summary>Consumer state for the pack startup owned by its Bootstrap step.</summary>
    public static class FirebaseSdk {
        internal static readonly FirebaseInitBootStep boot = new();
        public static BootStep Boot => boot;
        public static bool IsSimulated { get; private set; }
        public static bool IsReady { get; private set; }
        private static Attempt                 current              = new();
#if HAS_FIREBASE_SDK
        private static bool                    configured;
#endif

        /// <summary>Whether Firebase runs here: on Android, on iOS and in the Editor, not in a WebGL or desktop player.</summary>
        public static bool IsSupported => Application.isEditor || Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer;

        internal static async UniTask<FirebaseInitResult> StartAsync(CancellationToken token) {
            token.ThrowIfCancellationRequested();
            IsReady = false;
            IsSimulated = false;
            current = new Attempt { Token = token };
            var attempt = current;
            try {
                Run();
                return await attempt.Result.Task.AttachExternalCancellation(token);
            } catch (Exception error) { attempt.Fail(error); throw; }
        }

        // Static state outlives a play session when the Editor skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics() {
            IsReady = false;
            IsSimulated = false;
            current     = new Attempt();
#if HAS_FIREBASE_SDK
            configured = false;
#endif
        }

        private static void Run() {
            if (!IsSupported) {
                Debug.LogError($"{nameof(FirebaseSdk)}: Firebase does not run on {Application.platform}, only on Android and iOS; the packages that use it stand still");
                current.Result.TrySetResult(new FirebaseInitUnsupported());
                return;
            }

            if (Application.isEditor && FirebaseSettings.Current.editorStartup is not EditorStartup.Native) {
                if (FirebaseSettings.Current.editorStartup is EditorStartup.Failure) {
                    current.Result.TrySetResult(new FirebaseInitFailed(new FirebaseInitException("Editor simulation failure")));
                    return;
                }

                IsReady = true;
                IsSimulated = true;
                current.Result.TrySetResult(new FirebaseInitSucceeded());
                return;
            }

#if HAS_FIREBASE_SDK
            RunAsync(current).Forget();
#endif

#if ((HAS_FIREBASE_SDK))
            static async UniTaskVoid RunAsync(Attempt attempt) {
                try { attempt.Result.TrySetResult(await AttemptAsync(attempt)); }
                catch (Exception error) { attempt.Fail(error); }

                // Runs on its own up to the first await, so the settings still apply before the first scene loads.
                static async UniTask<FirebaseInitResult> AttemptAsync(Attempt attempt) {
                    // A run that could not apply them tries again, still before any other Firebase call.
                    if (!configured) {
                        try {
                            var settings = FirebaseSettings.Load();
                            FirebaseApp.LogLevel = Enum.Parse<LogLevel>(settings.LogLevel.ToString());
                            SetUpAppCheck(settings);
                        } catch (Exception e) {
                            return Fail(new FirebaseInitException("the settings could not be applied", e));
                        }

                        configured = true;
                    }

                    DependencyStatus status;
                    try {
                        status = await FirebaseApp.CheckAndFixDependenciesAsync();
                    } catch (Exception e) {
                        return Fail(new FirebaseInitException("the dependency check threw", e));
                    }

                    await UniTask.SwitchToMainThread();
                    EnsureCurrent(attempt);
                    // Not only Google Play services: an Android build without google-services.json also gets UnavailableInvalid.
                    if (status is not DependencyStatus.Available) return Fail(new FirebaseInitException($"the dependency check returned {status}"));

                    FirebaseApp app;
                    try {
                        app = FirebaseApp.DefaultInstance;
                    } catch (Exception e) {
                        return Fail(new FirebaseInitException("the default app could not be created", e));
                    }

                    Debug.Log($"{nameof(FirebaseSdk)}: ready ({app.Options.ProjectId})");
                    IsReady = true;
                    return new FirebaseInitSucceeded();

                    static FirebaseInitResult Fail(FirebaseInitException error) {
                        Debug.LogError($"{nameof(FirebaseSdk)}: {error.Message}{(error.InnerException != null ? $" ({error.InnerException.Message})" : "")}; waiting for a retry");
                        return new FirebaseInitFailed(error);

                    }

                    static void SetUpAppCheck(FirebaseSettings settings) {
                        if (!settings.AppCheck) return;

#if FIREBASE_SUPPORT_APPCHECK
                        var factory = AppCheckFactory(settings);
                        if (factory == null) {
                            throw new InvalidOperationException($"App Check has no provider on {Application.platform}");
                        }

                        FirebaseAppCheck.SetAppCheckProviderFactory(factory);
#endif
#if !FIREBASE_SUPPORT_APPCHECK
                        throw new InvalidOperationException("App Check is on but com.google.firebase.app-check is not installed");
#endif
                    }
                }

#if ((HAS_FIREBASE_SDK)) && ((FIREBASE_SUPPORT_APPCHECK))
                static IAppCheckProviderFactory AppCheckFactory(FirebaseSettings settings) {
                    if (Application.isEditor) return EditorDebugFactory();
                    if (Debug.isDebugBuild && settings.AppCheckDebugInDevelopmentBuilds) return DebugAppCheckProviderFactory.Instance;

                    switch (Application.platform) {
                        case RuntimePlatform.Android:
                            return PlayIntegrityProviderFactory.Instance;
                        case RuntimePlatform.IPhonePlayer:
                            switch (settings.AppCheckIOSProvider) {
                                // Firebase's own setup falls back to DeviceCheck before iOS 14, which has no App Attest.
                                case AppCheckIOSProvider.AppAttest:   return IOSMajorVersion() >= 14 ? AppAttestProviderFactory.Instance : DeviceCheckProviderFactory.Instance;
                                case AppCheckIOSProvider.DeviceCheck: return DeviceCheckProviderFactory.Instance;
                                default:                              throw new ArgumentOutOfRangeException(nameof(settings.AppCheckIOSProvider), settings.AppCheckIOSProvider, null);
                            }
                        default:
                            return null;
                    }

                    // The desktop debug provider makes no token of its own: it takes one made in the Firebase console, which each
                    // developer keeps in their UserSettings so it never ships.
                    static IAppCheckProviderFactory EditorDebugFactory() {
#if UNITY_EDITOR
                        var token = UnityEditor.EditorUserSettings.GetConfigValue(AppCheckEditorTokenKey);
                        if (string.IsNullOrEmpty(token)) {
                            Debug.LogWarning($"{nameof(FirebaseSdk)}: App Check in the Editor needs a debug token; add one in Project Settings > RiseOn > Firebase");
                        } else {
                            DebugAppCheckProviderFactory.Instance.SetDebugToken(token);
                        }
#endif
                        return DebugAppCheckProviderFactory.Instance;
                    }

                    // SystemInfo, not UnityEngine.iOS.Device, which the Android player does not have; it reads like "iOS 17.4.1".
                    static int IOSMajorVersion() {
                        var text  = SystemInfo.operatingSystem;
                        var start = 0;
                        while (start < text.Length && !char.IsDigit(text[start])) start++;

                        var end = start;
                        while (end < text.Length && char.IsDigit(text[end])) end++;
                        return int.TryParse(text.Substring(start, end - start), out var major) ? major : 0;
                    }
                }
#endif
            }
#endif
        }

        /// <summary>The EditorUserSettings key of the App Check debug token the Editor uses.</summary>
        internal const string AppCheckEditorTokenKey = "RiseOn.Firebase.AppCheckDebugToken";

        private static void EnsureCurrent(Attempt attempt) {
            attempt.Token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(current, attempt)) throw new OperationCanceledException("Startup attempt superseded");
        }

        internal sealed class Attempt {
            public CancellationToken Token;
            public readonly UniTaskCompletionSource<FirebaseInitResult> Result = new();

            // A Retry drops a failed attempt; reading its error now keeps the finalizer from logging it as unobserved. Awaiters still receive it.
            public void Fail(Exception error) {
                Result.TrySetException(error);
                try { Result.Task.GetAwaiter().GetResult(); } catch (Exception) { }
            }
        }
    }
}