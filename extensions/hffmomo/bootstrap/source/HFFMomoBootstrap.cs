using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using YxModDll.Extensions;

namespace HFFMomo.Bootstrap
{
    // Fixed outer entry shipped to YxMod. It never changes after 2.0.0;
    // all functional code lives in the versioned inner runtime loaded below.
    public sealed class HFFMomoBootstrap : IYxExtension
    {
        public const string BootstrapVersion = "2.0.0";
        private const int UpdaterTimeoutMs = 900000;
        private IYxExtension runtime;
        private Action<string> info;
        private Action<string> warn;

        public void Initialize(YxExtensionContext ctx)
        {
            if (ctx == null) throw new ArgumentNullException("ctx");
            info = delegate(string m) { ctx.Info("[HFFMomo.Bootstrap] " + m); };
            warn = delegate(string m) { ctx.Warn("[HFFMomo.Bootstrap] " + m); };
            info("starting version=" + BootstrapVersion + " gameRoot=" + ctx.GameRoot + " dir=" + ctx.ExtensionDirectory);
            RunUpdater(ctx);
            LoadAndStartRuntime(ctx);
        }

        private void RunUpdater(YxExtensionContext ctx)
        {
            string helper = Path.Combine(ctx.ExtensionDirectory, "HFFMomo.Updater.exe");
            if (!File.Exists(helper))
            {
                warn("updater helper not found: " + helper + "; trying local runtime");
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = helper;
                psi.Arguments = "--game \"" + ctx.GameRoot.Replace("\"", "") + "\" --bootstrap-version " + BootstrapVersion;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WorkingDirectory = ctx.GameRoot;
                using (Process p = Process.Start(psi))
                {
                    if (p == null) { warn("updater helper failed to start; trying local runtime"); return; }
                    if (!p.WaitForExit(UpdaterTimeoutMs))
                    {
                        warn("updater helper timed out after " + UpdaterTimeoutMs + " ms; killing it");
                        try { p.Kill(); } catch { }
                        return;
                    }
                    info("updater helper exited code=" + p.ExitCode + " (log: " + Path.Combine(ctx.GameRoot, "HFFMomo", "Runtime", "bootstrap.log") + ")");
                }
            }
            catch (Exception ex)
            {
                warn("updater helper launch failed: " + ex.Message + "; trying local runtime");
            }
        }

        private void LoadAndStartRuntime(YxExtensionContext ctx)
        {
            string runtimeRoot = Path.Combine(Path.Combine(ctx.GameRoot, "HFFMomo"), "Runtime");
            string statePath = Path.Combine(runtimeRoot, "state.json");
            string activeVersion = null, relDir = null, packageSha = null;
            if (File.Exists(statePath))
            {
                try
                {
                    string text = File.ReadAllText(statePath);
                    activeVersion = ExtractJsonString(text, "activeVersion");
                    relDir = ExtractJsonString(text, "dir");
                    packageSha = ExtractJsonString(text, "packageSha256");
                }
                catch (Exception ex) { warn("cannot read runtime state: " + ex.Message); }
            }
            if (string.IsNullOrEmpty(activeVersion) || string.IsNullOrEmpty(relDir))
                throw new InvalidOperationException("No active HFFMomo runtime is installed (HFFMomo/Runtime/state.json missing or invalid). See HFFMomo/Runtime/bootstrap.log");
            string rootFull = Path.GetFullPath(runtimeRoot) + Path.DirectorySeparatorChar;
            string runtimeDir = Path.GetFullPath(Path.Combine(runtimeRoot, relDir));
            if (!runtimeDir.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Invalid runtime directory in state.json: " + relDir);
            string entryAssembly = "HFFMomo.Runtime.dll";
            string entryType = "HFFMomo.Extension.HFFMomoExtension";
            string runtimeInfoPath = Path.Combine(runtimeDir, "runtime.json");
            if (File.Exists(runtimeInfoPath))
            {
                try
                {
                    string mi = File.ReadAllText(runtimeInfoPath);
                    string ea = ExtractJsonString(mi, "entryAssembly");
                    string et = ExtractJsonString(mi, "entryType");
                    if (!string.IsNullOrEmpty(ea)) entryAssembly = ea;
                    if (!string.IsNullOrEmpty(et)) entryType = et;
                }
                catch (Exception ex) { warn("cannot read runtime.json: " + ex.Message); }
            }
            string dllPath = Path.GetFullPath(Path.Combine(runtimeDir, entryAssembly));
            if (!dllPath.StartsWith(runtimeDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Invalid runtime entry assembly path: " + entryAssembly);
            if (!File.Exists(dllPath)) throw new InvalidOperationException("Runtime assembly missing: " + dllPath);
            info("loading runtime version=" + activeVersion + " sha256=" + packageSha + " dir=" + runtimeDir);
            Assembly asm = Assembly.LoadFrom(dllPath);
            Type type = asm.GetType(entryType, true);
            object instance = Activator.CreateInstance(type);
            IYxExtension ext = instance as IYxExtension;
            if (ext == null) throw new InvalidOperationException("Runtime entry does not implement IYxExtension: " + entryType);
            Action<string> rInfo = delegate(string m) { ctx.Info("[HFFMomo.Runtime] " + m); };
            Action<string> rWarn = delegate(string m) { ctx.Warn("[HFFMomo.Runtime] " + m); };
            Action<string> rError = delegate(string m) { ctx.Error("[HFFMomo.Runtime] " + m); };
            // Re-target the runtime at its own version directory so Deploy-HFFMomoModels.ps1
            // and all future resources always come from the active runtime package.
            YxExtensionContext runtimeCtx = new YxExtensionContext(ctx.ApiVersion, ctx.ExtensionId, activeVersion, ctx.GameRoot, runtimeDir, ctx.ExtensionDataDirectory, ctx.HostVersion, rInfo, rWarn, rError);
            ext.Initialize(runtimeCtx);
            runtime = ext;
            info("runtime ready version=" + activeVersion);
        }

        public void Shutdown()
        {
            try
            {
                if (runtime != null)
                {
                    if (info != null) info("shutting down runtime");
                    runtime.Shutdown();
                }
            }
            catch (Exception ex) { if (warn != null) warn("runtime shutdown failed: " + ex.Message); }
            finally { runtime = null; }
        }

        private static string ExtractJsonString(string text, string key)
        {
            Match m = Regex.Match(text, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!m.Success) return null;
            return Regex.Unescape(m.Groups[1].Value);
        }
    }
}