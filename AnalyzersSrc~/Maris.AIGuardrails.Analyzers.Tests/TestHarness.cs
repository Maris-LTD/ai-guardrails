using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers.Tests
{
    internal static class TestHarness
    {
        private const string UnityStubs = @"
namespace UnityEngine
{
    public class Object
    {
        public static T FindObjectOfType<T>() where T : Object { return default(T); }
    }
    public class Component : Object
    {
        public string tag { get; set; }
        public bool CompareTag(string t) { return true; }
        public T GetComponent<T>() { return default(T); }
        public T[] GetComponentsInChildren<T>() { return null; }
    }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public class ScriptableObject : Object { }
    public class GameObject : Object
    {
        public string tag { get; set; }
        public T GetComponent<T>() { return default(T); }
    }
    public class Camera : Component { public static Camera main { get { return null; } } }
    public class Animator : Component
    {
        public void SetFloat(string n, float v) { }
        public void SetFloat(int n, float v) { }
        public void SetBool(string n, bool v) { }
        public void SetTrigger(string n) { }
        public void Play(string n) { }
        public void CrossFade(string n, float t) { }
        public static int StringToHash(string s) { return 0; }
    }
    public class Material : Object
    {
        public void SetFloat(string n, float v) { }
        public void SetFloat(int n, float v) { }
        public void SetColor(string n, int c) { }
    }
    public static class Debug
    {
        public static void Log(object o) { }
        public static void LogWarning(object o) { }
        public static void LogError(object o) { }
    }
    public class WaitForSeconds { public WaitForSeconds(float s) { } }
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float s) { } }
    public class WaitForEndOfFrame { }
    public class WaitForFixedUpdate { }
}
";

        public static async Task<ImmutableArray<Diagnostic>> RunAsync(DiagnosticAnalyzer analyzer, string source, string path = "Assets/Scripts/Test.cs")
        {
            var parse = new CSharpParseOptions(LanguageVersion.Latest);
            var trees = new[]
            {
                CSharpSyntaxTree.ParseText(UnityStubs, parse, "Stubs.cs"),
                CSharpSyntaxTree.ParseText(source, parse, path)
            };

            var references = new List<MetadataReference>
            {
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
                MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location),
                MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("netstandard").Location),
                MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Collections").Location)
            };

            var compilation = CSharpCompilation.Create(
                "TestAssembly",
                trees,
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var withAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create(analyzer));
            var all = await withAnalyzers.GetAnalyzerDiagnosticsAsync();
            return all.Where(d => d.Location.SourceTree?.FilePath == path).ToImmutableArray();
        }

        public static async Task<string[]> IdsAsync(DiagnosticAnalyzer analyzer, string source, string path = "Assets/Scripts/Test.cs")
        {
            var diagnostics = await RunAsync(analyzer, source, path);
            return diagnostics.Select(d => d.Id).ToArray();
        }
    }
}
