using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Maris.AIGuardrails.Editor
{
    [InitializeOnLoad]
    public static class AISync
    {
        private const string SyncMenuPath = "Tools/Maris AI Guardrails/Sync AI Rules & Skills";
        private const string CleanMenuPath = "Tools/Maris AI Guardrails/Clean Synced AI Files";
        private const string DialogTitle = "Maris AI Guardrails";
        private const string HashFileName = "MarisAIGuardrails.sync.hash";
        private const string DisabledFileName = "MarisAIGuardrails.sync.disabled";
        private const string RulesTarget = ".claude/rules/maris-coding-standards.md";
        private const string SkillTarget = ".claude/skills/pr-review/SKILL.md";
        private const string SkillTargetFolder = ".claude/skills/pr-review";
        private const string RulesExclude = ".claude/rules/maris-coding-standards.md";
        private const string SkillExclude = ".claude/skills/pr-review/";

        static AISync()
        {
            EditorApplication.delayCall += SyncIfPackageChanged;
        }

        [MenuItem(SyncMenuPath)]
        public static void SyncNow()
        {
            DeleteIfExists(DisabledFilePath(GitHooksSetup.ProjectRoot()));
            TrySync(true, out var message);
            Show(message);
        }

        [MenuItem(CleanMenuPath)]
        public static void CleanSynced()
        {
            var root = GitHooksSetup.ProjectRoot();
            DeleteIfExists(Path.Combine(root, RulesTarget));
            DeleteIfExists(Path.Combine(root, SkillTarget));
            DeleteEmptyDirectory(Path.Combine(root, SkillTargetFolder));
            DeleteIfExists(HashFilePath(root));
            RemoveExcludes(root);
            File.WriteAllText(DisabledFilePath(root), string.Empty);
            Show("Removed synced AI files from the project root. Auto-sync is disabled until you run Sync AI Rules & Skills.");
        }

        private static void SyncIfPackageChanged()
        {
            if (File.Exists(DisabledFilePath(GitHooksSetup.ProjectRoot())))
            {
                return;
            }

            if (!TrySync(false, out var message) && !string.IsNullOrEmpty(message))
            {
                Debug.LogWarning("[Maris AI Guardrails] " + message);
            }
        }

        private static bool TrySync(bool force, out string message)
        {
            var packageRoot = PackageInfo.FindForAssembly(typeof(AISync).Assembly)?.resolvedPath;
            var sourceRoot = string.IsNullOrEmpty(packageRoot) ? null : Path.Combine(packageRoot, "AI~");
            if (sourceRoot == null || !Directory.Exists(sourceRoot))
            {
                message = "AI~ folder not found in the package.";
                return false;
            }

            var projectRoot = GitHooksSetup.ProjectRoot();
            var hash = ComputeHash(sourceRoot);
            var hashFile = HashFilePath(projectRoot);
            if (!force && IsUpToDate(projectRoot, hashFile, hash))
            {
                message = string.Empty;
                return true;
            }

            var rules = Path.Combine(sourceRoot, "rules", "coding-standards.md");
            var skill = Path.Combine(sourceRoot, "skills", "pr-review.md");
            if (!File.Exists(rules) || !File.Exists(skill))
            {
                message = "Source rule or skill file is missing in AI~.";
                return false;
            }

            CopyFile(rules, Path.Combine(projectRoot, RulesTarget));
            CopyFile(skill, Path.Combine(projectRoot, SkillTarget));
            var excludeNote = AddExcludes(projectRoot);
            File.WriteAllText(hashFile, hash);
            message = "Synced AI rules and skills to:\n" + RulesTarget + "\n" + SkillTarget + excludeNote;
            return true;
        }

        private static bool IsUpToDate(string projectRoot, string hashFile, string hash)
        {
            return File.Exists(hashFile)
                && File.ReadAllText(hashFile).Trim() == hash
                && File.Exists(Path.Combine(projectRoot, RulesTarget))
                && File.Exists(Path.Combine(projectRoot, SkillTarget));
        }

        private static string ComputeHash(string sourceRoot)
        {
            var files = new List<string>(Directory.GetFiles(sourceRoot, "*", SearchOption.AllDirectories));
            files.Sort(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
            {
                foreach (var file in files)
                {
                    var relative = file.Substring(sourceRoot.Length).Replace('\\', '/');
                    var pathBytes = Encoding.UTF8.GetBytes(relative + "\n");
                    sha.TransformBlock(pathBytes, 0, pathBytes.Length, null, 0);
                    var content = File.ReadAllText(file).Replace("\r\n", "\n");
                    var contentBytes = Encoding.UTF8.GetBytes(content + "\n");
                    sha.TransformBlock(contentBytes, 0, contentBytes.Length, null, 0);
                }

                sha.TransformFinalBlock(new byte[0], 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", string.Empty);
            }
        }

        private static void CopyFile(string source, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            var content = File.ReadAllText(source).Replace("\r\n", "\n");
            File.WriteAllText(target, content, new UTF8Encoding(false));
        }

        private static string AddExcludes(string projectRoot)
        {
            var excludeFile = ExcludeFilePath(projectRoot);
            if (excludeFile == null)
            {
                return "\n\nNo .git directory found; exclude file not updated.";
            }

            Directory.CreateDirectory(Path.GetDirectoryName(excludeFile));
            var lines = File.Exists(excludeFile) ? new List<string>(File.ReadAllLines(excludeFile)) : new List<string>();
            var changed = false;
            foreach (var entry in new[] { RulesExclude, SkillExclude })
            {
                if (lines.Contains(entry))
                {
                    continue;
                }

                lines.Add(entry);
                changed = true;
            }

            if (changed)
            {
                File.WriteAllText(excludeFile, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            }

            return string.Empty;
        }

        private static void RemoveExcludes(string projectRoot)
        {
            var excludeFile = ExcludeFilePath(projectRoot);
            if (excludeFile == null || !File.Exists(excludeFile))
            {
                return;
            }

            var lines = new List<string>(File.ReadAllLines(excludeFile));
            var removed = lines.RemoveAll(line => line == RulesExclude || line == SkillExclude);
            if (removed > 0)
            {
                File.WriteAllText(excludeFile, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            }
        }

        private static string ExcludeFilePath(string projectRoot)
        {
            var gitDirectory = GitHooksSetup.FindGitDirectory(projectRoot);
            return gitDirectory == null ? null : Path.Combine(gitDirectory, "info", "exclude");
        }

        private static string HashFilePath(string projectRoot)
        {
            return Path.Combine(projectRoot, "Library", HashFileName);
        }

        private static string DisabledFilePath(string projectRoot)
        {
            return Path.Combine(projectRoot, "Library", DisabledFileName);
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static void DeleteEmptyDirectory(string path)
        {
            if (Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
            {
                Directory.Delete(path);
            }
        }

        private static void Show(string message)
        {
            EditorUtility.DisplayDialog(DialogTitle, message, "OK");
        }
    }
}
