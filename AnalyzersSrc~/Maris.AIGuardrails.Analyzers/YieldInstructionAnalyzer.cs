using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class YieldInstructionAnalyzer : DiagnosticAnalyzer
    {
        private static readonly HashSet<string> YieldTypes = new HashSet<string>
        {
            "WaitForSeconds", "WaitForSecondsRealtime", "WaitForEndOfFrame", "WaitForFixedUpdate"
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.YieldInstructionInLoop);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression);
        }

        private static void Analyze(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            if (!IsInsideLoop(context.Node))
            {
                return;
            }

            var type = context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken).Type;
            if (type == null || !YieldTypes.Contains(type.Name) || type.ContainingNamespace?.ToDisplayString() != "UnityEngine")
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Descriptors.YieldInstructionInLoop, context.Node.GetLocation(), type.Name));
        }

        private static bool IsInsideLoop(SyntaxNode node)
        {
            for (var current = node.Parent; current != null; current = current.Parent)
            {
                if (current is WhileStatementSyntax
                    || current is ForStatementSyntax
                    || current is ForEachStatementSyntax
                    || current is ForEachVariableStatementSyntax
                    || current is DoStatementSyntax)
                {
                    return true;
                }

                if (current is MemberDeclarationSyntax
                    || current is LocalFunctionStatementSyntax
                    || current is AnonymousFunctionExpressionSyntax)
                {
                    return false;
                }
            }

            return false;
        }
    }
}
