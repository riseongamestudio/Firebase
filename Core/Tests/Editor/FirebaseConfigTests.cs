using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Firebase.Editor;
using UnityEditor;

namespace RiseOn.Firebase.Tests {
    public sealed class FirebaseConfigTests {
        [TestCase("123")]
        [TestCase("true")]
        [TestCase("null")]
        [TestCase("[\"review-project\"]")]
        [TestCase("\"\"")]
        public void AndroidIdentityMustBeANonemptyString(string value) {
            var text = "{\"project_info\":{\"project_id\":" + value + "},\"client\":[{\"client_info\":{\"android_client_info\":{\"package_name\":\"app.test\"}}}]}";
            Assert.Throws<FormatException>(() => FirebaseProjectFiles.ParseAndroid(new[] { "Assets/synthetic" }, text));
        }

        [TestCase("{\"project_info\":{\"project_id\":\"review-project\",\"project_id\":\"other-project\"}}")]
        [TestCase("{\"project_info\":{\"project_id\":\"review-project\"},\"client\":[]}")]
        [TestCase("{\"project_info\":{\"project_id\":\"review-project\"},\"client\":[null]}")]
        [TestCase("{\"project_info\":{\"project_id\":\"review-project\"},\"client\":[{}]} {}")]
        public void MalformedAndroidConfigCannotProduceVerifiedMetadata(string text) {
            Assert.Catch<Exception>(() => FirebaseProjectFiles.ParseAndroid(new[] { "Assets/synthetic" }, text));
        }

        [Test]
        public void AndroidConfigPreservesEveryDeclaredApplication() {
            var text = "{\"project_info\":{\"project_id\":\"review-project\"},\"client\":[" +
                "{\"client_info\":{\"android_client_info\":{\"package_name\":\"app.one\"}}}," +
                "{\"client_info\":{\"android_client_info\":{\"package_name\":\"app.two\"}}}]}";
            var file = FirebaseProjectFiles.ParseAndroid(new[] { "Assets/synthetic" }, text);
            Assert.That(file.ProjectId, Is.EqualTo("review-project"));
            Assert.That(file.AppIds, Is.EqualTo(new[] { "app.one", "app.two" }));
        }

        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("INVALID", false)]
        [TestCase("project/elsewhere", false)]
        [TestCase("review-project", true)]
        [TestCase("abcde", false)]
        [TestCase("abcdef", true)]
        [TestCase("abcde-", false)]
        [TestCase("1bcdef", false)]
        [TestCase("abcdef ", false)]
        [TestCase("a12345678901234567890123456789", true)]
        [TestCase("a123456789012345678901234567890", false)]
        public void BuildAndMessagingShareProjectValidation(string project, bool valid) {
            var file = new FirebaseConfigFile(new[] { "Assets/synthetic" }, project, new[] { "app.test" }, null);
            var absent = new FirebaseConfigFile(Array.Empty<string>(), null, null, null);
            var problems = FirebaseProjectFiles.Problems(file, absent, "app.test").ToArray();
            Assert.That(problems.Length, Is.EqualTo(valid ? 0 : 1));
            if (problems.Length > 0) Assert.That(problems[0].Fix, Is.EqualTo(FirebaseProjectFiles.ProblemFix.Open));
        }

        [TestCase("<true/>")]
        [TestCase("<integer>123</integer>")]
        [TestCase("<array><string>review-project</string></array>")]
        [TestCase("<dict><key>value</key><string>review-project</string></dict>")]
        [TestCase("<string/>")]
        public void PlistIdentityMustBeAStringRatherThanFlattenedXml(string value) {
            var text = "<plist><dict><key>PROJECT_ID</key>" + value + "<key>BUNDLE_ID</key><string>app.test</string></dict></plist>";
            Assert.Throws<FormatException>(() => FirebaseProjectFiles.ParseIOS(new[] { "Assets/synthetic" }, text));
        }

        [TestCase("<key>PROJECT_ID</key><string>review-project</string><key>PROJECT_ID</key><string>other-project</string>")]
        [TestCase("<string>PROJECT_ID</string><string>review-project</string>")]
        [TestCase("<key>PROJECT_ID</key>")]
        public void MalformedPlistDictionaryCannotProduceVerifiedMetadata(string entries) {
            Assert.Throws<FormatException>(() => FirebaseProjectFiles.ParseIOS(new[] { "Assets/synthetic" }, "<plist><dict>" + entries + "</dict></plist>"));
        }

        [Test]
        public void StandardAppleDoctypeAndUnrelatedTypedValuesAreSupported() {
            var text = "<?xml version=\"1.0\"?><!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">" +
                "<plist version=\"1.0\"><dict><key>IS_ANALYTICS_ENABLED</key><false/><key>BUNDLE_ID</key><string>app.test</string>" +
                "<key>PROJECT_ID</key><string>review-project</string></dict></plist>";
            var file = FirebaseProjectFiles.ParseIOS(new[] { "Assets/synthetic" }, text);
            Assert.That(file.ProjectId, Is.EqualTo("review-project"));
            Assert.That(file.AppIds, Is.EqualTo(new[] { "app.test" }));
        }

        [Test]
        public void ConfigSnapshotDoesNotAliasMutableDiscoveryLists() {
            var paths = new[] { "Assets/synthetic" };
            var apps = new[] { "app.test" };
            var file = new FirebaseConfigFile(paths, "review-project", apps, null);
            paths[0] = "Assets/other";
            apps[0] = "other.app";
            Assert.That(file.Path, Is.EqualTo(file.Paths.Single()).And.EqualTo("Assets/synthetic"));
            Assert.That(file.AppIds.Single(), Is.EqualTo("app.test"));
        }

        [Test]
        public void UnsupportedTargetCannotSilentlyValidateAndroid() {
            Assert.Throws<ArgumentOutOfRangeException>(() => FirebaseMessagingEditor.Problems(BuildTarget.StandaloneWindows64).ToArray());
        }
    }
}