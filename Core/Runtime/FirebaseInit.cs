// Google ships the Firebase SDK for these alone: a WebGL player, among others, has none of its assemblies.
#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS || UNITY_STANDALONE
#define HAS_FIREBASE_SDK
#endif
using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if HAS_FIREBASE_SDK
using Firebase;
#endif
#if HAS_FIREBASE_SDK && FIREBASE_SUPPORT_APPCHECK
using Firebase.AppCheck;
#endif

namespace RiseOn.Firebase {
    /// <summary>
    /// Starts Firebase once per launch on its own, before the first scene loads: applies <see cref="FirebaseSettings"/> (App Check first, as it must come before any other Firebase call), checks Google Play services and asks the player to fix them, then creates the default app.<br/>
    /// Packages that call Firebase await <see cref="WaitUntilCompleteAsync"/>; cross-package startup gates use <see cref="WaitUntilFirstAttemptFinishedAsync"/>.<br/>
    /// If it fails, it waits for the one caller of <see cref="PopResultAsync"/> to retry; a game that uses Firebase does not run without it.<br/>
    /// Where Firebase does not run (see <see cref="IsSupported"/>) it logs one error and completes at once with <see cref="FirebaseInitUnsupported"/>; the packages that use Firebase then stand still.
    /// </summary>
    public static class FirebaseInit {
        private static UniTaskCompletionSource completion           = new();
        private static UniTaskCompletionSource firstAttemptFinished = new();
        private static Attempt                 current              = new();
#if HAS_FIREBASE_SDK
        private static bool                    configured;
#endif

        /// <summary>Whether Firebase runs here: on Android, on iOS and in the Editor, not in a WebGL or desktop player.</summary>
        public static bool IsSupported => Application.isEditor || Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer;

        /// <summary>
        /// Completes on Unity's thread when the default app is ready; failures keep waiting until a retry succeeds.<br/>
        /// On unsupported platforms it completes immediately without an app; check <see cref="IsSupported"/> before calling the SDK.<br/>
        /// Never fails.
        /// </summary>
        public static UniTask WaitUntilCompleteAsync() {
            return completion.Task;
        }

        /// <summary>
        /// Completes when the first initialization attempt ends in success, failure, or an unsupported platform; it does not mean Firebase is ready.<br/>
        /// Multiple callers can observe it without consuming <see cref="PopResultAsync"/>; retries do not reset it, and each launch starts a new milestone.<br/>
        /// An SDK call that never returns keeps this task pending; use <see cref="WaitUntilCompleteAsync"/> before calling Firebase.
        /// </summary>
        public static UniTask WaitUntilFirstAttemptFinishedAsync() {
            return firstAttemptFinished.Task;
        }

        /// <summary>
        /// The result of the current run, for the one caller that handles a failure; a second call for the same run throws, so a failure never reaches two handlers.
        /// </summary>
        public static UniTask<FirebaseInitResult> PopResultAsync() {
            if (current.Popped) throw new InvalidOperationException($"{nameof(FirebaseInit)}: the result of this run was already popped");

            current.Popped = true;
            return current.Result.Task;
        }

        // Static state outlives a play session when the Editor skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            completion           = new UniTaskCompletionSource();
            firstAttemptFinished = new UniTaskCompletionSource();
            current              = new Attempt();
#if HAS_FIREBASE_SDK
            configured = false;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Run() {
            if (!IsSupported) {
                Debug.LogError($"{nameof(FirebaseInit)}: Firebase does not run on {Application.platform}, only on Android and iOS; the packages that use it stand still");
                completion.TrySetResult();
                firstAttemptFinished.TrySetResult();
                current.Result.TrySetResult(new FirebaseInitUnsupported());
                return;
            }

#if HAS_FIREBASE_SDK
            RunAsync(current).Forget();
#endif

#if ((HAS_FIREBASE_SDK))
            static async UniTaskVoid RunAsync(Attempt attempt) {
                var firstAttempt = firstAttemptFinished;
                var result       = await AttemptAsync();
                firstAttempt.TrySetResult();
                attempt.Result.TrySetResult(result);

                // Runs on its own up to the first await, so the settings still apply before the first scene loads.
                static async UniTask<FirebaseInitResult> AttemptAsync() {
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
                    // Not only Google Play services: an Android build without google-services.json also gets UnavailableInvalid.
                    if (status is not DependencyStatus.Available) return Fail(new FirebaseInitException($"the dependency check returned {status}"));

                    FirebaseApp app;
                    try {
                        app = FirebaseApp.DefaultInstance;
                    } catch (Exception e) {
                        return Fail(new FirebaseInitException("the default app could not be created", e));
                    }

                    Debug.Log($"{nameof(FirebaseInit)}: ready ({app.Options.ProjectId})");
                    completion.TrySetResult();
                    return new FirebaseInitSucceeded();

                    static FirebaseInitResult Fail(FirebaseInitException error) {
                        Debug.LogError($"{nameof(FirebaseInit)}: {error.Message}{(error.InnerException != null ? $" ({error.InnerException.Message})" : "")}; waiting for a retry");
                        return new FirebaseInitFailed(error, RetryAsync);

                        // The retrying caller owns the new run, so nobody can pop it.
                        static UniTask<FirebaseInitResult> RetryAsync() {
                            current = new Attempt { Popped = true };
                            RunAsync(current).Forget();
                            return current.Result.Task;
                        }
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
                            Debug.LogWarning($"{nameof(FirebaseInit)}: App Check in the Editor needs a debug token; add one in Project Settings > RiseOn > Firebase");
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

        private sealed class Attempt {
            public readonly UniTaskCompletionSource<FirebaseInitResult> Result = new();
            public          bool                                        Popped;
        }
    }
}