using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace Maris.AIGuardrails.Analyzers.Tests
{
    public class RuleTests
    {
        private static string Wrap(string body, string usings = "")
        {
            return usings + "using UnityEngine;\nclass Sample : MonoBehaviour\n{\n" + body + "\n}\n";
        }

        [Fact]
        public async Task Maris001_FlagsFileOver500EffectiveLines()
        {
            var builder = new StringBuilder("using System;\nusing System.Linq;\n\nclass Big\n{\n");
            for (var i = 0; i < 499; i++)
            {
                builder.Append("    int f").Append(i).Append(";\n\n");
            }
            builder.Append("}\n");
            var ids = await TestHarness.IdsAsync(new FileLengthAnalyzer(), builder.ToString());
            Assert.Equal(new[] { "MARIS001" }, ids);
        }

        [Fact]
        public async Task Maris001_IgnoresBlankLinesAndUsings()
        {
            var builder = new StringBuilder();
            for (var i = 0; i < 400; i++)
            {
                builder.Append("using System;\n");
            }
            builder.Append("class Small\n{\n");
            for (var i = 0; i < 497; i++)
            {
                builder.Append("    int f").Append(i).Append(";\n\n\n");
            }
            builder.Append("}\n");
            Assert.Empty(await TestHarness.IdsAsync(new FileLengthAnalyzer(), builder.ToString()));
        }

        [Fact]
        public async Task Maris001_SkipsGeneratedFiles()
        {
            var builder = new StringBuilder("class Big\n{\n");
            for (var i = 0; i < 600; i++)
            {
                builder.Append("    int f").Append(i).Append(";\n");
            }
            builder.Append("}\n");
            Assert.Empty(await TestHarness.IdsAsync(new FileLengthAnalyzer(), builder.ToString(), "Foo.g.cs"));
        }

        [Fact]
        public async Task Maris002_FlagsPublicFieldInClassOnly()
        {
            var source = @"
class A : UnityEngine.MonoBehaviour
{
    public int bad;
    public const int Ok1 = 1;
    public static readonly int Ok2 = 1;
    private int ok3;
    public int Ok4 { get; private set; }
}
struct S { public int ok; }
class Poco { public int ok; }
class Data : UnityEngine.ScriptableObject { public int ok; }
class Derived : A { public int bad2; }
";
            var ids = await TestHarness.IdsAsync(new PublicFieldAnalyzer(), source);
            Assert.Equal(new[] { "MARIS002", "MARIS002" }, ids);
        }

        [Fact]
        public async Task Maris003_FlagsHeavyCallsInFrameLoops()
        {
            var body = @"
void Update()
{
    var a = GetComponent<Camera>();
    var b = GetComponentsInChildren<Camera>();
    var c = Object.FindObjectOfType<Camera>();
    var d = Camera.main;
    var e = new[] { 1 }.Where(x => x > 0);
    var f = ""a"" + a.name;
    var g = from x in new[] { 1 } select x;
}
void LateUpdate() { var a = GetComponent<Camera>(); }
void FixedUpdate() { var a = GetComponent<Camera>(); }
";
            var source = Wrap(body, "using System.Linq;\n").Replace("a.name", "tag");
            var ids = await TestHarness.IdsAsync(new FrameLoopCostAnalyzer(), source);
            Assert.Equal(9, ids.Length);
            Assert.All(ids, id => Assert.Equal("MARIS003", id));
        }

        [Fact]
        public async Task Maris003_IgnoresOtherMethodsAndConstants()
        {
            var body = @"
void Awake()
{
    var a = GetComponent<Camera>();
    var b = Camera.main;
    var c = new[] { 1 }.Where(x => x > 0);
    var d = ""a"" + tag;
}
void Update()
{
    const string k = ""a"" + ""b"";
    var n = 1 + 2;
}
";
            var source = Wrap(body, "using System.Linq;\n");
            Assert.Empty(await TestHarness.IdsAsync(new FrameLoopCostAnalyzer(), source));
        }

        [Fact]
        public async Task Maris003_ChainedConcatReportsOnce()
        {
            var body = "void Update() { var s = \"a\" + tag + \"b\" + tag; }";
            var ids = await TestHarness.IdsAsync(new FrameLoopCostAnalyzer(), Wrap(body));
            Assert.Single(ids);
        }

        [Fact]
        public async Task Maris004_FlagsStringArgsInFrameLoops()
        {
            var body = @"
Animator animator; Material material;
void Update()
{
    animator.SetFloat(""Speed"", 1f);
    animator.SetBool(""On"", true);
    animator.SetTrigger(""Go"");
    animator.Play(""Idle"");
    animator.CrossFade(""Idle"", 0.1f);
    material.SetFloat(""_A"", 1f);
    material.SetColor(""_C"", 1);
    animator.SetFloat(Animator.StringToHash(""x""), 1f);
    animator.SetFloat(5, 1f);
    material.SetFloat(5, 1f);
}
void Start() { animator.SetFloat(""Speed"", 1f); }
";
            var ids = await TestHarness.IdsAsync(new RawStringHashAnalyzer(), Wrap(body));
            Assert.Equal(7, ids.Length);
            Assert.All(ids, id => Assert.Equal("MARIS004", id));
        }

        [Fact]
        public async Task Maris005_FlagsTagStringComparison()
        {
            var body = @"
GameObject go;
bool A() { return go.tag == ""Player""; }
bool B() { return ""Player"" != tag; }
bool C(Component c) { return c.tag == ""x""; }
bool D() { return go.CompareTag(""Player""); }
bool E(string s) { return s == ""x""; }
";
            var ids = await TestHarness.IdsAsync(new TagComparisonAnalyzer(), Wrap(body));
            Assert.Equal(3, ids.Length);
            Assert.All(ids, id => Assert.Equal("MARIS005", id));
        }

        [Fact]
        public async Task Maris006_FlagsAsyncVoidOnly()
        {
            var source = @"
using System.Threading.Tasks;
class A
{
    async void Bad() { await Task.Yield(); }
    async Task Ok() { await Task.Yield(); }
    void Plain() { }
    void Host() { async void Local() { await Task.Yield(); } }
}
";
            var ids = await TestHarness.IdsAsync(new AsyncVoidAnalyzer(), source);
            Assert.Equal(2, ids.Length);
            Assert.All(ids, id => Assert.Equal("MARIS006", id));
        }

        [Fact]
        public async Task Maris007_FlagsYieldAllocationInsideLoops()
        {
            var body = @"
System.Collections.IEnumerator Run()
{
    var cached = new WaitForSeconds(1f);
    while (true) { yield return new WaitForSeconds(1f); }
    for (var i = 0; i < 3; i++) { yield return new WaitForSecondsRealtime(1f); }
    foreach (var x in new[] { 1 }) { yield return new WaitForEndOfFrame(); }
    do { yield return new WaitForFixedUpdate(); } while (false);
    yield return new WaitForSeconds(1f);
}
";
            var ids = await TestHarness.IdsAsync(new YieldInstructionAnalyzer(), Wrap(body));
            Assert.Equal(4, ids.Length);
            Assert.All(ids, id => Assert.Equal("MARIS007", id));
        }

        [Fact]
        public async Task Maris008_FlagsEmptyLifecycleMethods()
        {
            var body = @"
void Awake() { }
void Start() { }
void Update() { }
void FixedUpdate() { }
void LateUpdate() { }
void OnEnable() { }
void OnDisable() { }
void OnDestroy() { }
void NotLifecycle() { }
void Filled() { }
void Start(int x) { }
";
            var ids = await TestHarness.IdsAsync(new EmptyLifecycleAnalyzer(), Wrap(body));
            Assert.Equal(8, ids.Length);
            Assert.All(ids, id => Assert.Equal("MARIS008", id));
        }

        [Fact]
        public async Task Maris008_IgnoresNonEmptyAndVirtual()
        {
            var body = @"
void Awake() { var x = 1; }
protected virtual void OnEnable() { }
void Update() { }
";
            var ids = await TestHarness.IdsAsync(new EmptyLifecycleAnalyzer(), Wrap(body));
            Assert.Single(ids);
        }

        [Fact]
        public async Task Maris009_FlagsDebugLogCalls()
        {
            var body = @"void M() { Debug.Log(1); Debug.LogWarning(1); Debug.LogError(1); }";
            var ids = await TestHarness.IdsAsync(new LogCallAnalyzer(), Wrap(body));
            Assert.Equal(3, ids.Length);
            Assert.All(ids, id => Assert.Equal("MARIS009", id));
        }

        [Fact]
        public async Task Maris009_IgnoresUnrelatedLogMethods()
        {
            var source = "class Logger { public static void Log(string s) { } }\nclass A { void M() { Logger.Log(\"x\"); } }";
            Assert.Empty(await TestHarness.IdsAsync(new LogCallAnalyzer(), source));
        }

        [Theory]
        [InlineData("Packages/com.vendor.pkg/Runtime/A.cs")]
        [InlineData("Library/PackageCache/com.vendor.pkg@1.0/A.cs")]
        [InlineData("Assets/Plugins/Firebase/A.cs")]
        [InlineData("Assets/ThirdParty/Lib/A.cs")]
        [InlineData("Assets/_Game/Settings/A.cs")]
        [InlineData("Assets/Editor/A.cs")]
        [InlineData("C:/Other/LocalPackage/Runtime/A.cs")]
        [InlineData("Test.cs")]
        public async Task PathsOutsideAnalyzedRootsAreSkipped(string path)
        {
            var source = "class A : UnityEngine.MonoBehaviour { public int bad; void M() { UnityEngine.Debug.Log(1); } }";
            Assert.Empty(await TestHarness.IdsAsync(new PublicFieldAnalyzer(), source, path));
            Assert.Empty(await TestHarness.IdsAsync(new LogCallAnalyzer(), source, path));
        }

        [Theory]
        [InlineData("Assets/Scripts/A.cs")]
        [InlineData("Assets/Scripts/Deep/Nested/A.cs")]
        [InlineData("Assets/_Game/Scripts/Meta/A.cs")]
        [InlineData("Assets/Modules/Core/A.cs")]
        [InlineData("Assets\\Modules\\Core\\A.cs")]
        [InlineData("C:/Users/x/candyjam/Assets/_Game/Scripts/A.cs")]
        public async Task AnalyzedRootsAreChecked(string path)
        {
            var ids = await TestHarness.IdsAsync(new PublicFieldAnalyzer(), "class A : UnityEngine.MonoBehaviour { public int bad; }", path);
            Assert.Single(ids);
        }
    }
}
