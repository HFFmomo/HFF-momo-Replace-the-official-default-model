using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEngine;

namespace HFFHairPatch
{
    // Called once from the patched App.Awake on every game start.
    // Starts the external auto-update helper hidden in the background; the helper
    // checks the repository manifest, stages changed files, waits for this game
    // process to exit and then applies them for the next launch. Network or helper
    // failures are swallowed so they can never block game startup.
    public static class AutoUpdateHook
    {
        private static int started;

        public static void EnsureStarted()
        {
            if (Interlocked.Exchange(ref started, 1) != 0) return;
            try
            {
                if (Environment.GetEnvironmentVariable("HFFMOMO_DISABLE_AUTOUPDATE") == "1")
                {
                    UnityEngine.Debug.Log("[HFFHairPatch] Auto-update helper disabled by HFFMOMO_DISABLE_AUTOUPDATE");
                    return;
                }
                string dataPath = Application.dataPath;
                if (string.IsNullOrEmpty(dataPath))
                {
                    UnityEngine.Debug.LogWarning("[HFFHairPatch] Auto-update skipped: Application.dataPath is empty");
                    return;
                }
                string managedDir = Path.Combine(dataPath, "Managed");
                string updaterDir = Path.Combine(managedDir, "HFFMomo");
                string updaterExe = Path.Combine(updaterDir, "HFFMomoUpdater.exe");
                if (!File.Exists(updaterExe))
                {
                    UnityEngine.Debug.Log("[HFFHairPatch] Auto-update helper not installed; skipped");
                    return;
                }
                string gameRoot = Path.GetDirectoryName(dataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                int gamePid = Process.GetCurrentProcess().Id;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = updaterExe;
                psi.Arguments = "--game-pid " + gamePid + " --game-dir \"" + gameRoot + "\"";
                psi.WorkingDirectory = updaterDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process helper = Process.Start(psi);
                UnityEngine.Debug.Log("[HFFHairPatch] Auto-update helper started pid=" + (helper != null ? helper.Id : -1) + " for game pid=" + gamePid);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[HFFHairPatch] Auto-update helper launch failed: " + ex);
            }
        }
    }
}
