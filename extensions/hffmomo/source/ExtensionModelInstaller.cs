using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace HFFMomo.Extension
{
    // Startup model bootstrap. Heavy work (catalog HTTP requests, SHA-256 checks and model downloads)
    // runs on a background thread and writes a complete, hash-verified model into HFFMomo\ModelStaging.
    // The next launch applies a staged model with a local directory swap BEFORE the game loads its
    // workshops, so loading never waits for the network and live Models\<id>\data is never hot-overwritten.
    // Never throws into the host startup path.
    internal static class ExtensionModelInstaller
    {
        private static int started;
        private static readonly object logLock = new object();
        private static readonly Queue<LogEntry> pendingLogs = new Queue<LogEntry>();
        private static Action<string> logInfo;
        private static Action<string> logWarn;

        private struct LogEntry { public bool Warn; public string Message; }

        public static void EnqueueLog(bool warn, string message)
        {
            if (message == null) return;
            lock (logLock) { pendingLogs.Enqueue(new LogEntry { Warn = warn, Message = message }); }
        }

        // Called from PlayerGuideHint.Update on the Unity main thread. Keeps all context logging on the main thread.
        public static void PumpLogs()
        {
            while (true)
            {
                LogEntry entry;
                Action<string> sink;
                lock (logLock)
                {
                    if (pendingLogs.Count == 0) return;
                    entry = pendingLogs.Dequeue();
                }
                sink = entry.Warn ? logWarn : logInfo;
                if (sink == null) continue;
                try { sink(entry.Message); } catch { }
            }
        }

        private static bool IsSafeId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-';
                if (!ok) return false;
            }
            return id != "." && id != "..";
        }

        private static void ApplyStagedModels(string gameRoot, Action<string> info, Action<string> warn)
        {
            string stagingRoot = Path.Combine(Path.Combine(gameRoot, "HFFMomo"), "ModelStaging");
            if (!Directory.Exists(stagingRoot)) return;
            string modelsRoot = Path.Combine(Path.Combine(Path.Combine(gameRoot, "Human_Data"), "Workshop"), "Models");
            string appliedRoot = Path.Combine(stagingRoot, "_applied");
            string[] dirs;
            try { dirs = Directory.GetDirectories(stagingRoot); }
            catch (Exception ex) { warn("[HFFMomo.ModelBootstrap] cannot list staging directory: " + ex.Message); return; }
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string id = Path.GetFileName(dir);
                if (string.IsNullOrEmpty(id) || id.StartsWith("_", StringComparison.Ordinal)) continue;
                if (!IsSafeId(id)) { warn("[HFFMomo.ModelBootstrap] ignoring unsafe staged model id: " + id); continue; }
                if (!File.Exists(Path.Combine(dir, ".hffmomo_ready"))) continue; // incomplete staging: leave for background cleanup
                string dest = Path.Combine(modelsRoot, id);
                string stamp = DateTime.UtcNow.Ticks.ToString();
                string backup = Path.Combine(appliedRoot, id + "_" + stamp);
                bool oldMoved = false;
                try
                {
                    if (!Directory.Exists(modelsRoot)) Directory.CreateDirectory(modelsRoot);
                    if (!Directory.Exists(appliedRoot)) Directory.CreateDirectory(appliedRoot);
                    if (Directory.Exists(dest)) { Directory.Move(dest, backup); oldMoved = true; }
                    try { Directory.Move(dir, dest); }
                    catch
                    {
                        if (oldMoved && Directory.Exists(backup) && !Directory.Exists(dest))
                        {
                            try { Directory.Move(backup, dest); } catch { }
                        }
                        throw;
                    }
                    try { string marker = Path.Combine(dest, ".hffmomo_ready"); if (File.Exists(marker)) File.Delete(marker); } catch { }
                    info("[HFFMomo.ModelBootstrap] applied staged model " + id + " before game load (previous files backed up to " + backup + ")");
                    try
                    {
                        string[] older = Directory.GetDirectories(appliedRoot, id + "_*");
                        for (int k = 0; k < older.Length; k++)
                        { if (!string.Equals(older[k], backup, StringComparison.OrdinalIgnoreCase)) Directory.Delete(older[k], true); }
                    }
                    catch { }
                }
                catch (Exception ex)
                {
                    warn("[HFFMomo.ModelBootstrap] could not apply staged model " + id + " now (will retry next launch): " + ex.Message);
                }
            }
        }

        public static void EnsureModels(string gameRoot, string extensionDir, Action<string> info, Action<string> warn)
        {
            if (Interlocked.Exchange(ref started, 1) != 0) return;
            logInfo = info; logWarn = warn;
            try
            {
                if (Environment.GetEnvironmentVariable("HFFMOMO_SKIP_MODEL_BOOTSTRAP") == "1")
                {
                    warn("[HFFMomo.ModelBootstrap] skipped by HFFMOMO_SKIP_MODEL_BOOTSTRAP=1");
                    return;
                }
                if (string.IsNullOrEmpty(gameRoot)) { warn("[HFFMomo.ModelBootstrap] gameRoot is empty"); return; }
                gameRoot = Path.GetFullPath(gameRoot);
                // Phase 1 (fast, local disk only): activate models staged by the previous session.
                ApplyStagedModels(gameRoot, info, warn);
                string script = string.IsNullOrEmpty(extensionDir) ? null : Path.Combine(extensionDir, "Deploy-HFFMomoModels.ps1");
                if (string.IsNullOrEmpty(script) || !File.Exists(script))
                    script = Path.Combine(gameRoot, Path.Combine("HFFMomo", "Deploy-HFFMomoModels.ps1"));
                if (!File.Exists(script))
                {
                    warn("[HFFMomo.ModelBootstrap] script not found in extension or game/HFFMomo: " + script);
                    return;
                }
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string powershell = Path.Combine(sysDir, Path.Combine("WindowsPowerShell", Path.Combine("v1.0", "powershell.exe")));
                if (!File.Exists(powershell))
                {
                    warn("[HFFMomo.ModelBootstrap] Windows PowerShell not found: " + powershell);
                    return;
                }
                string finalGameRoot = gameRoot; string finalScript = script;
                info("[HFFMomo.ModelBootstrap] local staged models applied; starting background check/download (does not block game loading); new models activate on next launch");
                Thread worker = new Thread(delegate() { RunOnWorker(finalGameRoot, finalScript); });
                worker.Name = "HFFMomo-ModelStaging";
                worker.IsBackground = true;
                worker.Priority = System.Threading.ThreadPriority.BelowNormal;
                worker.Start();
            }
            catch (Exception ex)
            {
                warn("[HFFMomo.ModelBootstrap] exception: " + ex.Message);
            }
        }

        private static void RunOnWorker(string gameRoot, string script)
        {
            try
            {
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string powershell = Path.Combine(sysDir, Path.Combine("WindowsPowerShell", Path.Combine("v1.0", "powershell.exe")));
                string stagingRoot = Path.Combine(Path.Combine(gameRoot, "HFFMomo"), "ModelStaging");
                string arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" -GameDir \"" + gameRoot + "\" -Models all -StageDir \"" + stagingRoot + "\"";
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = powershell;
                psi.Arguments = arguments;
                psi.WorkingDirectory = gameRoot;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                StringBuilder stdOut = new StringBuilder();
                StringBuilder stdErr = new StringBuilder();
                Stopwatch watch = Stopwatch.StartNew();
                using (Process process = new Process())
                {
                    process.StartInfo = psi;
                    process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    { if (e.Data != null) { lock (stdOut) { stdOut.AppendLine(e.Data); } } };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    { if (e.Data != null) { lock (stdErr) { stdErr.AppendLine(e.Data); } } };
                    if (!process.Start()) { EnqueueLog(true, "[HFFMomo.ModelBootstrap] could not start background PowerShell"); return; }
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    const int timeoutMs = 600000;
                    if (!process.WaitForExit(timeoutMs))
                    {
                        try { process.Kill(); } catch { }
                        EnqueueLog(true, "[HFFMomo.ModelBootstrap] background bootstrap timed out after " + timeoutMs + " ms; killed");
                        return;
                    }
                    process.WaitForExit();
                    watch.Stop();
                    string outText; lock (stdOut) { outText = stdOut.ToString(); }
                    string errText; lock (stdErr) { errText = stdErr.ToString(); }
                    string[] splitter = new string[] { "\r\n", "\n" };
                    foreach (string line in outText.Split(splitter, StringSplitOptions.RemoveEmptyEntries))
                    { string trimmed = line.TrimEnd(); if (trimmed.Length > 0) EnqueueLog(false, "[HFFMomo.ModelBootstrap] " + trimmed); }
                    foreach (string line in errText.Split(splitter, StringSplitOptions.RemoveEmptyEntries))
                    { string trimmed = line.TrimEnd(); if (trimmed.Length > 0) EnqueueLog(true, "[HFFMomo.ModelBootstrap.stderr] " + trimmed); }
                    if (process.ExitCode == 0) EnqueueLog(false, "[HFFMomo.ModelBootstrap] background check finished ok exit=0 elapsedMs=" + watch.ElapsedMilliseconds + " (staged models, if any, activate next launch)");
                    else EnqueueLog(true, "[HFFMomo.ModelBootstrap] background check finished with exit=" + process.ExitCode + " elapsedMs=" + watch.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                EnqueueLog(true, "[HFFMomo.ModelBootstrap] background exception: " + ex.Message);
            }
        }
    }
}
