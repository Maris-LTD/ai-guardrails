using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Maris.AIGuardrails.Editor.Analyzers;
using Maris.AIGuardrails.Editor.Validators;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using Debug = UnityEngine.Debug;

namespace Maris.AIGuardrails.Editor
{
    public static class PRReviewHelper
    {
        private const string MenuPath = "Tools/Maris AI Guardrails/Prepare PR Review";
        private const string DialogTitle = "Maris AI Guardrails";
        private const string ReportFileName = "maris-validator-report.txt";
        private const string ContextFileName = "maris-pr-review-context.md";
        private const string BlastRadiusFileName = "maris-blast-radius.md";
        private const string BlastRadiusEnvironmentVariable = "MARIS_BLAST_RADIUS_FILE";

        [MenuItem(MenuPath)]
        public static void Prepare()
        {
            var packageRoot = PackageInfo.FindForAssembly(typeof(PRReviewHelper).Assembly)?.resolvedPath;
            var script = string.IsNullOrEmpty(packageRoot) ? null : Path.Combine(packageRoot, "AI~", "scripts", "pr-check.sh");
            if (script == null || !File.Exists(script))
            {
                EditorUtility.DisplayDialog(DialogTitle, "pr-check.sh not found in the package.", "OK");
                return;
            }

            var root = GitHooksSetup.ProjectRoot();
            var issues = AssetReferenceValidator.CollectIssueMessages();
            var report = new StringBuilder();
            report.AppendLine(issues.Count == 0 ? "PASS." : "FAIL (" + issues.Count + " issue(s)):");
            foreach (var issue in issues)
            {
                report.AppendLine("- " + issue);
            }

            var tempDirectory = Path.Combine(root, "Temp");
            Directory.CreateDirectory(tempDirectory);
            File.WriteAllText(Path.Combine(tempDirectory, ReportFileName), report.ToString(), new UTF8Encoding(false));

            var blastRadiusFile = WriteBlastRadius(root, tempDirectory);
            var output = RunScript(root, script.Replace('\\', '/'), blastRadiusFile);
            if (output == null)
            {
                return;
            }

            Debug.Log("[Maris AI Guardrails] PR review context ready (" + issues.Count + " reference issue(s)): "
                + Path.Combine(tempDirectory, ContextFileName) + "\n" + output + "Run /pr-review in Claude Code.");
        }

        private static string WriteBlastRadius(string root, string tempDirectory)
        {
            var path = Path.Combine(tempDirectory, BlastRadiusFileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            var result = BlastRadiusScanner.ScanChangedScripts(root);
            if (result == null)
            {
                return null;
            }

            File.WriteAllText(path, BlastRadiusScanner.ToMarkdown(result), new UTF8Encoding(false));
            return path;
        }

        private static string RunScript(string workingDirectory, string script, string blastRadiusFile)
        {
            var checkedPaths = new List<string>();
            var shell = ResolveShellExecutable(checkedPaths);
            if (shell == null)
            {
                Debug.LogError("[Maris AI Guardrails] sh.exe not found. Install Git for Windows (https://git-scm.com/download/win). Checked:\n"
                    + string.Join("\n", checkedPaths));
                return null;
            }

            var startInfo = new ProcessStartInfo(shell, "\"" + script + "\" --skip-unity")
            {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };

            if (blastRadiusFile != null)
            {
                startInfo.EnvironmentVariables[BlastRadiusEnvironmentVariable] = blastRadiusFile.Replace('\\', '/');
            }

            if (Application.platform == RuntimePlatform.WindowsEditor)
            {
                PrependShellDirectoriesToPath(startInfo, shell);
            }

            try
            {
                using (var process = Process.Start(startInfo))
                {
                    var error = process.StandardError.ReadToEndAsync();
                    var standardOutput = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode == 0)
                    {
                        return standardOutput;
                    }

                    Debug.LogError("[Maris AI Guardrails] pr-check.sh failed (exit " + process.ExitCode + "):\n" + error.Result + standardOutput);
                    return null;
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[Maris AI Guardrails] Cannot run '" + shell + "': " + exception.Message);
                return null;
            }
        }

        private static string ResolveShellExecutable(List<string> checkedPaths)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor)
            {
                return "sh";
            }

            var pathDirectories = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var directory in pathDirectories)
            {
                var candidate = TryCombine(directory.Trim().Trim('"'), "sh.exe");
                if (ExistsRecorded(candidate, checkedPaths))
                {
                    return candidate;
                }
            }

            foreach (var directory in pathDirectories)
            {
                var gitExecutable = TryCombine(directory.Trim().Trim('"'), "git.exe");
                if (gitExecutable == null || !File.Exists(gitExecutable))
                {
                    continue;
                }

                var gitRoot = Directory.GetParent(Path.GetDirectoryName(gitExecutable))?.FullName;
                if (gitRoot == null)
                {
                    continue;
                }

                foreach (var relative in new[] { @"bin\sh.exe", @"usr\bin\sh.exe" })
                {
                    var candidate = Path.Combine(gitRoot, relative);
                    if (ExistsRecorded(candidate, checkedPaths))
                    {
                        return candidate;
                    }
                }
            }

            var localAppData = Environment.GetEnvironmentVariable("LocalAppData");
            var defaults = new List<string>
            {
                @"C:\Program Files\Git\bin\sh.exe",
                @"C:\Program Files\Git\usr\bin\sh.exe",
                @"C:\Program Files (x86)\Git\bin\sh.exe"
            };
            if (!string.IsNullOrEmpty(localAppData))
            {
                defaults.Add(Path.Combine(localAppData, @"Programs\Git\bin\sh.exe"));
            }

            foreach (var candidate in defaults)
            {
                if (ExistsRecorded(candidate, checkedPaths))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static bool ExistsRecorded(string candidate, List<string> checkedPaths)
        {
            if (candidate == null)
            {
                return false;
            }

            checkedPaths.Add(candidate);
            return File.Exists(candidate);
        }

        private static string TryCombine(string directory, string fileName)
        {
            try
            {
                return string.IsNullOrEmpty(directory) ? null : Path.Combine(directory, fileName);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static void PrependShellDirectoriesToPath(ProcessStartInfo startInfo, string shell)
        {
            var shellDirectory = Path.GetDirectoryName(shell);
            var gitRoot = Directory.GetParent(shellDirectory)?.FullName;
            var prefixes = new List<string> { shellDirectory };
            if (gitRoot != null)
            {
                var sibling = Path.GetFileName(shellDirectory).Equals("bin", StringComparison.OrdinalIgnoreCase)
                    && Path.GetFileName(gitRoot).Equals("usr", StringComparison.OrdinalIgnoreCase)
                    ? Directory.GetParent(gitRoot)?.FullName
                    : gitRoot;
                AddIfDirectory(prefixes, sibling == null ? null : Path.Combine(sibling, "usr", "bin"));
                AddIfDirectory(prefixes, sibling == null ? null : Path.Combine(sibling, "cmd"));
            }

            var existing = startInfo.EnvironmentVariables.ContainsKey("PATH")
                ? startInfo.EnvironmentVariables["PATH"]
                : string.Empty;
            startInfo.EnvironmentVariables["PATH"] = string.Join(Path.PathSeparator.ToString(), prefixes) + Path.PathSeparator + existing;
        }

        private static void AddIfDirectory(List<string> list, string directory)
        {
            if (directory != null && Directory.Exists(directory) && !list.Contains(directory))
            {
                list.Add(directory);
            }
        }
    }
}
