using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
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
        private static volatile bool stopping;
        private static Thread worker;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(SafeFileHandle job, uint exitCode);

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
                string finalGameRoot = gameRoot;
                info("[HFFMomo.ModelBootstrap] local staged models applied; starting background check/download (does not block game loading); new models activate on next launch");
                worker = new Thread(delegate() { RunOnWorker(powershell, finalGameRoot, script); });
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

        public static void Shutdown()
        {
            stopping = true;
            if (worker != null && worker.IsAlive && !worker.Join(750))
                logWarn("[HFFMomo.ModelBootstrap] staging worker still stopping");
            PumpLogs();
        }

        private static void RunOnWorker(string powershell, string gameRoot, string script)
        {
            const int timeoutMs = 600000;
            const string prefix = "[HFFMomo.ModelBootstrap] ";
            string staging = Path.Combine(gameRoot, "HFFMomo", "ModelStaging");
            string log = Path.Combine(staging, "download.log");
            try
            {
                if (stopping) return;
                Directory.CreateDirectory(staging);
                // Gate the script on stdin until PowerShell belongs to our Job. Its curl
                // children inherit the Job, but never inherit Mono stdout/stderr pipes.
                ProcessStartInfo psi = new ProcessStartInfo(powershell);
                psi.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \""
                    + "if ([Console]::ReadLine() -ne 'start') { exit 1 }; "
                    + "& $env:HFFMOMO_SCRIPT -GameDir $env:HFFMOMO_ROOT -Models all "
                    + "-StageDir $env:HFFMOMO_STAGE *> $env:HFFMOMO_LOG; exit $LASTEXITCODE\"";
                psi.WorkingDirectory = gameRoot;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.EnvironmentVariables["HFFMOMO_SCRIPT"] = script;
                psi.EnvironmentVariables["HFFMOMO_ROOT"] = gameRoot;
                psi.EnvironmentVariables["HFFMOMO_STAGE"] = staging;
                psi.EnvironmentVariables["HFFMOMO_LOG"] = log;

                Stopwatch watch = Stopwatch.StartNew();
                using (SafeFileHandle job = CreateJobObject(IntPtr.Zero, null))
                using (Process process = new Process())
                {
                    if (job.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                    process.StartInfo = psi;
                    if (stopping) return;
                    if (!process.Start()) throw new InvalidOperationException("PowerShell did not start");
                    if (!AssignProcessToJobObject(job, process.Handle))
                    {
                        int error = Marshal.GetLastWin32Error();
                        process.StandardInput.Close();
                        throw new Win32Exception(error);
                    }
                    try
                    {
                        if (stopping) return;
                        using (StreamWriter input = process.StandardInput) input.WriteLine("start");
                        while (!process.WaitForExit(100))
                        {
                            if (stopping) return;
                            if (watch.ElapsedMilliseconds >= timeoutMs)
                            {
                                EnqueueLog(true, prefix + "background bootstrap timed out after " + timeoutMs + " ms");
                                return;
                            }
                        }
                        int code = process.ExitCode;
                        EnqueueLog(code != 0, prefix + "background check finished exit=" + code
                            + " elapsedMs=" + watch.ElapsedMilliseconds + " log=" + log);
                    }
                    finally
                    {
                        // Also reap descendants left behind after an early PowerShell exit.
                        if (!TerminateJobObject(job, 1))
                            EnqueueLog(true, prefix + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                    }
                }
            }
            catch (Exception ex)
            {
                EnqueueLog(true, prefix + "background exception: " + ex.Message);
            }
        }
    }
}
