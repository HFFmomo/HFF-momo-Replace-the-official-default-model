using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using YxModDll.Extensions;

namespace HFFMomo.Bootstrap
{
    public sealed class HFFMomoBootstrap : IYxExtension
    {
        public const string BootstrapVersion = "2.0.1";
        private static readonly Version BundledVersion = new Version(2, 0, 8);
        private Process updater;
        private IYxExtension runtime;
        private Action<string> info;
        private Action<string> warn;

        public void Initialize(YxExtensionContext ctx)
        {
            if (ctx == null) throw new ArgumentNullException("ctx");
            info = delegate(string m) { ctx.Info("[HFFMomo.Bootstrap] " + m); };
            warn = delegate(string m) { ctx.Warn("[HFFMomo.Bootstrap] " + m); };
            info("starting version=" + BootstrapVersion + " gameRoot=" + ctx.GameRoot + " dir=" + ctx.ExtensionDirectory);
            LoadAndStartRuntime(ctx);
            RunUpdater(ctx);
        }

        private void RunUpdater(YxExtensionContext ctx)
        {
            string helper = Path.Combine(ctx.ExtensionDirectory, "HFFMomo.Updater.exe");
            if (!File.Exists(helper))
            {
                warn("updater helper not found: " + helper + "; keeping current runtime");
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = helper;
                psi.Arguments = "--headless --game \"" + ctx.GameRoot.Replace("\"", "") + "\" --bootstrap-version " + BootstrapVersion;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WorkingDirectory = ctx.GameRoot;
                // The current assembly stays loaded. The updater only stages the next start.
                updater = Process.Start(psi);
                if (updater == null) warn("updater helper failed to start");
            }
            catch (Exception ex)
            {
                warn("updater helper launch failed: " + ex.Message + "; keeping current runtime");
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
            string runtimeDir = null;
            Version installed;
            if (!string.IsNullOrEmpty(relDir) && Version.TryParse(activeVersion, out installed)
                && installed >= BundledVersion)
            {
                string rootFull = Path.GetFullPath(runtimeRoot) + Path.DirectorySeparatorChar;
                string candidate = Path.GetFullPath(Path.Combine(runtimeRoot, relDir));
                if (candidate.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)
                    && File.Exists(Path.Combine(candidate, "HFFMomo.Runtime.dll")))
                    runtimeDir = candidate;
            }
            if (runtimeDir == null)
            {
                runtimeDir = Path.Combine(ctx.ExtensionDirectory, "runtime");
                activeVersion = BundledVersion.ToString();
                packageSha = "bundled";
            }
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
            finally
            {
                runtime = null;
                if (updater != null)
                {
                    try { if (!updater.HasExited) updater.Kill(); }
                    catch (InvalidOperationException) { } // It exited between the check and Kill.
                    finally { updater.Dispose(); updater = null; }
                }
            }
        }

        private static string ExtractJsonString(string text, string key)
        {
            Match m = Regex.Match(text, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!m.Success) return null;
            return Regex.Unescape(m.Groups[1].Value);
        }
    }
}