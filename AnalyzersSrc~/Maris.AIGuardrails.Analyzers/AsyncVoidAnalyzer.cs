using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class AsyncVoidAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.AsyncVoid);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeLocalFunction, SyntaxKind.LocalFunctionStatement);
        }

        private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            var method = (MethodDeclarationSyntax)context.Node;
            Check(context, method.Modifiers, method.ReturnType, method.Identifier);
        }

        private static void AnalyzeLocalFunction(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            var function = (LocalFunctionStatementSyntax)context.Node;
            Check(context, function.Modifiers, function.ReturnType, function.Identifier);
        }

        private static void Check(SyntaxNodeAnalysisContext context, SyntaxTokenList modifiers, TypeSyntax returnType, SyntaxToken identifier)
        {
            if (!modifiers.Any(SyntaxKind.AsyncKeyword))
            {
                return;
            }

            if (!(returnType is PredefinedTypeSyntax predefined) || !predefined.Keyword.IsKind(SyntaxKind.VoidKeyword))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Descriptors.AsyncVoid, identifier.GetLocation(), identifier.ValueText));
        }
    }
}
