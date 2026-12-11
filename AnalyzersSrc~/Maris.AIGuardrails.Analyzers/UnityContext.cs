using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Maris.AIGuardrails.Analyzers
{
    internal static class UnityContext
    {
        public static string FrameLoopMethodName(SyntaxNode node)
        {
            for (var current = node.Parent; current != null; current = current.Parent)
            {
                if (current is MethodDeclarationSyntax method)
                {
                    return IsFrameLoopMethod(method) ? method.Identifier.ValueText : null;
                }

                if (current is BaseTypeDeclarationSyntax)
                {
                    return null;
                }
            }

            return null;
        }

        public static bool IsInUnityNamespace(ISymbol symbol)
        {
            var ns = symbol?.ContainingType?.ContainingNamespace;
            return ns != null && ns.ToDisplayString() == "UnityEngine";
        }

        public static bool IsUnityMember(ISymbol symbol, string typeName)
        {
            return symbol != null
                && symbol.ContainingType != null
                && symbol.ContainingType.Name == typeName
                && IsInUnityNamespace(symbol);
        }

        public static bool IsUnityTypeOrBase(ISymbol symbol, params string[] typeNames)
        {
            if (symbol == null || !IsInUnityNamespace(symbol))
            {
                return false;
            }

            var name = symbol.ContainingType.Name;
            foreach (var candidate in typeNames)
            {
                if (candidate == name)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsString(ITypeSymbol type)
        {
            return type != null && type.SpecialType == SpecialType.System_String;
        }

        private static bool IsFrameLoopMethod(MethodDeclarationSyntax method)
        {
            if (method.ParameterList.Parameters.Count != 0)
            {
                return false;
            }

            var name = method.Identifier.ValueText;
            return name == "Update" || name == "FixedUpdate" || name == "LateUpdate";
        }
    }
}
