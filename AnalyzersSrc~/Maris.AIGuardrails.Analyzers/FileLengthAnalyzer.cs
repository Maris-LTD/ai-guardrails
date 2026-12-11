using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Maris.AIGuardrails.Analyzers
{
    [DiagnosticAnalyzer(Microsoft.CodeAnalysis.LanguageNames.CSharp)]
    public sealed class FileLengthAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.FileTooLong);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxTreeAction(Analyze);
        }

        private static void Analyze(SyntaxTreeAnalysisContext context)
        {
            if (SourceFilter.IsExcluded(context.Tree))
            {
                return;
            }

            var tree = context.Tree;
            if (IsGeneratedFile(tree.FilePath))
            {
                return;
            }

            var root = tree.GetRoot(context.CancellationToken);
            var text = tree.GetText(context.CancellationToken);
            var usingLines = CollectUsingLines(root, text);

            var count = 0;
            foreach (var line in text.Lines)
            {
                if (usingLines.Contains(line.LineNumber) || IsBlank(line.ToString()))
                {
                    continue;
                }

                count++;
            }

            if (count <= Descriptors.MaxFileLines)
            {
                return;
            }

            var firstToken = root.GetFirstToken(true);
            var location = Location.Create(tree, firstToken.Span);
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.FileTooLong, location, count, Descriptors.MaxFileLines));
        }

        private static HashSet<int> CollectUsingLines(SyntaxNode root, Microsoft.CodeAnalysis.Text.SourceText text)
        {
            var lines = new HashSet<int>();
            foreach (var node in root.DescendantNodes(n => !(n is TypeDeclarationSyntax) && !(n is EnumDeclarationSyntax)))
            {
                if (!(node is UsingDirectiveSyntax directive))
                {
                    continue;
                }

                var span = directive.GetLocation().GetLineSpan();
                for (var line = span.StartLinePosition.Line; line <= span.EndLinePosition.Line; line++)
                {
                    lines.Add(line);
                }
            }

            return lines;
        }

        private static bool IsBlank(string line)
        {
            return string.IsNullOrWhiteSpace(line);
        }

        private static bool IsGeneratedFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            return path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase);
        }
    }
}
