using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Core.TestSupport;
using RiseOn.Firebase.RemoteConfig.Editor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor;
using UnityEditor.Build;

namespace RiseOn.Firebase.RemoteConfig.Tests {
    public sealed class RemoteConfigTests {
        [TestCase("true", true)]
        [TestCase("YES", true)]
        [TestCase("0", false)]
        [TestCase("off", false)]
        public void BooleanSpellingsMatchConsole(string text, bool expected) {
            Assert.That(RemoteValue.ParseBool(text, out var value), Is.True);
            Assert.That(value, Is.EqualTo(expected));
        }

        [TestCase("5.0", true, 5)]
        [TestCase("-3", true, -3)]
        [TestCase("2.5", false, 0)]
        [TestCase("2147483648", false, 0)]
        public void IntegerParsingRejectsFractionAndOverflow(string text, bool valid, int expected) {
            Assert.That(RemoteValue.ParseInt(text, out var value), Is.EqualTo(valid));
            if (valid) Assert.That(value, Is.EqualTo(expected));
        }

        [Test]
        public void SettingsScriptKeepsGuidAndLoadsAtNewNamespace() {
            const string Guid = "8f1eeddaaed07df4789a1b0bca77fdf9";
            var path = UnityEditor.AssetDatabase.GUIDToAssetPath(Guid);
            Assert.That(path, Is.EqualTo("Packages/com.riseon.firebase.remoteconfig/Runtime/FirebaseRemoteConfigSettings.cs"));
            var script = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(path);
            Assert.That(script.GetClass(), Is.EqualTo(typeof(FirebaseRemoteConfigSettings)));
            Assert.That(RemoteConfigSettingsProvider.PagePath, Is.EqualTo("Project/RiseOn/RemoteConfig"));
        }

        [Test]
        public void AppliedSnapshotRevertsRepeatedEditsAndRetainsIdentity() {
            var settings = ScriptableObject.CreateInstance<FirebaseRemoteConfigSettings>();
            try {
                settings.parameters.Add(new RemoteParameter { id = 1234, key = "coins", type = RemoteValueType.Int, defaultValue = "20", live = true });
                RemoteKeysFile.Remember(settings);
                settings.parameters[0].key = "renamed";
                settings.parameters[0].defaultValue = "99";
                RemoteKeysFile.Revert(settings);
                Assert.That(settings.parameters[0].key, Is.EqualTo("coins"));
                Assert.That(settings.parameters[0].id, Is.EqualTo(1234));
                settings.parameters[0].defaultValue = "100";
                RemoteKeysFile.Revert(settings);
                Assert.That(settings.parameters[0].defaultValue, Is.EqualTo("20"));
                Assert.That(settings.parameters[0].live, Is.True);
            } finally {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }
        [TestCase(1, "abc")]
        [TestCase(0, "maybe")]
        [TestCase(2, "abc")]
        public void InvalidDefaultIsRejected(int type, string text) {
            Assert.Throws<FormatException>(() => RemoteValue.Create(new RemoteParameter { key = "invalid", type = (RemoteValueType)type, defaultValue = text }));
        }

        [Test]
        public void MalformedLaunchReturnsFailureWithoutOpeningGateOrChangingValues() {
            ResetLaunch();
            try {
                var coins = Integer("coins", 1);
                var lives = Integer("lives", 2);
                var changes = 0;
                coins.Changed += _ => ++changes;
                lives.Changed += _ => ++changes;
                LogAssert.Expect(LogType.Error, new Regex("applying launch values failed.*lives"));
                var result = FirebaseRemoteConfigSdk.ApplyLaunch(new[] { coins, lives }, key => key is "coins" ? "30" : "abc",
                    () => UniTask.FromResult<FirebaseRemoteConfigSdkResult>(new FirebaseRemoteConfigSdkSucceeded()), () => UniTask.CompletedTask);
                Assert.That(result, Is.TypeOf<FirebaseRemoteConfigSdkFailed>());
                Assert.That(((FirebaseRemoteConfigSdkFailed)result).Error, Is.TypeOf<FormatException>());
                Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.False);
                Assert.That(coins.Value, Is.EqualTo(20));
                Assert.That(lives.Value, Is.EqualTo(20));
                Assert.That(changes, Is.Zero);
            } finally {
                ResetLaunch();
            }
        }

        [Test]
        public void FailedLaunchCanRetryWithValidValuesAndOpenGate() {
            ResetLaunch();
            try {
                var value = Integer("coins", 1);
                LogAssert.Expect(LogType.Error, new Regex("applying launch values failed"));
                var result = (FirebaseRemoteConfigSdkFailed)FirebaseRemoteConfigSdk.ApplyLaunch(new[] { value }, _ => "abc",
                    () => UniTask.FromResult(FirebaseRemoteConfigSdk.ApplyLaunch(new[] { value }, _ => "30", null, null)), null);
                Assert.That(result.RetryAsync().GetAwaiter().GetResult(), Is.TypeOf<FirebaseRemoteConfigSdkSucceeded>());
                Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.True);
                Assert.That(value.Value, Is.EqualTo(30));
            } finally {
                ResetLaunch();
            }
        }

        [Test]
        public void ExplicitContinueUsesDefaultForMalformedRemoteValue() {
            ResetLaunch();
            try {
                var value = Integer("coins", 1);
                LogAssert.Expect(LogType.Error, new Regex("applying launch values failed"));
                var result = (FirebaseRemoteConfigSdkFailed)FirebaseRemoteConfigSdk.ApplyLaunch(new[] { value }, _ => "abc", null,
                    () => {
                        LogAssert.Expect(LogType.Warning, new Regex("Continue uses the in-app default for coins"));
                        var continued = FirebaseRemoteConfigSdk.ApplyLaunch(new[] { value }, _ => "abc", null, null, useDefaults: true);
                        Assert.That(continued, Is.TypeOf<FirebaseRemoteConfigSdkSucceeded>());
                        return UniTask.CompletedTask;
                    });
                Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.False);
                result.ContinueAsync().GetAwaiter().GetResult();
                Assert.That(FirebaseRemoteConfigSdk.IsReady, Is.True);
                Assert.That(value.Value, Is.EqualTo(20));
            } finally {
                ResetLaunch();
            }
        }

        [Test]
        public void MalformedLiveBatchRetainsPreviousValuesWithoutEvents() {
            var coins = Integer("coins", 1);
            var lives = Integer("lives", 2);
            coins.Set("30");
            lives.Set("40");
            var changes = 0;
            coins.Changed += _ => ++changes;
            lives.Changed += _ => ++changes;
            Assert.Throws<FormatException>(() => RemoteValues.Apply(new[] { coins, lives }, key => key is "coins" ? "50" : "abc"));
            Assert.That(coins.Value, Is.EqualTo(30));
            Assert.That(lives.Value, Is.EqualTo(40));
            Assert.That(changes, Is.Zero);
            Assert.Throws<FormatException>(() => coins.Set("abc"));
            Assert.That(coins.Value, Is.EqualTo(30));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PullRejectsFractionalIntBeforeChangingOrSavingAnyRow(bool conditional) {
            var settings = ScriptableObject.CreateInstance<FirebaseRemoteConfigSettings>();
            const string Path = "Assets/RemoteConfigPullRegression.asset";
            try {
                settings.parameters.Add(new RemoteParameter { id = 1, key = "coins", type = RemoteValueType.Int, defaultValue = "20" });
                settings.parameters.Add(new RemoteParameter { id = 2, key = "lives", type = RemoteValueType.Int, defaultValue = "20" });
                AssetDatabase.CreateAsset(settings, Path);
                var before = File.ReadAllBytes(Path);
                var json = JsonUtility.ToJson(settings);
                var template = Template(conditional ? "20" : "21.5", conditional);
                var rows = RemoteConfigDiff.Compare(settings, template, RemoteSyncDirection.Pull).Where(row => row.Selected).OrderByDescending(row => row.Key).ToArray();
                Assert.That(rows.Select(row => row.Key), Does.Contain("coins"));
                var error = Assert.Throws<InvalidOperationException>(() => RemoteConfigDiff.ApplyPull(settings, rows));
                Assert.That(error.Message, Does.Contain("coins"));
                Assert.That(JsonUtility.ToJson(settings), Is.EqualTo(json));
                Assert.That(EditorUtility.IsDirty(settings), Is.False);
                Assert.That(File.ReadAllBytes(Path), Is.EqualTo(before));
                Assert.That(RemoteParameterRules.Problems(settings), Is.Empty);
            } finally {
                AssetDatabase.DeleteAsset(Path);
                if (settings) UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void CompatiblePullPreservesIdentityAndCanBeUndone() {
            var settings = ScriptableObject.CreateInstance<FirebaseRemoteConfigSettings>();
            try {
                settings.parameters.Add(new RemoteParameter { id = 42, key = "coins", type = RemoteValueType.Int, defaultValue = "20", live = true });
                var rows = RemoteConfigDiff.Compare(settings, Template("21.0", false), RemoteSyncDirection.Pull);
                RemoteConfigDiff.ApplyPull(settings, rows.Where(row => row.Selected));
                Assert.That(RemoteParameterRules.Problems(settings), Is.Empty);
                var coins = settings.Parameters.Single(parameter => parameter.Key is "coins");
                Assert.That(coins.Type, Is.EqualTo(RemoteValueType.Int));
                Assert.That(coins.Id, Is.EqualTo(42));
                Assert.That(coins.Live, Is.True);
                Assert.That(coins.DefaultValue, Is.EqualTo("21.0"));
                Assert.That(settings.Parameters.Single(parameter => parameter.Key is "lives").Id, Is.GreaterThan(0));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(settings.Parameters, Has.Count.EqualTo(1));
                Assert.That(settings.Parameters[0].DefaultValue, Is.EqualTo("20"));
            } finally {
                Undo.ClearUndo(settings);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReimportAndDeletedKeysRequireExplicitApply(bool deleteKeys) {
            var settings = RemoteConfigSettingsProvider.Find();
            var created = !settings;
            const string TemporaryPath = "Assets/Resources/RiseOnRemoteConfigSettings.asset";
            var madeFolder = created && !AssetDatabase.IsValidFolder("Assets/Resources");
            if (created) {
                if (madeFolder) AssetDatabase.CreateFolder("Assets", "Resources");
                settings = ScriptableObject.CreateInstance<FirebaseRemoteConfigSettings>();
                AssetDatabase.CreateAsset(settings, TemporaryPath);
            }
            using var guard = new FileGuard(RemoteKeysFile.FilePath);
            var path = AssetDatabase.GetAssetPath(settings);
            using var settingsGuard = new FileGuard(path);
            var json = JsonUtility.ToJson(settings);
            var keys = File.Exists(RemoteKeysFile.FilePath) ? File.ReadAllBytes(RemoteKeysFile.FilePath) : null;
            try {
                settings.Parameters.Clear();
                settings.Parameters.Add(new RemoteParameter { key = "renamed_import", type = RemoteValueType.Int, defaultValue = "20" });
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
                var importedBytes = File.ReadAllBytes(path);
                if (deleteKeys && File.Exists(RemoteKeysFile.FilePath)) File.Delete(RemoteKeysFile.FilePath);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                AssetDatabase.Refresh();
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(importedBytes));
                Assert.That(settings.Parameters[0].Id, Is.Zero);
                if (deleteKeys || keys == null) Assert.That(File.Exists(RemoteKeysFile.FilePath), Is.False);
                else Assert.That(File.ReadAllBytes(RemoteKeysFile.FilePath), Is.EqualTo(keys));
                Assert.That(RemoteKeysFile.IsPending(settings), Is.True);
                Assert.Throws<BuildFailedException>(() => new RemoteKeysBuildCheck().OnPreprocessBuild(null));
                RemoteKeysFile.Sync(settings);
                Assert.That(settings.Parameters[0].Id, Is.GreaterThan(0));
                Assert.That(File.ReadAllText(RemoteKeysFile.FilePath), Does.Contain("renamed_import"));
                Assert.That(RemoteKeysFile.IsCurrent(settings), Is.True);
            } finally {
                JsonUtility.FromJsonOverwrite(json, settings);
                settingsGuard.Dispose();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                AssetDatabase.Refresh();
                if (created) AssetDatabase.DeleteAsset(madeFolder ? "Assets/Resources" : path);
            }
        }

        private static RemoteValue<int> Integer(string key, int id) {
            return (RemoteValue<int>)RemoteValue.Create(new RemoteParameter { id = id, key = key, type = RemoteValueType.Int, defaultValue = "20", live = true });
        }

        private static void ResetLaunch() {
            typeof(FirebaseRemoteConfigSdk).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }

        private static RemoteTemplate Template(string coins, bool conditional) {
            var parameter = new Dictionary<string, object> {
                ["valueType"] = "NUMBER", ["defaultValue"] = new Dictionary<string, object> { ["value"] = coins }
            };
            if (conditional) parameter["conditionalValues"] = new Dictionary<string, object> {
                ["test"] = new Dictionary<string, object> { ["value"] = "21.5" }
            };
            return new RemoteTemplate(new Dictionary<string, object> {
                ["parameters"] = new Dictionary<string, object> {
                    ["coins"] = parameter,
                    ["lives"] = new Dictionary<string, object> { ["valueType"] = "NUMBER", ["defaultValue"] = new Dictionary<string, object> { ["value"] = "30" } }
                }
            }, "etag");
        }
    }
}