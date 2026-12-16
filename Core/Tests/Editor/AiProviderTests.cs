using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Firebase.Editor.Tests {
    public sealed class AiProviderTests {
        static FirebaseConfigFile File(string[] paths, string project = "valid-project", string[] apps = null, string error = null)
            => new(paths, project, apps ?? new[] { "private-app-canary" }, error);

        [TestCase(0, "config-missing")]
        [TestCase(1, "config-duplicate")]
        [TestCase(2, "config-unreadable")]
        [TestCase(3, "project-invalid")]
        [TestCase(4, "application-mismatch")]
        [TestCase(5, "project-mismatch")]
        public void OriginalValidatorOwnsPolicyAndSafeProjection(int scenario, string expected) {
            var paths = new[] { "Assets/private-path-canary" };
            var absent = File(Array.Empty<string>(), null);
            var file = scenario switch {
                0 => absent,
                1 => File(new[] { paths[0], "Assets/private-second-canary" }),
                2 => File(paths, error: "private-exception-canary"),
                3 => File(paths, "PRIVATE-PROJECT-CANARY"),
                4 => File(paths, apps: new[] { "private-other-app-canary" }),
                _ => File(paths)
            };
            var other = scenario == 5 ? File(new[] { "Assets/private-other-path-canary" }, "private-project-canary") : absent;
            var original = FirebaseProjectFiles.Problems(file, other, "private-app-canary").ToArray();
            var diagnostics = new List<SettingsIssue>();
            var annotated = FirebaseProjectFiles.Problems(file, other, "private-app-canary", diagnostics: diagnostics, target: BuildTarget.Android).ToArray();
            Assert.AreEqual(original.Length, annotated.Length);
            Assert.AreEqual(original.Length, diagnostics.Count);
            for (var i = 0; i < original.Length; i++) {
                Assert.AreEqual(original[i].Message, annotated[i].Message);
                Assert.AreEqual(original[i].Fix, annotated[i].Fix);
                CollectionAssert.AreEqual(original[i].Paths, annotated[i].Paths);
                var descriptor = SettingsIssueProjection.Describe("firebase", diagnostics[i]);
                Assert.AreEqual("firebase." + expected, descriptor.ruleId);
                Assert.AreEqual("Android", descriptor.target);
                Assert.AreEqual("build", descriptor.scope);
                Assert.IsTrue(descriptor.blocking);
                StringAssert.DoesNotContain("private-", descriptor.message + descriptor.id + descriptor.subject);
                Assert.IsEmpty(descriptor.fixes); Assert.IsNull(descriptor.edit);
            }
            Assert.AreEqual(1, SettingsIssueProjection.Merge(diagnostics.Concat(diagnostics).Select(x => SettingsIssueProjection.Describe("firebase", x))).Length);
        }

        [Test] public void ValidConfigHasNoInventedIssue() {
            var diagnostics = new List<SettingsIssue>();
            Assert.IsEmpty(FirebaseProjectFiles.Problems(File(new[] { "Assets/synthetic" }), File(Array.Empty<string>(), null), "private-app-canary", diagnostics: diagnostics).ToArray());
            Assert.IsEmpty(diagnostics);
        }

        [Test] public void TargetsDoNotBleedAndDesktopDoesNoWork() {
            Assert.AreEqual(new[] { BuildTarget.Android, BuildTarget.iOS }, FirebaseIssueProvider.Targets(BuildTarget.NoTarget));
            Assert.AreEqual(new[] { BuildTarget.iOS }, FirebaseIssueProvider.Targets(BuildTarget.iOS));
            Assert.IsEmpty(new FirebaseIssueProvider().Collect(new IssueCollectContext(BuildTarget.StandaloneWindows64)));
        }
    }
}