using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class LogCallAnalyzer : DiagnosticAnalyzer
    {
        private static readonly HashSet<string> LogMethods = new HashSet<string>
        {
            "Log", "LogWarning", "LogError"
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.LogCall);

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

            var invocation = (InvocationExpressionSyntax)context.Node;
            var method = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol as IMethodSymbol;
            if (method == null || !LogMethods.Contains(method.Name) || !UnityContext.IsUnityMember(method, "Debug"))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LogCall, invocation.GetLocation(), "Debug." + method.Name));
        }
    }
}
