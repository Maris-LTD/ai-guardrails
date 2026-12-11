using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class RawStringHashAnalyzer : DiagnosticAnalyzer
    {
        private static readonly HashSet<string> AnimatorMethods = new HashSet<string>
        {
            "SetFloat", "SetBool", "SetInteger", "SetTrigger", "Play", "CrossFade"
        };

        private static readonly HashSet<string> MaterialMethods = new HashSet<string>
        {
            "SetFloat", "SetInt", "SetColor", "SetVector", "SetTexture", "SetMatrix"
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.RawStringHash);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.InvocationExpression);
        }

        private static void Analyze(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            var frameMethod = UnityContext.FrameLoopMethodName(context.Node);
            if (frameMethod == null)
            {
                return;
            }

            var invocation = (InvocationExpressionSyntax)context.Node;
            var method = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol as IMethodSymbol;
            if (method == null || method.Parameters.Length == 0 || !UnityContext.IsString(method.Parameters[0].Type))
            {
                return;
            }

            if (!IsTarget(method))
            {
                return;
            }

            var label = method.ContainingType.Name + "." + method.Name;
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.RawStringHash, invocation.GetLocation(), label, frameMethod));
        }

        private static bool IsTarget(IMethodSymbol method)
        {
            if (UnityContext.IsUnityMember(method, "Animator"))
            {
                return AnimatorMethods.Contains(method.Name);
            }

            if (UnityContext.IsUnityMember(method, "Material"))
            {
                return MaterialMethods.Contains(method.Name);
            }

            return false;
        }
    }
}
