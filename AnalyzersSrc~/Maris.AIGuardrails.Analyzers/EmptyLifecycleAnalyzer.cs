using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class EmptyLifecycleAnalyzer : DiagnosticAnalyzer
    {
        private static readonly HashSet<string> LifecycleNames = new HashSet<string>
        {
            "Awake", "Start", "Update", "FixedUpdate", "LateUpdate", "OnEnable", "OnDisable", "OnDestroy"
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.EmptyLifecycle);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.MethodDeclaration);
        }

        private static void Analyze(SyntaxNodeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Node.SyntaxTree))
            {
                return;
            }

            var method = (MethodDeclarationSyntax)context.Node;
            if (method.Body == null || method.Body.Statements.Count != 0 || method.ParameterList.Parameters.Count != 0)
            {
                return;
            }

            var name = method.Identifier.ValueText;
            if (!LifecycleNames.Contains(name) || method.Modifiers.Any(SyntaxKind.VirtualKeyword))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Descriptors.EmptyLifecycle, method.Identifier.GetLocation(), name));
        }
    }
}
