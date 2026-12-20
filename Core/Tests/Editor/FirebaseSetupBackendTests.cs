using System;
using System.IO;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Core.TestSupport;
using RiseOn.Firebase.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Firebase.Tests {
    [Category("UnityRequired")]
    public sealed class FirebaseSetupBackendTests {
        [Test]
        public void OfflineValidationUsesProjectSettingsOnly() {
            const string path = FirebaseSetupBackend.SettingsPath;
            var backend = new FirebaseSetupBackend();
            if (File.Exists(path) || File.Exists(path + ".meta") || Directory.Exists(path) ||
                AssetDatabase.FindAssets("t:FirebaseSettings", new[] { "Assets" }).Length > 0)
                Assert.Ignore("This test requires a project without Firebase settings.");

            using var guard = new FileGuard(path);
            Assert.Throws<InvalidOperationException>(() => backend.Apply(FirebaseSetupAction.Create));
            Assert.That(File.Exists(path), Is.False);
            var plan = IssueService.Preview(FirebaseSetupAction.Create, "{}");
            var result = IssueService.Apply(plan.actionId, JsonUtility.ToJson(plan), plan.revision, Guid.NewGuid().ToString("N"));
            Assert.That(result.status, Is.EqualTo("applied"), result.message);
            Assert.That(AssetDatabase.LoadMainAssetAtPath(path), Is.Not.Null);
            Assert.That(backend.Preview(FirebaseSetupAction.Validate), Is.Empty);
            Assert.That(backend.Preview(FirebaseSetupAction.Create), Is.Empty);
        }
    }
}