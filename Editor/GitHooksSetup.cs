using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Maris.AIGuardrails.Editor
{
    public static class GitHooksSetup
    {
        private const string InstallMenuPath = "Tools/Maris AI Guardrails/Install Git Hooks";
        private const string UninstallMenuPath = "Tools/Maris AI Guardrails/Uninstall Git Hooks";
        private const string DialogTitle = "Maris AI Guardrails";
        private const string HookName = "pre-commit";
        private const string HookMarker = "MARIS_AI_GUARDRAILS_HOOK=1";
        private const string BackupSuffix = ".maris-backup";

        [MenuItem(InstallMenuPath)]
        public static void InstallHooks()
        {
            var packageRoot = PackageInfo.FindForAssembly(typeof(GitHooksSetup).Assembly)?.resolvedPath;
            if (string.IsNullOrEmpty(packageRoot))
            {
                Show("Cannot resolve the package location through the Package Manager.");
                return;
            }

            var source = Path.Combine(packageRoot, "AI~", "hooks", HookName);
            if (!File.Exists(source))
            {
                Show("Hook template not found:\n" + source);
                return;
            }

            var gitDirectory = FindGitDirectory(ProjectRoot());
            if (gitDirectory == null)
            {
                Show("No .git directory found at or above the project root:\n" + ProjectRoot());
                return;
            }

            var hooksDirectory = Path.Combine(gitDirectory, "hooks");
            Directory.CreateDirectory(hooksDirectory);
            var target = Path.Combine(hooksDirectory, HookName);

            var backupMessage = BackupExistingHook(target);
            var content = File.ReadAllText(source).Replace("\r\n", "\n");
            File.WriteAllText(target, content, new UTF8Encoding(false));
            MakeExecutable(target);

            Show("Installed pre-commit hook:\n" + target + backupMessage);
        }

        [MenuItem(UninstallMenuPath)]
        public static void UninstallHooks()
        {
            var gitDirectory = FindGitDirectory(ProjectRoot());
            if (gitDirectory == null)
            {
                Show("No .git directory found at or above the project root:\n" + ProjectRoot());
                return;
            }

            var target = Path.Combine(gitDirectory, "hooks", HookName);
            if (!File.Exists(target))
            {
                Show("No pre-commit hook is installed.");
                return;
            }

            if (!IsOurHook(target))
            {
                Show("The existing pre-commit hook was not installed by Maris AI Guardrails. Left untouched:\n" + target);
                return;
            }

            File.Delete(target);
            var backup = target + BackupSuffix;
            if (!File.Exists(backup))
            {
                Show("Removed pre-commit hook:\n" + target);
                return;
            }

            File.Move(backup, target);
            MakeExecutable(target);
            Show("Removed pre-commit hook and restored your previous one:\n" + target);
        }

        private static string BackupExistingHook(string target)
        {
            if (!File.Exists(target) || IsOurHook(target))
            {
                return string.Empty;
            }

            var backup = target + BackupSuffix;
            if (File.Exists(backup))
            {
                backup += "." + DateTime.Now.ToString("yyyyMMddHHmmss");
            }

            File.Copy(target, backup);
            return "\n\nPrevious hook backed up to:\n" + backup;
        }

        private static bool IsOurHook(string path)
        {
            return File.ReadAllText(path).Contains(HookMarker);
        }

        internal static string ProjectRoot()
        {
            return Directory.GetParent(Application.dataPath).FullName;
        }

        internal static string FindGitDirectory(string startDirectory)
        {
            for (var directory = new DirectoryInfo(startDirectory); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, ".git");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                if (File.Exists(candidate))
                {
                    return ResolveGitDirectoryFile(candidate, directory.FullName);
                }
            }

            return null;
        }

        private static string ResolveGitDirectoryFile(string gitFile, string baseDirectory)
        {
            const string prefix = "gitdir:";
            var line = File.ReadAllText(gitFile).Trim();
            if (!line.StartsWith(prefix, StringComparison.Ordinal))
            {
                return null;
            }

            var gitDirectory = Path.GetFullPath(Path.Combine(baseDirectory, line.Substring(prefix.Length).Trim()));
            var commonDirFile = Path.Combine(gitDirectory, "commondir");
            if (!File.Exists(commonDirFile))
            {
                return gitDirectory;
            }

            return Path.GetFullPath(Path.Combine(gitDirectory, File.ReadAllText(commonDirFile).Trim()));
        }

        private static void MakeExecutable(string path)
        {
            if (Application.platform == RuntimePlatform.WindowsEditor)
            {
                return;
            }

            var startInfo = new ProcessStartInfo("chmod", "+x \"" + path + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var process = Process.Start(startInfo))
            {
                process?.WaitForExit();
            }
        }

        private static void Show(string message)
        {
            EditorUtility.DisplayDialog(DialogTitle, message, "OK");
        }
    }
}
