using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace HFFMomo.Extension
{
    // Startup model bootstrap: runs Deploy-HFFMomoModels.ps1 shipped inside the extension package
    // (or the legacy game\HFFMomo copy). The script uses Gitee-first mirrors, SHA-256 checks
    // and an on-disk cache; already valid models are never downloaded again.
    // Never throws into the host startup path.
    internal static class ExtensionModelInstaller
    {
        private static int started;

        public static void EnsureModels(string gameRoot, string extensionDir, Action<string> info, Action<string> warn)
        {
            if (Interlocked.Exchange(ref started, 1) != 0) return;
            try
            {
                if (Environment.GetEnvironmentVariable("HFFMOMO_SKIP_MODEL_BOOTSTRAP") == "1")
                {
                    warn("[HFFMomo.ModelBootstrap] skipped by HFFMOMO_SKIP_MODEL_BOOTSTRAP=1");
                    return;
                }
                if (string.IsNullOrEmpty(gameRoot)) { warn("[HFFMomo.ModelBootstrap] gameRoot is empty"); return; }
                gameRoot = Path.GetFullPath(gameRoot);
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
                    { if (e.Data != null) { lock (stdOut) { stdOut.AppendLine(e.Data); } } };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    { if (e.Data != null) { lock (stdErr) { stdErr.AppendLine(e.Data); } } };
                    info("[HFFMomo.ModelBootstrap] checking/updating models from repository catalog; gameRoot=" + gameRoot + " script=" + script);
                    if (!process.Start()) { warn("[HFFMomo.ModelBootstrap] could not start PowerShell"); return; }
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    const int timeoutMs = 600000;
                    if (!process.WaitForExit(timeoutMs))
                    {
                        try { process.Kill(); } catch { }
                        warn("[HFFMomo.ModelBootstrap] timed out after " + timeoutMs + " ms; killed bootstrap process");
                        return;
                    }
                    process.WaitForExit();
                    watch.Stop();
                    string outText; lock (stdOut) { outText = stdOut.ToString(); }
                    string errText; lock (stdErr) { errText = stdErr.ToString(); }
                    string[] splitter = new string[] { "\r\n", "\n" };
                    foreach (string line in outText.Split(splitter, StringSplitOptions.RemoveEmptyEntries))
                    { string trimmed = line.TrimEnd(); if (trimmed.Length > 0) info("[HFFMomo.ModelBootstrap] " + trimmed); }
                    foreach (string line in errText.Split(splitter, StringSplitOptions.RemoveEmptyEntries))
                    { string trimmed = line.TrimEnd(); if (trimmed.Length > 0) warn("[HFFMomo.ModelBootstrap.stderr] " + trimmed); }
                    if (process.ExitCode == 0) info("[HFFMomo.ModelBootstrap] finished ok exit=0 elapsedMs=" + watch.ElapsedMilliseconds);
                    else warn("[HFFMomo.ModelBootstrap] finished with exit=" + process.ExitCode + " elapsedMs=" + watch.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                warn("[HFFMomo.ModelBootstrap] exception: " + ex.Message);
            }
        }
    }
}