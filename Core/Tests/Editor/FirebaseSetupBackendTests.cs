using NUnit.Framework;
using RiseOn.Core.TestSupport;
using RiseOn.Firebase.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Firebase.Tests {
    [Category("UnityRequired")]
    public sealed class FirebaseSetupBackendTests {
        const string SettingsPath = "Assets/RiseOn/Firebase/Resources/RiseOnFirebaseSettings.asset";

        [Test]
        public void OfflineValidationUsesProjectSettingsOnly() {
            using var guard = new FileGuard(SettingsPath);
            var settings = AssetDatabase.LoadAssetAtPath<FirebaseSettings>(SettingsPath);
            if (!settings) {
                settings = ScriptableObject.CreateInstance<FirebaseSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
                AssetDatabase.SaveAssetIfDirty(settings);
            }

            Assert.DoesNotThrow(() => new FirebaseSetupBackend().Preview(FirebaseSetupAction.Validate));
        }
    }
}