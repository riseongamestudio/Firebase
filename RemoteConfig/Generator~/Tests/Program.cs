using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using RiseOn.Firebase.RemoteConfig.Generator;

internal static class Program {
    private static int Main() {
        try {
            var cases = 0;
            foreach (var key in new[] { "coins", "class", "RemoteValue", "Equals" }) {
                var compilation = CSharpCompilation.Create("RiseOn.Firebase.RemoteConfig",
                    new[] { CSharpSyntaxTree.ParseText("namespace RiseOn.Firebase.RemoteConfig { internal static class RemoteValues { internal static RemoteValue<T> Get<T>(int id) => null; } public sealed class RemoteValue<T> { } public static partial class RemoteKeys { } }") },
                    ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)),
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
                GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new RiseOnRemoteConfigGenerator() }, new[] { new Input("42\t" + key + "\tint\tA & B < C") });
                driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var updated, out var diagnostics);
                var errors = updated.GetDiagnostics().Concat(diagnostics).Where(d => d.Severity is DiagnosticSeverity.Error).ToArray();
                if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors.Select(e => e.ToString())));
                var text = driver.GetRunResult().GeneratedTrees.Single().ToString();
                if (!text.Contains("namespace RiseOn.Firebase.RemoteConfig") || !text.Contains("= 42") || !text.Contains("A &amp; B &lt; C") || text.Contains("RiseOn.Firebase.RemoteConfig")) throw new InvalidOperationException("Generated API identity changed.");
                ++cases;
            }
            foreach (var line in new[] { "0\tbad\tint\tx", "1\tbad-key\tint\tx", "1\tkey\tdouble\tx", "malformed" }) {
                GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new RiseOnRemoteConfigGenerator() }, new[] { new Input(line) });
                var result = driver.RunGenerators(CSharpCompilation.Create("RiseOn.Firebase.RemoteConfig")).GetRunResult();
                if (!result.Diagnostics.Any(d => d.Id is "RISEONRC001")) throw new InvalidOperationException("Malformed input accepted.");
                ++cases;
            }
            var other = CSharpGeneratorDriver.Create(new[] { new RiseOnRemoteConfigGenerator() }).RunGenerators(CSharpCompilation.Create("Game")).GetRunResult();
            if (other.GeneratedTrees.Length is not 0) throw new InvalidOperationException("Generator ran outside its pack.");
            Console.WriteLine($"PASS {cases + 1}/9 generator checks");
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private sealed class Input : AdditionalText {
        private readonly string text;
        internal Input(string text) { this.text = text; }
        public override string Path => "Keys.RiseOnRemoteConfigGenerator.additionalfile";
        public override SourceText GetText(System.Threading.CancellationToken cancellationToken = default) => SourceText.From(text);
    }
}