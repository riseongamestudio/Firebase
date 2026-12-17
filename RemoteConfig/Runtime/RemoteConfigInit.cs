// Google ships the Firebase SDK for these alone: a WebGL player, among others, has none of its assemblies.
#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS || UNITY_STANDALONE
#define HAS_FIREBASE_SDK
#endif
using System;
using System.Threading;
using RiseOn.Bootstrap;
using RiseOn.Firebase;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if HAS_FIREBASE_SDK
using Firebase.RemoteConfig;
#endif

namespace RiseOn.Firebase.RemoteConfig {
    /// <summary>Consumer state for the pack startup owned by its Bootstrapper step.</summary>
    public static class FirebaseRemoteConfigSdk {
        private static UniTaskCompletionSource completion = new();
        internal static readonly FirebaseRemoteConfigSdkBootStep boot = new();
        public static BootStep Boot => boot;
        public static bool IsSimulated { get; private set; }
        internal static bool IsUnsupported { get; private set; }
        public static bool IsReady { get; private set; }
        private static bool started;
        private static Attempt                 current    = new();
#if HAS_FIREBASE_SDK
        private static bool                    configured;
        private static FirebaseRemoteConfig    listening;
#endif

        /// <summary>Waits for the current Boot attempt; throws before Boot or when that attempt fails.</summary>
        public static UniTask WaitUntilCompleteAsync() {
            if (!started) throw new InvalidOperationException("Run FirebaseRemoteConfigSdk.Boot first.");
            return ReadCompletionAsync(current, completion);

            static async UniTask ReadCompletionAsync(Attempt attempt, UniTaskCompletionSource completed) {
                var result = await attempt.Result.Task;
                if (result is FirebaseRemoteConfigSdkFailed failed && !IsReady) throw failed.Error;
                await completed.Task;
            }
        }

        internal static async UniTask<FirebaseRemoteConfigSdkResult> StartAsync(CancellationToken token) {
            token.ThrowIfCancellationRequested();
            started = true;
            IsReady = false;
            IsSimulated = false;
            current = new Attempt { Token = token };
            completion = new();
            var attempt = current;
            try {
                Run();
                return await attempt.Result.Task.AttachExternalCancellation(token);
            } catch (Exception error) { attempt.Fail(error); throw; }
        }

        // Static state outlives a play session when the Editor skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics() {
            started = false;
            IsUnsupported = false;
            IsReady = false;
            IsSimulated = false;
            completion = new UniTaskCompletionSource();
            current    = new Attempt();
#if HAS_FIREBASE_SDK
            configured = false;
            if (listening != null) listening.OnConfigUpdateListener -= OnConfigUpdate;
            listening = null;
#endif
            RemoteValues.Forget();
        }

        private static void Run() {
            if (!FirebaseSdk.IsSupported) {
                Debug.LogError($"{nameof(FirebaseRemoteConfigSdk)}: Remote Config does not run on {Application.platform}; every value keeps its in-app default");
                IsUnsupported = true;
                current.Result.TrySetResult(new FirebaseRemoteConfigSdkUnsupported());
                completion.TrySetResult();
                return;
            }

            if (Application.isEditor && FirebaseRemoteConfigSettings.Current.editorStartup is not EditorStartup.Native) {
                if (FirebaseRemoteConfigSettings.Current.editorStartup is EditorStartup.Failure) {
                    current.Result.TrySetResult(new FirebaseRemoteConfigSdkFailed(new InvalidOperationException("Editor simulation failure"), false, null, () => ContinueSimulationAsync()));
                    return;
                }
                RemoteValues.Apply(RemoteValues.All, _ => null);
                IsReady = true;
                IsSimulated = true;
                completion.TrySetResult();

                current.Result.TrySetResult(new FirebaseRemoteConfigSdkSucceeded());
                return;
            }

#if HAS_FIREBASE_SDK
            RunAsync(current).Forget();
#endif

#if ((HAS_FIREBASE_SDK))
            static async UniTaskVoid RunAsync(Attempt attempt) {
                if (!FirebaseSdk.IsReady || FirebaseSdk.IsSimulated) {
                    attempt.Result.TrySetResult(new FirebaseRemoteConfigSdkFailed(new InvalidOperationException("Native Remote Config requires FirebaseSdk.Boot with Native Editor startup."), false, null, null));
                    return;
                }
                try { attempt.Result.TrySetResult(await AttemptAsync(attempt)); }
                catch (Exception error) { attempt.Fail(error); }

                static async UniTask<FirebaseRemoteConfigSdkResult> AttemptAsync(Attempt attempt) {
                    FirebaseRemoteConfigSettings settings;
                    FirebaseRemoteConfig         config   = null;
                    var                          fetching = false;
                    try {
                        settings = FirebaseRemoteConfigSettings.Load();
                        config   = FirebaseRemoteConfig.DefaultInstance;
                        if (!configured) {
                            await config.SetDefaultsAsync(RemoteValues.All.ToDictionary(value => value.Key, value => (object)Default(settings, value.Key)));
                            await config.SetConfigSettingsAsync(new ConfigSettings {
                                FetchTimeoutInMilliseconds         = (ulong)settings.FetchTimeoutSeconds * 1000
                              , MinimumFetchIntervalInMilliseconds = (ulong)FetchInterval(settings).TotalMilliseconds
                            });
                            configured = true;
                        }

                        switch (settings.Loading) {
                            case RemoteConfigLoading.WaitForFetch:
                                fetching = true;
                                await config.FetchAsync(FetchInterval(settings));
                                fetching = false;
                                await config.ActivateAsync();
                                break;
                            case RemoteConfigLoading.NextLaunch:
                                await config.ActivateAsync();
                                break;
                            default:
                                throw new ArgumentOutOfRangeException(nameof(settings.Loading), settings.Loading, null);
                        }
                        await UniTask.SwitchToMainThread();
                        EnsureCurrent(attempt);
                        var result = Complete(config, attempt);
                        if (result is FirebaseRemoteConfigSdkSucceeded && settings.Loading is RemoteConfigLoading.NextLaunch) FetchForNextLaunchAsync(config, FetchInterval(settings)).Forget();
                        return result;
                    } catch (OperationCanceledException) { throw; }
                    catch (Exception e) {
                        await UniTask.SwitchToMainThread();
                        EnsureCurrent(attempt);
                        // The fetch faults with an empty FirebaseException; the reason is in the config info, which holds an earlier
                        // fetch's for any other failure.
                        var reason = fetching ? config.Info.LastFetchFailureReason : FetchFailureReason.Error;
                        var cause  = $"{reason}{(string.IsNullOrEmpty(e.Message) ? "" : ": " + e.Message)}";
                        Debug.LogError($"{nameof(FirebaseRemoteConfigSdk)}: loading failed ({cause}); waiting for a retry or continue");
                        return new FirebaseRemoteConfigSdkFailed(e, reason is FetchFailureReason.Throttled, RetryAsync, () => ContinueAsync(config, attempt));
                    }

                    // Nothing waits on it: a failure only means the next launch keeps today's values and fetches again.
                    static async UniTaskVoid FetchForNextLaunchAsync(FirebaseRemoteConfig config, TimeSpan interval) {
                        try {
                            await config.FetchAsync(interval);
                            await UniTask.SwitchToMainThread();
                            Debug.Log($"{nameof(FirebaseRemoteConfigSdk)}: fetched for the next launch");
                        } catch (Exception) {
                            await UniTask.SwitchToMainThread();
                            Debug.LogWarning($"{nameof(FirebaseRemoteConfigSdk)}: fetch for the next launch failed ({config.Info.LastFetchFailureReason})");
                        }
                    }

                    // Bootstrapper owns retries; the internal value transaction reuses the same attempt entry point.
                    static UniTask<FirebaseRemoteConfigSdkResult> RetryAsync() {
                        return StartAsync(current.Token);
                    }

                    static async UniTask ContinueAsync(FirebaseRemoteConfig config, Attempt attempt) {
                        EnsureCurrent(attempt);
                        // Without an instance every value already holds its in-app default.
                        if (config == null) {
                            await UniTask.SwitchToMainThread();
                            EnsureCurrent(attempt);
                            RemoteValues.Apply(RemoteValues.All, _ => null);
                            IsReady = true;
                            completion.TrySetResult();
                            return;
                        }

                        // A fetch from an earlier launch may wait unactivated.
                        await config.ActivateAsync();

                        await UniTask.SwitchToMainThread();
                        EnsureCurrent(attempt);
                        var result = Complete(config, attempt, useDefaults: true);
                        if (result is FirebaseRemoteConfigSdkFailed failed) throw failed.Error;
                    }

                    static string Default(FirebaseRemoteConfigSettings settings, string key) {
                        return settings.Parameters.First(parameter => parameter.Key == key).DefaultValue ?? "";
                    }

                    static TimeSpan FetchInterval(FirebaseRemoteConfigSettings settings) {
                        return TimeSpan.FromMinutes(Debug.isDebugBuild ? settings.DevelopmentMinimumFetchIntervalMinutes : settings.MinimumFetchIntervalMinutes);
                    }

                    static FirebaseRemoteConfigSdkResult Complete(FirebaseRemoteConfig config, Attempt attempt, bool useDefaults = false) {
                        EnsureCurrent(attempt);
                        var result = ApplyLaunch(RemoteValues.All, key => Read(config, key), RetryAsync, () => ContinueAsync(config, attempt), useDefaults);
                        if (result is FirebaseRemoteConfigSdkFailed) return result;

                        Debug.Log($"{nameof(FirebaseRemoteConfigSdk)}: ready ({config.Info.LastFetchStatus}, fetched {config.Info.FetchTime:u})");

                        if (listening == null && RemoteValues.All.Any(value => value.IsLive)) {
                            listening = config;
                            config.OnConfigUpdateListener += OnConfigUpdate;
                        }
                        return result;
                    }
                }
            }
#endif
        }

#if HAS_FIREBASE_SDK

        // Firebase raises this off Unity's thread; the keys are copied before switching.
        private static void OnConfigUpdate(object sender, ConfigUpdateEventArgs args) {
            ApplyUpdateAsync(args.Error, args.UpdatedKeys?.ToArray() ?? Array.Empty<string>()).Forget();

            static async UniTaskVoid ApplyUpdateAsync(RemoteConfigError error, string[] keys) {
                await UniTask.SwitchToMainThread();
                if (listening == null) return;

                if (error is not RemoteConfigError.None) {
                    Debug.LogWarning($"{nameof(FirebaseRemoteConfigSdk)}: real-time updates failed ({error})");
                    return;
                }

                var updated = new HashSet<string>(keys);
                var live    = RemoteValues.All.Where(value => value.IsLive && updated.Contains(value.Key)).ToArray();
                if (live.Length is 0) return;

                var config = listening;
                try {
                    await config.ActivateAsync();
                    await UniTask.SwitchToMainThread();
                    if (!IsReady || !ReferenceEquals(listening, config)) return;
                    RemoteValues.Apply(live, key => Read(config, key));
                } catch (Exception e) {
                    Debug.LogError($"{nameof(FirebaseRemoteConfigSdk)}: applying a live update failed ({e.Message})");
                    return;
                }
            }
        }

        // A key neither the defaults nor a fetch gave reads as a static empty value; null keeps the in-app default.
        private static string Read(FirebaseRemoteConfig config, string key) {
            var value = config.GetValue(key);
            return value.Source is ValueSource.StaticValue ? null : value.StringValue;
        }

#endif

        internal static FirebaseRemoteConfigSdkResult ApplyLaunch(IEnumerable<RemoteValue> values, Func<string, string> read,
            Func<UniTask<FirebaseRemoteConfigSdkResult>> retry, Func<UniTask> proceed, bool useDefaults = false) {
            try {
                RemoteValues.Apply(values, read, useDefaults);
                IsReady = true;
                completion.TrySetResult();
                return new FirebaseRemoteConfigSdkSucceeded();
            } catch (Exception e) {
                Debug.LogError($"{nameof(FirebaseRemoteConfigSdk)}: applying launch values failed ({e.Message}); waiting for a retry or continue");
                return new FirebaseRemoteConfigSdkFailed(e, false, retry, proceed);
            }
        }

        private static UniTask ContinueSimulationAsync() {
            RemoteValues.Apply(RemoteValues.All, _ => null);
            IsReady = true;
            IsSimulated = true;
            current.Result.TrySetResult(new FirebaseRemoteConfigSdkSucceeded());
            completion.TrySetResult();
            return UniTask.CompletedTask;
        }

        private static void EnsureCurrent(Attempt attempt) {
            attempt.Token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(current, attempt)) throw new OperationCanceledException("Startup attempt superseded");
        }

        internal sealed class Attempt {
            public CancellationToken Token;
            public readonly UniTaskCompletionSource<FirebaseRemoteConfigSdkResult> Result = new();

            // A Retry drops a failed attempt; reading its error now keeps the finalizer from logging it as unobserved. Awaiters still receive it.
            public void Fail(Exception error) {
                Result.TrySetException(error);
                try { Result.Task.GetAwaiter().GetResult(); } catch (Exception) { }
            }
        }
    }
}