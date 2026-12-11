using Microsoft.CodeAnalysis;

namespace Maris.AIGuardrails.Analyzers
{
    internal static class Descriptors
    {
        private const string Category = "Maris.Guardrails";

        public const int MaxFileLines = 500;

        public static readonly DiagnosticDescriptor FileTooLong = Create(
            "MARIS001",
            "File is too long",
            "File has {0} effective lines (limit {1}); split it into smaller components or ScriptableObjects");

        public static readonly DiagnosticDescriptor PublicField = Create(
            "MARIS002",
            "Public field exposed",
            "Field '{0}' is public; use [SerializeField] private or a property with a private setter");

        public static readonly DiagnosticDescriptor FrameLoopCost = Create(
            "MARIS003",
            "Allocation or lookup in frame loop",
            "{0} inside {1} allocates or searches every frame; cache the result or restructure");

        public static readonly DiagnosticDescriptor RawStringHash = Create(
            "MARIS004",
            "Raw string passed to Animator/Material in frame loop",
            "{0} receives a string inside {1}; cache the id with Animator.StringToHash or Shader.PropertyToID");

        public static readonly DiagnosticDescriptor TagComparison = Create(
            "MARIS005",
            "Tag compared with string operator",
            "Comparing 'tag' with {0} allocates a string; use CompareTag(...)");

        public static readonly DiagnosticDescriptor AsyncVoid = Create(
            "MARIS006",
            "async void method",
            "Method '{0}' is async void; return Task/UniTaskVoid or use a Coroutine");

        public static readonly DiagnosticDescriptor YieldInstructionInLoop = Create(
            "MARIS007",
            "Yield instruction allocated inside loop",
            "'new {0}' inside a loop allocates every iteration; cache it outside the loop");

        public static readonly DiagnosticDescriptor EmptyLifecycle = Create(
            "MARIS008",
            "Empty Unity lifecycle method",
            "Lifecycle method '{0}' has an empty body; remove it");

        public static readonly DiagnosticDescriptor LogCall = Create(
            "MARIS009",
            "Leftover debug log",
            "{0} call found; remove it or wrap in '#pragma warning disable MARIS009' when debugging is intended");

        private static DiagnosticDescriptor Create(string id, string title, string message)
        {
            return new DiagnosticDescriptor(
                id,
                title,
                message,
                Category,
                DiagnosticSeverity.Warning,
                isEnabledByDefault: true);
        }
    }
}
