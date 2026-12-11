using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class TagComparisonAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.TagComparison);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression);
        }

        private static void Analyze(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            var binary = (BinaryExpressionSyntax)context.Node;
            var operatorText = binary.OperatorToken.ValueText;
            if (IsTagAccess(context, binary.Left) || IsTagAccess(context, binary.Right))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.TagComparison, binary.GetLocation(), "'" + operatorText + "'"));
            }
        }

        private static bool IsTagAccess(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized)
            {
                expression = parenthesized.Expression;
            }

            var name = expression is MemberAccessExpressionSyntax access
                ? access.Name
                : expression as SimpleNameSyntax;
            if (name == null || name.Identifier.ValueText != "tag")
            {
                return false;
            }

            var symbol = context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol;
            return symbol is IPropertySymbol && UnityContext.IsUnityTypeOrBase(symbol, "GameObject", "Component");
        }
    }
}
