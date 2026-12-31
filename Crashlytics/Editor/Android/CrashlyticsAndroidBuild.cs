using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using Unity.Android.Types;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Editor.Android {
    internal sealed class CrashlyticsAndroidSymbols : IPreprocessBuildWithReport {
        private const string RestoreKey = "RiseOn.Crashlytics.AndroidSymbols.Restore";
        private const string LevelKey = "RiseOn.Crashlytics.AndroidSymbols.Level";
        private const string FormatKey = "RiseOn.Crashlytics.AndroidSymbols.Format";
        public int callbackOrder => int.MinValue;

        [InitializeOnLoadMethod]
        private static void Register() {
            EditorApplication.quitting -= RestoreSymbols;
            EditorApplication.quitting += RestoreSymbols;
            if (SessionState.GetBool(RestoreKey, false)) ScheduleRestore();
        }
        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform is not BuildTarget.Android || (report.summary.options & BuildOptions.Development) != 0 || !CrashlyticsSettings.Current.uploadAndroidSymbols) return;
            SessionState.SetInt(LevelKey, (int)UserBuildSettings.DebugSymbols.level);
            SessionState.SetInt(FormatKey, (int)UserBuildSettings.DebugSymbols.format);
            SessionState.SetBool(RestoreKey, true);
            ScheduleRestore();
            UserBuildSettings.DebugSymbols.level = DebugSymbolLevel.Full;
            UserBuildSettings.DebugSymbols.format |= DebugSymbolFormat.Zip;
        }
        private static void ScheduleRestore() {
            EditorApplication.delayCall -= RestoreAfterBuild;
            EditorApplication.delayCall += RestoreAfterBuild;
        }
        private static void RestoreAfterBuild() {
            // Failed builds skip OnPostprocessBuild; delayCall runs once the synchronous build unwinds.
            if (BuildPipeline.isBuildingPlayer) { ScheduleRestore(); return; }
            RestoreSymbols();
        }
        internal static void RestoreSymbols() {
            if (!SessionState.GetBool(RestoreKey, false)) return;
            UserBuildSettings.DebugSymbols.level = (DebugSymbolLevel)SessionState.GetInt(LevelKey, 0);
            UserBuildSettings.DebugSymbols.format = (DebugSymbolFormat)SessionState.GetInt(FormatKey, 0);
            SessionState.EraseBool(RestoreKey);
            SessionState.EraseInt(LevelKey);
            SessionState.EraseInt(FormatKey);
            EditorApplication.delayCall -= RestoreAfterBuild;
        }
    }
    internal sealed class CrashlyticsAndroidBuild : IPostGenerateGradleAndroidProject, IPostprocessBuildWithReport {
        internal const string TaskName = "riseonUploadCrashlyticsSymbols";
        public int callbackOrder => int.MaxValue - 10;
        public void OnPostGenerateGradleAndroidProject(string path) {
            var root = Directory.GetParent(path).FullName;
            var manifest = Path.Combine(root, "launcher/src/main/AndroidManifest.xml");
            SetCollectionOff(manifest);
            var script = Path.Combine(root, "riseon-crashlytics.gradle");
            var source = Path.Combine(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(CrashlyticsAndroidBuild).Assembly).resolvedPath, "Editor/Android~/symbols.gradle");
            var file = Firebase.Editor.FirebaseProjectFiles.Android;
            var json = JObject.Parse(File.ReadAllText(file.Path));
            var package = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var app = (string)((JArray)json["client"]).Single(client => (string)client["client_info"]?["android_client_info"]?["package_name"] == package)["client_info"]?["mobilesdk_app_id"];
            if (!Regex.IsMatch(app ?? "", @"\A1:\d+:android:[a-fA-F0-9]+\z")) throw new BuildFailedException("Crashlytics needs a valid Android mobilesdk_app_id in google-services.json for this application identifier.");
            var upload = CrashlyticsSettings.Current.uploadAndroidSymbols && CrashlyticsBuildCheck.ReleaseBuild;
            var text = File.ReadAllText(source).Replace("@APP_ID@", app)
                .Replace("@UPLOAD_ENABLED@", upload ? "true" : "false");
            File.WriteAllText(script, text);
            var gradle = Path.Combine(path, "build.gradle");
            const string apply = "apply from: rootProject.file('riseon-crashlytics.gradle')";
            if (!File.ReadAllText(gradle).Contains(apply)) File.AppendAllText(gradle, "\n" + apply + "\n");
            var receipt = Path.Combine(root, "riseon-crashlytics-upload.txt");
            File.WriteAllText(receipt, upload ? "Android upload is wired; Gradle has not run it yet. Retry: gradlew :unityLibrary:" + TaskName : "Skipped: automatic symbols upload is disabled or this is a development build.");
            var java = Path.Combine(AndroidExternalToolsSettings.jdkRootPath, "bin", Application.platform is RuntimePlatform.WindowsEditor ? "java.exe" : "java");
            var launcher = Directory.GetFiles(Path.Combine(AndroidExternalToolsSettings.Gradle.path, "lib"), "gradle-launcher-*.jar").Single();
            var args = "-classpath " + CrashlyticsUploadState.Quote(launcher) + " org.gradle.launcher.GradleMain -p " + CrashlyticsUploadState.Quote(root) + " :unityLibrary:" + TaskName + " --console=plain";
            CrashlyticsUploadState.instance.Track(receipt, "Android", PlayerSettings.bundleVersion + " (" + PlayerSettings.Android.bundleVersionCode + ")", "Waiting for upload", java, args, root, Path.Combine(root, "riseon-crashlytics-upload.log"));
            if (upload) Debug.Log("Crashlytics: native collection defaults off. Release symbol task wired: gradlew :unityLibrary:" + TaskName);
        }
        internal static void SetCollectionOff(string path) {
            var document = XDocument.Load(path);
            XNamespace android = "http://schemas.android.com/apk/res/android";
            XNamespace tools = "http://schemas.android.com/tools";
            var application = document.Root.Element("application") ?? throw new BuildFailedException("Android launcher manifest has no application element.");
            const string key = "firebase_crashlytics_collection_enabled";
            var matches = application.Elements("meta-data").Where(node => (string)node.Attribute(android + "name") == key).ToArray();
            foreach (var duplicate in matches.Skip(1)) duplicate.Remove();
            var entry = matches.FirstOrDefault();
            if (entry == null) { entry = new XElement("meta-data", new XAttribute(android + "name", key)); application.Add(entry); }
            document.Root.SetAttributeValue(XNamespace.Xmlns + "tools", tools.NamespaceName);
            entry.SetAttributeValue(android + "value", "false");
            entry.SetAttributeValue(tools + "replace", "android:value");
            document.Save(path);
        }
        public void OnPostprocessBuild(BuildReport report) {
            if (report.summary.platform is not BuildTarget.Android) return;
            CrashlyticsAndroidSymbols.RestoreSymbols();
            if ((report.summary.options & BuildOptions.Development) != 0) return;
            var result = CrashlyticsUploadState.instance.Status;
            if (result.Failed) Debug.LogWarning("Crashlytics symbols: " + result.Title + ". " + result.Reason + " Log: " + result.LogPath);
            else Debug.Log("Crashlytics symbols: " + result.Title);
        }
    }
}