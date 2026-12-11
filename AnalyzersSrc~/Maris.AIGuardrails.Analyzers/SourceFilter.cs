using Microsoft.CodeAnalysis;

namespace Maris.AIGuardrails.Analyzers
{
    internal static class SourceFilter
    {
        private static readonly string[] AnalyzedRoots =
        {
            "/assets/scripts/",
            "/assets/_game/scripts/",
            "/assets/modules/"
        };

        public static bool IsExcluded(SyntaxTree tree)
        {
            return tree == null || !IsAnalyzedPath(tree.FilePath);
        }

        public static bool IsExcluded(Location location)
        {
            return location == null || location.SourceTree == null || IsExcluded(location.SourceTree);
        }

        public static bool IsAnalyzedPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            var normalized = "/" + path.Replace('\\', '/').ToLowerInvariant().TrimStart('/');
            foreach (var root in AnalyzedRoots)
            {
                if (normalized.Contains(root))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
