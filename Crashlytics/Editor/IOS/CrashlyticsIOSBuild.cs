using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace RiseOn.Firebase.Crashlytics.Editor.IOS {
    internal static class CrashlyticsIOSBuild {
        private const string VendorBegin = "# RiseOn vendor script begin\n";
        private const string VendorEnd = "\n# RiseOn vendor script end";
        private const string Receipt = "$(PROJECT_DIR)/riseon-crashlytics-upload-$(TARGET_NAME).txt";
        [PostProcessBuild(int.MaxValue - 10)]
        internal static void OnBuild(BuildTarget target, string path) {
            if (target is not BuildTarget.iOS) return;
            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("FirebaseCrashlyticsCollectionEnabled", false);
            plist.WriteToFile(plistPath);
            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            foreach (var targetGuid in new[] { project.GetUnityMainTargetGuid(), project.GetUnityFrameworkTargetGuid() }) {
                project.SetBuildProperty(targetGuid, "DEBUG_INFORMATION_FORMAT", "dwarf-with-dsym");
                foreach (var config in project.BuildConfigNames()) {
                    var id = project.BuildConfigByName(targetGuid, config);
                    var projectConfig = project.BuildConfigByName(project.ProjectGuid(), config);
                    var debugDylib = Enabled(project, id, projectConfig, "ENABLE_DEBUG_DYLIB");
                    var sandbox = Enabled(project, id, projectConfig, "ENABLE_USER_SCRIPT_SANDBOXING");
                    project.SetBuildPropertyForConfig(id, "RISEON_CRASHLYTICS_DYLIB_INPUT", debugDylib && sandbox
                        ? "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Resources/DWARF/${PRODUCT_NAME}.debug.dylib"
                        : "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Info.plist");
                }
            }
            var count = 0;
            var enabled = CrashlyticsSettings.Current.uploadSymbols && CrashlyticsBuildCheck.ReleaseBuild;
            var text = Regex.Replace(project.WriteToString(), @"(?m)^\t\t[0-9A-Fa-f]{24}[^\r\n]* = \{\r?\n[\s\S]*?^\t\t\};", match => {
                var block = match.Value;
                if (!block.Contains("isa = PBXShellScriptBuildPhase;") || !block.Contains("Crashlytics Run Script")) return block;
                count++;
                var scriptMatch = Regex.Match(block, "shellScript = (\"(?:\\\\.|[^\"\\\\])*\");");
                if (!scriptMatch.Success) throw new BuildFailedException("Crashlytics: could not read Google's Xcode upload phase.");
                var body = JsonConvert.DeserializeObject<string>(scriptMatch.Groups[1].Value);
                if (body.Contains(VendorBegin)) {
                    var start = body.IndexOf(VendorBegin, StringComparison.Ordinal) + VendorBegin.Length;
                    var end = body.IndexOf(VendorEnd, start, StringComparison.Ordinal);
                    if (end < start) throw new BuildFailedException("Crashlytics: the existing symbol phase is incomplete. Export to a fresh folder.");
                    body = body.Substring(start, end - start);
                }
                // Google's run backgrounds upload and discards its errors. Keep its path selection, but wait for its uploader.
                body = Regex.Replace(body, "\"\\$([A-Z_]*RUN_PATH)\" -gsp \"\\$\\{PROJECT_DIR\\}/GoogleService-Info.plist\"", "riseon_upload \"$$$1\"");
                var wrapped = "# RiseOn upload status\n"
                    + "receipt=\"$PROJECT_DIR/riseon-crashlytics-upload-$TARGET_NAME.txt\"\n"
                    + (!enabled ? "echo \"Skipped: release symbol upload is disabled for $TARGET_NAME.\" > \"$receipt\"\nexit 0\n" : "case \"$CONFIGURATION\" in *Debug*) echo \"Skipped: Debug configuration.\" > \"$receipt\"; exit 0 ;; esac\n")
                    + "riseon_upload() {\n uploader=\"$(dirname \"$1\")/upload-symbols\"\n"
                    + " printf 'Retry: \"%s\" -gsp \"%s\" -p ios \"%s\"\\n' \"$uploader\" \"$PROJECT_DIR/GoogleService-Info.plist\" \"$DWARF_DSYM_FOLDER_PATH/$DWARF_DSYM_FILE_NAME\" > \"$receipt\"\n"
                    + " output=$(\"$uploader\" -gsp \"$PROJECT_DIR/GoogleService-Info.plist\" -p ios \"$DWARF_DSYM_FOLDER_PATH/$DWARF_DSYM_FILE_NAME\" 2>&1)\n code=$?\n printf '%s\\n' \"$output\" | sed 's/error:/warning:/g'\n return \"$code\"\n}\n"
                    + "(\n" + VendorBegin + body + VendorEnd + "\n)\nstatus=$?\n"
                    + "if [ \"$status\" -ne 0 ]; then\n"
                    + "retry=$(cat \"$receipt\" 2>/dev/null)\ncase \"$retry\" in Retry:*) ;; *) retry=\"Retry: upload-symbols -gsp \\\"$PROJECT_DIR/GoogleService-Info.plist\\\" -p ios \\\"$DWARF_DSYM_FOLDER_PATH/$DWARF_DSYM_FILE_NAME\\\" (find it beside Google's Crashlytics/run).\" ;; esac\n"
                    + "echo \"warning: Crashlytics symbol upload incomplete (exit $status). $retry\"\n"
                    + "printf 'Upload incomplete for %s (exit %s).\\n%s\\n' \"$TARGET_NAME\" \"$status\" \"$retry\" > \"$receipt\"\n"
                    + "else\necho \"Uploaded $TARGET_NAME dSYMs: Google's uploader exited successfully. Check symbol processing in the Crashlytics console.\" > \"$receipt\"\nfi\nexit 0\n";
                block = block.Replace(scriptMatch.Value, "shellScript = " + JsonConvert.SerializeObject(wrapped) + ";");
                if (!block.Contains("$(RISEON_CRASHLYTICS_DYLIB_INPUT)"))
                    block = Regex.Replace(block, @"inputPaths = \(\s*", "$0\"$(RISEON_CRASHLYTICS_DYLIB_INPUT)\",\n\t\t\t\t");
                if (!block.Contains("$(PROJECT_DIR)/GoogleService-Info.plist"))
                    block = Regex.Replace(block, @"inputPaths = \(\s*", "$0\"$(PROJECT_DIR)/GoogleService-Info.plist\",\n\t\t\t\t");
                if (!block.Contains(Receipt)) {
                    var output = "\"" + Receipt + "\",\n\t\t\t\t";
                    if (block.Contains("outputPaths = (")) block = Regex.Replace(block, @"outputPaths = \(\s*", "$0" + output);
                    else block = block.Replace("shellPath =", "outputPaths = (" + output + ");\n\t\t\tshellPath =");
                }
                if (!block.Contains("alwaysOutOfDate =")) block = block.Replace("isa = PBXShellScriptBuildPhase;", "isa = PBXShellScriptBuildPhase;\n\t\t\talwaysOutOfDate = 1;");
                return block;
            });
            if (count != 2) throw new BuildFailedException("Crashlytics: expected Google's app and UnityFramework upload phases, found " + count + ". Reimport com.google.firebase.crashlytics and export again.");
            File.WriteAllText(projectPath, text);
            foreach (var name in new[] { "Unity-iPhone", "UnityFramework" })
                File.WriteAllText(Path.Combine(path, "riseon-crashlytics-upload-" + name + ".txt"), "Exported " + name + "; waiting for Xcode to build and upload its release dSYMs.");
            CrashlyticsUploadState.instance.Track(Path.Combine(path, "riseon-crashlytics-upload-*.txt"), "Waiting for the Xcode release build.");
            Debug.Log("Crashlytics: completed " + count + " existing Xcode upload phases; native collection defaults off; dSYMs upload during the Xcode release build.");

            static bool Enabled(PBXProject project, string targetConfig, string projectConfig, string key) {
                var value = project.GetBuildPropertyForConfig(targetConfig, key);
                if (value is "YES") return true;
                if (value is "NO") return false;
                return project.GetBuildPropertyForConfig(projectConfig, key) is "YES";
            }
        }
    }
}