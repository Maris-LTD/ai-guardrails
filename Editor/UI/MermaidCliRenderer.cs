using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed class MermaidCliRenderer : IDisposable
    {
        private const string ExecutableName = "mmdc";
        private readonly StringBuilder errorOutput = new StringBuilder();
        private Process process;

        public bool IsRunning => process != null && !process.HasExited;
        public string OutputPath { get; private set; }

        public static string FindExecutable()
        {
            var directories = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);
            var names = Application.platform == RuntimePlatform.WindowsEditor
                ? new[] { ExecutableName + ".cmd", ExecutableName + ".exe", ExecutableName + ".bat" }
                : new[] { ExecutableName };
            foreach (var directory in directories)
            {
                foreach (var name in names)
                {
                    var candidate = TryCombine(directory.Trim().Trim('"'), name);
                    if (candidate != null && File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        public bool Start(string executable, string mermaidText, string tempDirectory, out string error)
        {
            error = null;
            Dispose();
            errorOutput.Clear();
            Directory.CreateDirectory(tempDirectory);
            var input = Path.Combine(tempDirectory, "maris-diagram.mmd");
            OutputPath = Path.Combine(tempDirectory, "maris-diagram.png");
            File.WriteAllText(input, StripFences(mermaidText), new UTF8Encoding(false));
            if (File.Exists(OutputPath))
            {
                File.Delete(OutputPath);
            }

            var useShell = executable.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || executable.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
            var arguments = "-i \"" + input + "\" -o \"" + OutputPath + "\" -b transparent";
            var startInfo = useShell
                ? new ProcessStartInfo("cmd.exe", "/c \"\"" + executable + "\" " + arguments + "\"")
                : new ProcessStartInfo(executable, arguments);
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            try
            {
                process = Process.Start(startInfo);
                process.OutputDataReceived += (sender, args) => { };
                process.ErrorDataReceived += (sender, args) =>
                {
                    if (args.Data != null)
                    {
                        lock (errorOutput)
                        {
                            errorOutput.AppendLine(args.Data);
                        }
                    }
                };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                process = null;
                return false;
            }
        }

        public bool TryComplete(out bool succeeded, out string error)
        {
            succeeded = false;
            error = null;
            if (process == null || !process.HasExited)
            {
                return false;
            }

            process.WaitForExit();
            succeeded = process.ExitCode == 0 && File.Exists(OutputPath);
            lock (errorOutput)
            {
                error = succeeded ? null : FirstLines(errorOutput.ToString(), 3);
            }

            process.Dispose();
            process = null;
            return true;
        }

        public void Dispose()
        {
            if (process != null)
            {
                process.Dispose();
                process = null;
            }
        }

        private static string StripFences(string text)
        {
            var lines = new List<string>();
            foreach (var line in (text ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
            {
                if (!line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    lines.Add(line);
                }
            }

            return string.Join("\n", lines);
        }

        private static string FirstLines(string text, int count)
        {
            var lines = text.Replace("\r", string.Empty).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length == 0 ? "mmdc exited with an error." : string.Join("\n", lines, 0, Math.Min(count, lines.Length));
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
    }
}
