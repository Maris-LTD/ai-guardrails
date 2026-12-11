using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Maris.AIGuardrails.Editor.Analyzers
{
    public sealed class BlastRadiusEntry
    {
        public BlastRadiusEntry(string script, string guid)
        {
            Script = script;
            Guid = guid;
        }

        public string Script { get; }
        public string Guid { get; }
        public List<string> AffectedAssets { get; } = new List<string>();
    }

    public sealed class BlastRadiusResult
    {
        public List<BlastRadiusEntry> Entries { get; } = new List<BlastRadiusEntry>();
        public List<string> Notes { get; } = new List<string>();
        public int ScannedFiles { get; set; }
    }

    public static class BlastRadiusScanner
    {
        private const string GuidPrefix = "guid: ";
        private const string YamlHeader = "%YAML";
        private static readonly string[] BaseCandidates = { "origin/main", "main", "origin/develop", "develop" };
        private static readonly string[] AssetPatterns = { "*.prefab", "*.unity" };

        public static BlastRadiusResult ScanChangedScripts(string projectRoot, string baseBranch = null)
        {
            var changed = CollectChangedScripts(projectRoot, baseBranch);
            return changed == null ? null : Scan(projectRoot, changed);
        }

        public static List<string> CollectChangedScripts(string projectRoot, string baseBranch = null)
        {
            var baseRef = string.IsNullOrEmpty(baseBranch) ? DetectBase(projectRoot) : baseBranch;
            if (baseRef == null)
            {
                return null;
            }

            var output = RunGit(projectRoot, "-c core.quotepath=false diff --relative --name-only --diff-filter=ACMR "
                + baseRef + "...HEAD -- *.cs");
            if (output == null)
            {
                return null;
            }

            var result = new List<string>();
            foreach (var line in output.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var path = line.Trim().Replace('\\', '/');
                if (path.EndsWith(".cs", StringComparison.Ordinal) && File.Exists(Path.Combine(projectRoot, path)))
                {
                    result.Add(path);
                }
            }

            return result;
        }

        public static BlastRadiusResult Scan(string projectRoot, IEnumerable<string> changedScripts)
        {
            var result = new BlastRadiusResult();
            var byGuid = new Dictionary<string, BlastRadiusEntry>(StringComparer.Ordinal);
            foreach (var script in changedScripts)
            {
                var guid = ReadGuid(Path.Combine(projectRoot, script + ".meta"));
                if (guid == null)
                {
                    result.Notes.Add("No readable .meta GUID for " + script);
                    continue;
                }

                var entry = new BlastRadiusEntry(script, guid);
                result.Entries.Add(entry);
                byGuid[guid] = entry;
            }

            var assetsRoot = Path.Combine(projectRoot, "Assets");
            if (byGuid.Count == 0 || !Directory.Exists(assetsRoot))
            {
                return result;
            }

            var skippedNonText = 0;
            foreach (var pattern in AssetPatterns)
            {
                foreach (var file in Directory.EnumerateFiles(assetsRoot, pattern, SearchOption.AllDirectories))
                {
                    var text = File.ReadAllText(file);
                    result.ScannedFiles++;
                    if (!text.StartsWith(YamlHeader, StringComparison.Ordinal))
                    {
                        skippedNonText++;
                        continue;
                    }

                    var relative = ToRelative(projectRoot, file);
                    foreach (var pair in byGuid)
                    {
                        if (text.IndexOf(GuidPrefix + pair.Key, StringComparison.Ordinal) >= 0)
                        {
                            pair.Value.AffectedAssets.Add(relative);
                        }
                    }
                }
            }

            if (skippedNonText > 0)
            {
                result.Notes.Add(skippedNonText + " binary-serialized prefab/scene file(s) skipped (Asset Serialization is not Force Text).");
            }

            foreach (var entry in result.Entries)
            {
                entry.AffectedAssets.Sort(StringComparer.Ordinal);
            }

            return result;
        }

        public static string ToMarkdown(BlastRadiusResult result)
        {
            var builder = new StringBuilder();
            if (result.Entries.Count == 0)
            {
                builder.AppendLine("No changed .cs files in this PR.");
            }
            else
            {
                builder.AppendLine("Scanned " + result.ScannedFiles + " prefab/scene file(s) for the GUID of each changed script.");
            }

            foreach (var entry in result.Entries)
            {
                builder.AppendLine("- `" + entry.Script + "`");
                if (entry.AffectedAssets.Count == 0)
                {
                    builder.AppendLine("  - (no prefab/scene references this script)");
                }

                foreach (var asset in entry.AffectedAssets)
                {
                    builder.AppendLine("  - `" + asset + "`");
                }
            }

            foreach (var note in result.Notes)
            {
                builder.AppendLine("- Note: " + note);
            }

            return builder.ToString();
        }

        private static string ReadGuid(string metaPath)
        {
            if (!File.Exists(metaPath))
            {
                return null;
            }

            foreach (var line in File.ReadLines(metaPath))
            {
                if (line.StartsWith("guid:", StringComparison.Ordinal))
                {
                    var guid = line.Substring("guid:".Length).Trim();
                    return guid.Length == 0 ? null : guid;
                }
            }

            return null;
        }

        private static string ToRelative(string projectRoot, string file)
        {
            var root = projectRoot.Replace('\\', '/').TrimEnd('/') + "/";
            var normalized = file.Replace('\\', '/');
            return normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? normalized.Substring(root.Length) : normalized;
        }

        private static string DetectBase(string projectRoot)
        {
            foreach (var candidate in BaseCandidates)
            {
                if (RunGit(projectRoot, "rev-parse --verify --quiet " + candidate) != null)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static string RunGit(string workingDirectory, string arguments)
        {
            var startInfo = new ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };

            try
            {
                using (var process = Process.Start(startInfo))
                {
                    var error = process.StandardError.ReadToEndAsync();
                    var output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    error.Wait();
                    return process.ExitCode == 0 ? output : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
