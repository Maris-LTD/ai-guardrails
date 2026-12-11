using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class FrameLoopCostAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.FrameLoopCost);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
            context.RegisterSyntaxNodeAction(AnalyzeConcat, SyntaxKind.AddExpression, SyntaxKind.AddAssignmentExpression);
            context.RegisterSyntaxNodeAction(AnalyzeQuery, SyntaxKind.QueryExpression);
            context.RegisterSyntaxNodeAction(AnalyzeCameraMain, SyntaxKind.SimpleMemberAccessExpression);
        }

        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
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
            var symbol = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol as IMethodSymbol;
            if (symbol == null)
            {
                return;
            }

            var label = Classify(symbol);
            if (label != null)
            {
                Report(context, invocation, label, frameMethod);
            }
        }

        private static string Classify(IMethodSymbol method)
        {
            var original = method.ReducedFrom ?? method;
            if (IsLinq(original))
            {
                return "LINQ call '" + method.Name + "'";
            }

            if (!UnityContext.IsInUnityNamespace(original))
            {
                return null;
            }

            var name = original.Name;
            if (name.StartsWith("GetComponent"))
            {
                return "'" + name + "'";
            }

            if (name.StartsWith("FindObjectOfType")
                || name.StartsWith("FindObjectsOfType")
                || name.StartsWith("FindObjectsByType")
                || name.StartsWith("FindFirstObjectByType")
                || name.StartsWith("FindAnyObjectByType"))
            {
                return "'" + name + "'";
            }

            return null;
        }

        private static bool IsLinq(IMethodSymbol method)
        {
            var type = method.ContainingType;
            return type != null
                && type.ContainingNamespace != null
                && type.ContainingNamespace.ToDisplayString() == "System.Linq";
        }

        private static void AnalyzeConcat(SyntaxNodeAnalysisContext context)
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

            if (context.Node is BinaryExpressionSyntax binary && IsNestedConcat(binary))
            {
                return;
            }

            var model = context.SemanticModel;
            if (model.GetConstantValue(context.Node, context.CancellationToken).HasValue)
            {
                return;
            }

            var type = model.GetTypeInfo(context.Node, context.CancellationToken).Type;
            if (UnityContext.IsString(type))
            {
                Report(context, context.Node, "string concatenation", frameMethod);
            }
        }

        private static bool IsNestedConcat(BinaryExpressionSyntax binary)
        {
            return binary.Parent is BinaryExpressionSyntax parent
                && parent.IsKind(SyntaxKind.AddExpression)
                && parent.Left == binary;
        }

        private static void AnalyzeQuery(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            var frameMethod = UnityContext.FrameLoopMethodName(context.Node);
            if (frameMethod != null)
            {
                Report(context, context.Node, "LINQ query", frameMethod);
            }
        }

        private static void AnalyzeCameraMain(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            var access = (MemberAccessExpressionSyntax)context.Node;
            if (access.Name.Identifier.ValueText != "main")
            {
                return;
            }

            var frameMethod = UnityContext.FrameLoopMethodName(context.Node);
            if (frameMethod == null)
            {
                return;
            }

            var symbol = context.SemanticModel.GetSymbolInfo(access, context.CancellationToken).Symbol;
            if (symbol is IPropertySymbol && UnityContext.IsUnityMember(symbol, "Camera"))
            {
                Report(context, access, "'Camera.main'", frameMethod);
            }
        }

        private static void Report(SyntaxNodeAnalysisContext context, SyntaxNode node, string what, string frameMethod)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.FrameLoopCost, node.GetLocation(), what, frameMethod));
        }
    }
}
