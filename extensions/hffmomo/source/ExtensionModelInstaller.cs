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
    // Model bootstrap / on-demand downloads. Startup syncs ONLY the required Kipfel model. All other
    // catalog models are listed by ModelDownloadCard and are staged only after the player clicks Download.
    // Heavy work (catalog HTTP requests, SHA-256 checks and model downloads) runs on one serialized
    // background thread and writes hash-verified models into HFFMomo\ModelStaging. The next launch
    // applies staged models with a local directory swap BEFORE the game loads its workshops; live
    // Models\<id>\data is never hot-overwritten. Never throws into the host startup path.
    internal static class ExtensionModelInstaller
    {
        private const string StartupModelId = "HFFChar_Kipfel_v01";
        private static int started;
        private static volatile bool stopping;
        private static Thread worker;
        private static string modelStatusFile;
        private static string workerPowershell;
        private static string workerGameRoot;
        private static string workerScript;
        private static AutoResetEvent jobSignal;
        private static readonly object queueLock = new object();
        private static readonly Queue<ModelJob> pendingJobs = new Queue<ModelJob>();
        private static readonly Dictionary<string, string> jobStates = new Dictionary<string, string>();

        private sealed class ModelJob
        {
            public string Models;
            public string[] Ids;
            public string Source;
            public bool Strict;
            public bool IsStartup;
        }

        // Path of the TSV snapshot written by Deploy-HFFMomoModels.ps1 after each background job.
        public static string ModelStatusFile { get { return modelStatusFile; } }

        // null / "queued" / "downloading" / "ok" / "failed". Thread-safe; UI only reads this.
        public static string GetModelJobState(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (queueLock)
            {
                string state;
                if (jobStates.TryGetValue(id.ToLowerInvariant(), out state)) return state;
                return null;
            }
        }

        // Called on the Unity main thread by ModelDownloadCard. Only queues; the worker performs the download.
        public static bool RequestModelDownload(string id)
        {
            if (string.IsNullOrEmpty(id) || !IsSafeId(id)) return false;
            int waiting = 0;
            lock (queueLock)
            {
                if (stopping || jobSignal == null || worker == null || !worker.IsAlive) return false;
                if (string.Equals(id, StartupModelId, StringComparison.OrdinalIgnoreCase)) return false;
                string key = id.ToLowerInvariant();
                string existing;
                if (jobStates.TryGetValue(key, out existing) && (existing == "queued" || existing == "downloading")) return false;
                jobStates[key] = "queued";
                pendingJobs.Enqueue(new ModelJob { Models = id, Ids = new string[] { id }, Source = "menu-card", Strict = true, IsStartup = false });
                waiting = pendingJobs.Count;
            }
            AutoResetEvent signal = jobSignal;
            if (signal != null) signal.Set();
            EnqueueLog(false, "[HFFMomo.ModelBootstrap] on-demand download queued model=" + id + " (queue=" + waiting + "; staged only, active next launch)");
            return true;
        }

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
                modelStatusFile = Path.Combine(Path.Combine(Path.Combine(gameRoot, "HFFMomo"), "ModelStaging"), "model-status.tsv");
                // The previous session's snapshot is stale as soon as staging is applied. Let the
                // menu card show its loading state until the startup job writes a fresh snapshot.
                try { if (File.Exists(modelStatusFile)) File.Delete(modelStatusFile); } catch { }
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
                workerPowershell = powershell;
                workerGameRoot = gameRoot;
                workerScript = script;
                jobSignal = new AutoResetEvent(false);
                lock (queueLock)
                {
                    pendingJobs.Clear();
                    jobStates.Clear();
                    pendingJobs.Enqueue(new ModelJob { Models = StartupModelId, Ids = new string[] { StartupModelId }, Source = "startup", Strict = false, IsStartup = true });
                    jobStates[StartupModelId.ToLowerInvariant()] = "queued";
                }
                info("[HFFMomo.ModelBootstrap] local staged models applied; starting background sync for Kipfel only (no optional models are auto-downloaded; choose others from the menu card). Game loading is not blocked; new models activate on next launch.");
                worker = new Thread(WorkerLoop);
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
            AutoResetEvent signal = jobSignal;
            if (signal != null) { try { signal.Set(); } catch { } }
            if (worker != null && worker.IsAlive && !worker.Join(750))
                logWarn("[HFFMomo.ModelBootstrap] staging worker still stopping");
            PumpLogs();
        }

        private static string GetJobLogPath(ModelJob job)
        {
            string staging = Path.Combine(Path.Combine(workerGameRoot, "HFFMomo"), "ModelStaging");
            return job.IsStartup ? Path.Combine(staging, "download.log") : Path.Combine(staging, "download-" + job.Models + ".log");
        }

        private static void WorkerLoop()
        {
            const string prefix = "[HFFMomo.ModelBootstrap] ";
            while (!stopping)
            {
                ModelJob job = null;
                lock (queueLock)
                {
                    if (pendingJobs.Count > 0) job = pendingJobs.Dequeue();
                }
                if (job == null)
                {
                    AutoResetEvent signal = jobSignal;
                    if (signal == null) break;
                    signal.WaitOne(250);
                    continue;
                }
                if (stopping) break;
                if (job.Ids != null)
                {
                    lock (queueLock)
                    {
                        for (int i = 0; i < job.Ids.Length; i++) jobStates[job.Ids[i].ToLowerInvariant()] = "downloading";
                    }
                }
                EnqueueLog(false, prefix + "background job start source=" + job.Source + " models=" + job.Models + " strict=" + (job.Strict ? "true" : "false"));
                Stopwatch total = Stopwatch.StartNew();
                int code = RunJob(job);
                string result = code == 0 ? "ok" : "failed";
                if (job.Ids != null)
                {
                    lock (queueLock)
                    {
                        for (int i = 0; i < job.Ids.Length; i++) jobStates[job.Ids[i].ToLowerInvariant()] = result;
                    }
                }
                string label = job.IsStartup ? "Kipfel-only startup check" : "on-demand download";
                EnqueueLog(code != 0, prefix + "background " + label + " finished model=" + job.Models + " exit=" + code + " elapsedMs=" + total.ElapsedMilliseconds + " log=" + GetJobLogPath(job));
            }
        }

        private static int RunJob(ModelJob job)
        {
            const int timeoutMs = 600000;
            const string prefix = "[HFFMomo.ModelBootstrap] ";
            string staging = Path.Combine(Path.Combine(workerGameRoot, "HFFMomo"), "ModelStaging");
            string log = GetJobLogPath(job);
            try
            {
                if (stopping) return -1;
                Directory.CreateDirectory(staging);
                // Gate the script on stdin until PowerShell belongs to our Job. Its curl
                // children inherit the Job, but never inherit Mono stdout/stderr pipes.
                ProcessStartInfo psi = new ProcessStartInfo(workerPowershell);
                psi.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \""
                    + "if ([Console]::ReadLine() -ne 'start') { exit 1 }; "
                    + "$extra=@{}; if ($env:HFFMOMO_STRICT -eq '1') { $extra['FailOnOptionalError']=$true }; "
                    + "& $env:HFFMOMO_SCRIPT -GameDir $env:HFFMOMO_ROOT -Models $env:HFFMOMO_MODELS "
                    + "-StageDir $env:HFFMOMO_STAGE -StatusFile $env:HFFMOMO_STATUS @extra *> $env:HFFMOMO_LOG; exit $LASTEXITCODE\"";
                psi.WorkingDirectory = workerGameRoot;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.EnvironmentVariables["HFFMOMO_SCRIPT"] = workerScript;
                psi.EnvironmentVariables["HFFMOMO_ROOT"] = workerGameRoot;
                psi.EnvironmentVariables["HFFMOMO_STAGE"] = staging;
                psi.EnvironmentVariables["HFFMOMO_LOG"] = log;
                psi.EnvironmentVariables["HFFMOMO_MODELS"] = job.Models;
                psi.EnvironmentVariables["HFFMOMO_STATUS"] = modelStatusFile;
                psi.EnvironmentVariables["HFFMOMO_STRICT"] = job.Strict ? "1" : "0";

                Stopwatch watch = Stopwatch.StartNew();
                using (SafeFileHandle jobHandle = CreateJobObject(IntPtr.Zero, null))
                using (Process process = new Process())
                {
                    if (jobHandle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                    process.StartInfo = psi;
                    if (stopping) return -1;
                    if (!process.Start()) throw new InvalidOperationException("PowerShell did not start");
                    if (!AssignProcessToJobObject(jobHandle, process.Handle))
                    {
                        int error = Marshal.GetLastWin32Error();
                        process.StandardInput.Close();
                        throw new Win32Exception(error);
                    }
                    try
                    {
                        if (stopping) return -1;
                        using (StreamWriter input = process.StandardInput) input.WriteLine("start");
                        bool timedOut = false;
                        while (!process.WaitForExit(100))
                        {
                            if (stopping) return -1;
                            if (watch.ElapsedMilliseconds >= timeoutMs)
                            {
                                EnqueueLog(true, prefix + "background job " + job.Source + " model=" + job.Models + " timed out after " + timeoutMs + " ms");
                                timedOut = true;
                                break;
                            }
                        }
                        if (timedOut) return -1;
                        return process.ExitCode;
                    }
                    finally
                    {
                        // Also reap descendants left behind after an early PowerShell exit.
                        if (!TerminateJobObject(jobHandle, 1))
                            EnqueueLog(true, prefix + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                    }
                }
            }
            catch (Exception ex)
            {
                EnqueueLog(true, prefix + "background exception: " + ex.Message);
                return -1;
            }
        }
    }
}
