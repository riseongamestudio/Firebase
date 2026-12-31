using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace RiseOn.Firebase.Crashlytics.Editor.IOS {
    internal static class CrashlyticsIOSBuild {
        [PostProcessBuild(int.MaxValue - 10)]
        internal static void OnBuild(BuildTarget target, string path) {
            if (target is not BuildTarget.iOS) return;
            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("FirebaseCrashlyticsCollectionEnabled", false);
            plist.WriteToFile(plistPath);
        }
    }
}