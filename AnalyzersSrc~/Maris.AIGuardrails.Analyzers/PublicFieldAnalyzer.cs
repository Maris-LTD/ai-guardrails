using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class PublicFieldAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.PublicField);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(Analyze, SymbolKind.Field);
        }

        private static void Analyze(SymbolAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Symbol.Locations.IsEmpty ? null : context.Symbol.Locations[0]))
            {
                return;
            }

            var field = (IFieldSymbol)context.Symbol;
            if (field.DeclaredAccessibility != Accessibility.Public || field.IsImplicitlyDeclared)
            {
                return;
            }

            if (field.ContainingType == null || field.ContainingType.TypeKind != TypeKind.Class)
            {
                return;
            }

            if (!DerivesFromMonoBehaviour(field.ContainingType))
            {
                return;
            }

            if (field.IsConst || (field.IsStatic && field.IsReadOnly))
            {
                return;
            }

            foreach (var location in field.Locations)
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.PublicField, location, field.Name));
            }
        }

        private static bool DerivesFromMonoBehaviour(INamedTypeSymbol type)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                if (IsUnityMonoBehaviour(current))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsUnityMonoBehaviour(INamedTypeSymbol type)
        {
            return type.Name == "MonoBehaviour"
                && type.ContainingNamespace != null
                && type.ContainingNamespace.ToDisplayString() == "UnityEngine";
        }
    }
}
