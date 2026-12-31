using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using RiseOn.Core.Editor;
using Unity.Android.Types;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Editor.Android {
    internal sealed class CrashlyticsAndroidBuild : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject, IPostprocessBuildWithReport {
        internal const string TaskName = "riseonUploadCrashlyticsSymbols";
        public int callbackOrder => int.MaxValue - 10;
        [InitializeOnLoadMethod]
        private static void Register() {
            CrashlyticsEditor.SymbolIssue = () => CrashlyticsSettings.Current.uploadSymbols && NeedsSymbols
                ? new IssueDescriptor("crashlytics/android-symbols", "android-symbols", IssueSeverity.Error, true, "Android", "Release symbol upload needs Debug Symbols = Debugging and ZIP output.", fixes: new[] { new IssueFix("crashlytics.symbols.fix", IssueFixKind.Mutation, "{}") }) : null;
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor { id = "crashlytics.symbols.fix", kind = ActionKind.Mutation, requiresRequestId = true, description = "Set Unity Android Debugging symbols and ZIP output", sideEffects = "Updates this project's Android symbol build settings" },
                _ => EditorApplication.isPlayingOrWillChangePlaymode ? "Change symbol settings outside Play mode." : null,
                _ => { IssueService.RequireMutation(); FixSymbols(); return new ActionResult { status = "applied", changed = true }; });
        }
        internal static bool NeedsSymbols => UserBuildSettings.DebugSymbols.level != DebugSymbolLevel.Full || (UserBuildSettings.DebugSymbols.format & DebugSymbolFormat.Zip) == 0;
        internal static void FixSymbols() {
            UserBuildSettings.DebugSymbols.level = DebugSymbolLevel.Full;
            UserBuildSettings.DebugSymbols.format |= DebugSymbolFormat.Zip;
        }
        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform is not BuildTarget.Android || (report.summary.options & BuildOptions.Development) != 0 || !CrashlyticsSettings.Current.uploadSymbols) return;
            if (NeedsSymbols) throw new BuildFailedException("Crashlytics release symbols need Debug Symbols = Debugging and ZIP output. Click Fix beside the Android symbols issue in Project Settings > RiseOn > Firebase > Crashlytics, or run crashlytics.symbols.fix through Core actions.");
        }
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
            var upload = CrashlyticsSettings.Current.uploadSymbols && CrashlyticsBuildCheck.ReleaseBuild;
            var text = File.ReadAllText(source).Replace("@APP_ID@", app)
                .Replace("@UPLOAD_ENABLED@", upload ? "true" : "false");
            File.WriteAllText(script, text);
            var gradle = Path.Combine(path, "build.gradle");
            const string apply = "apply from: rootProject.file('riseon-crashlytics.gradle')";
            if (!File.ReadAllText(gradle).Contains(apply)) File.AppendAllText(gradle, "\n" + apply + "\n");
            var receipt = Path.Combine(root, "riseon-crashlytics-upload.txt");
            File.WriteAllText(receipt, upload ? "Android upload is wired; Gradle has not run it yet. Retry: gradlew :unityLibrary:" + TaskName : "Skipped: automatic symbols upload is disabled or this is a development build.");
            CrashlyticsUploadState.instance.Track(receipt, "Waiting for Android symbol upload.");
            Debug.Log("Crashlytics: native collection defaults off. Release symbol task wired: gradlew :unityLibrary:" + TaskName);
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
            var result = CrashlyticsUploadState.instance.Result;
            if (result.StartsWith("Uploaded", StringComparison.Ordinal)) Debug.Log("Crashlytics symbols: " + result);
            else Debug.LogWarning("Crashlytics symbols: " + result);
        }
    }
}