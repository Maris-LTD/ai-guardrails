using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed class ClaudeCliRunner
    {
        public const string ReviewKind = "review";
        public const string VerifyKind = "verify";
        public const int CanceledExitCode = -1;

        private const string ExecutableName = "claude";
        private const string KindKey = "Maris.ClaudeRun.Kind";
        private const string PidKey = "Maris.ClaudeRun.Pid";
        private const string StartedKey = "Maris.ClaudeRun.Started";
        private const string RootKey = "Maris.ClaudeRun.Root";

        public string ActiveKind => SessionState.GetString(KindKey, string.Empty);
        public bool IsActive => ActiveKind.Length > 0;
        public TimeSpan Elapsed => IsActive
            ? DateTime.UtcNow - new DateTime(long.Parse(SessionState.GetString(StartedKey, "0")), DateTimeKind.Utc)
            : TimeSpan.Zero;

        private static bool IsWindows => Application.platform == RuntimePlatform.WindowsEditor;

        public static string FindExecutable()
        {
            var directories = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);
            var names = IsWindows
                ? new[] { ExecutableName + ".exe", ExecutableName + ".cmd", ExecutableName + ".bat" }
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

        public bool Start(string kind, string executable, string prompt, string allowedTools, string root, out string error)
        {
            error = null;
            var temp = Path.Combine(root, "Temp");
            Directory.CreateDirectory(temp);
            var promptPath = Path.Combine(temp, "maris-claude-" + kind + ".prompt.md");
            var scriptPath = Path.Combine(temp, "maris-claude-" + kind + (IsWindows ? ".cmd" : ".sh"));
            File.WriteAllText(promptPath, prompt, new UTF8Encoding(false));
            DeleteIfExists(LogPath(root, kind));
            DeleteIfExists(ExitPath(root, kind));
            File.WriteAllText(scriptPath, BuildScript(executable, allowedTools, promptPath, LogPath(root, kind), ExitPath(root, kind)),
                new UTF8Encoding(false));

            var startInfo = IsWindows
                ? new ProcessStartInfo("cmd.exe", "/c \"\"" + scriptPath + "\"\"")
                : new ProcessStartInfo("/bin/sh", "\"" + scriptPath + "\"");
            startInfo.WorkingDirectory = root;
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            try
            {
                using (var process = Process.Start(startInfo))
                {
                    SessionState.SetString(KindKey, kind);
                    SessionState.SetInt(PidKey, process.Id);
                    SessionState.SetString(StartedKey, DateTime.UtcNow.Ticks.ToString());
                    SessionState.SetString(RootKey, root);
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public bool TryFinish(out string kind, out int exitCode)
        {
            kind = ActiveKind;
            exitCode = CanceledExitCode;
            if (kind.Length == 0)
            {
                return false;
            }

            var root = SessionState.GetString(RootKey, string.Empty);
            var exitPath = ExitPath(root, kind);
            if (File.Exists(exitPath))
            {
                int.TryParse(File.ReadAllText(exitPath).Trim(), out exitCode);
            }
            else if (IsProcessAlive(SessionState.GetInt(PidKey, 0)))
            {
                return false;
            }

            ClearState();
            return true;
        }

        public void Cancel()
        {
            var pid = SessionState.GetInt(PidKey, 0);
            if (pid == 0)
            {
                return;
            }

            try
            {
                var killer = IsWindows
                    ? new ProcessStartInfo("taskkill", "/PID " + pid + " /T /F")
                    : new ProcessStartInfo("pkill", "-TERM -P " + pid);
                killer.UseShellExecute = false;
                killer.CreateNoWindow = true;
                using (var process = Process.Start(killer))
                {
                    process.WaitForExit(3000);
                }
            }
            catch (Exception)
            {
                TryKill(pid);
            }

            TryKill(pid);
        }

        public string ReadLogTail(string root, string kind, int maxChars)
        {
            var path = LogPath(root, kind);
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    var text = reader.ReadToEnd();
                    return text.Length <= maxChars ? text : "..." + text.Substring(text.Length - maxChars);
                }
            }
            catch (IOException)
            {
                return string.Empty;
            }
        }

        public static string LogPath(string root, string kind)
        {
            return Path.Combine(root, "Temp", "maris-claude-" + kind + ".log");
        }

        private static string ExitPath(string root, string kind)
        {
            return Path.Combine(root, "Temp", "maris-claude-" + kind + ".exit");
        }

        private static string BuildScript(string executable, string allowedTools, string promptPath, string logPath, string exitPath)
        {
            var command = "\"" + executable + "\" -p --allowedTools \"" + allowedTools + "\" < \"" + promptPath
                + "\" > \"" + logPath + "\" 2>&1";
            if (IsWindows)
            {
                return "@echo off\r\nchcp 65001 >nul\r\ncall " + command + "\r\n>\"" + exitPath + "\" echo %errorlevel%\r\n";
            }

            return "#!/bin/sh\n" + command + "\necho $? > \"" + exitPath + "\"\n";
        }

        private static void ClearState()
        {
            SessionState.EraseString(KindKey);
            SessionState.EraseInt(PidKey);
            SessionState.EraseString(StartedKey);
            SessionState.EraseString(RootKey);
        }

        private static bool IsProcessAlive(int pid)
        {
            if (pid == 0)
            {
                return false;
            }

            try
            {
                using (var process = Process.GetProcessById(pid))
                {
                    return !process.HasExited;
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private static void TryKill(int pid)
        {
            try
            {
                using (var process = Process.GetProcessById(pid))
                {
                    process.Kill();
                }
            }
            catch (Exception)
            {
            }
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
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
