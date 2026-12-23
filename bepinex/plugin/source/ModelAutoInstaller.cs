using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using BepInEx.Logging;

namespace HFFMomo.BepInEx
{
    // Startup model bootstrap: runs HFFMomo\Deploy-HFFMomoModels.ps1.
    // The script reads the remote catalog from the HFFmomo repository, verifies
    // SHA256 and installs/updates only what is missing. Existing valid models
    // are untouched. This never throws into the game's startup path.
    internal static class ModelAutoInstaller
    {
        private static int started;

        public static void EnsureModels(ManualLogSource log)
        {
            if (Interlocked.Exchange(ref started, 1) != 0) return;
            try
            {
                if (Environment.GetEnvironmentVariable("HFFMOMO_SKIP_MODEL_BOOTSTRAP") == "1")
                {
                    log.LogInfo("[HFFMomo.ModelBootstrap] skipped by HFFMOMO_SKIP_MODEL_BOOTSTRAP=1");
                    return;
                }
                string assemblyPath = typeof(ModelAutoInstaller).Assembly.Location;
                string asmDir = Path.GetDirectoryName(assemblyPath);
                if (string.IsNullOrEmpty(asmDir)) { log.LogWarning("[HFFMomo.ModelBootstrap] cannot resolve plugin directory"); return; }
                string gameRoot = Path.GetFullPath(Path.Combine(asmDir, "..", ".."));
                string script = Path.Combine(gameRoot, Path.Combine("HFFMomo", "Deploy-HFFMomoModels.ps1"));
                if (!File.Exists(script))
                {
                    log.LogWarning("[HFFMomo.ModelBootstrap] script not found: " + script);
                    return;
                }
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string powershell = Path.Combine(sysDir, Path.Combine("WindowsPowerShell", Path.Combine("v1.0", "powershell.exe")));
                if (!File.Exists(powershell))
                {
                    log.LogWarning("[HFFMomo.ModelBootstrap] Windows PowerShell not found: " + powershell);
                    return;
                }
                string arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" -GameDir \"" + gameRoot + "\" -Models all";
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
                    {
                        if (e.Data != null) { lock (stdOut) { stdOut.AppendLine(e.Data); } }
                    };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) { lock (stdErr) { stdErr.AppendLine(e.Data); } }
                    };
                    log.LogInfo("[HFFMomo.ModelBootstrap] checking/updating models from repository catalog; gameRoot=" + gameRoot);
                    if (!process.Start())
                    {
                        log.LogWarning("[HFFMomo.ModelBootstrap] could not start PowerShell");
                        return;
                    }
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    const int timeoutMs = 600000;
                    if (!process.WaitForExit(timeoutMs))
                    {
                        try { process.Kill(); } catch { }
                        log.LogWarning("[HFFMomo.ModelBootstrap] timed out after " + timeoutMs + " ms; killed bootstrap process");
                        return;
                    }
                    process.WaitForExit();
                    watch.Stop();
                    string outText; lock (stdOut) { outText = stdOut.ToString(); }
                    string errText; lock (stdErr) { errText = stdErr.ToString(); }
                    string[] splitter = new string[] { "\r\n", "\n" };
                    foreach (string line in outText.Split(splitter, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string trimmed = line.TrimEnd();
                        if (trimmed.Length > 0) log.LogInfo("[HFFMomo.ModelBootstrap] " + trimmed);
                    }
                    foreach (string line in errText.Split(splitter, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string trimmed = line.TrimEnd();
                        if (trimmed.Length > 0) log.LogWarning("[HFFMomo.ModelBootstrap.stderr] " + trimmed);
                    }
                    if (process.ExitCode == 0) log.LogInfo("[HFFMomo.ModelBootstrap] finished ok exit=0 elapsedMs=" + watch.ElapsedMilliseconds);
                    else log.LogWarning("[HFFMomo.ModelBootstrap] finished with exit=" + process.ExitCode + " elapsedMs=" + watch.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                log.LogWarning("[HFFMomo.ModelBootstrap] exception: " + ex.Message);
            }
        }
    }
}