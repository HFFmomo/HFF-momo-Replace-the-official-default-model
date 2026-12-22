using System;
using System.IO;
using System.Reflection;

// Doorstop bootstrap used by BepInEx's winhttp.dll (target_assembly -> this DLL).
// It invokes the stock BepInEx 5 preloader and the pre-existing YxMod Doorstop entrypoint
// in the same AppDomain, so YxMod keeps working without replacing YxModDll.dll.
namespace Doorstop
{
    public static class Entrypoint
    {
        private static readonly object Sync = new object();

        private static void AppendLog(string root, string message)
        {
            try
            {
                string dir = Path.Combine(root, "BepInEx");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "HFFMomoChain.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
            catch { }
        }

        private static bool InvokeEntry(string root, string assemblyPath, string label)
        {
            try
            {
                AppendLog(root, label + ": loading " + assemblyPath);
                Assembly asm = Assembly.LoadFrom(assemblyPath);
                Type ep = asm.GetType("Doorstop.Entrypoint", false);
                MethodInfo start = null;
                if (ep != null)
                    start = ep.GetMethod("Start", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (start == null && label == "BepInEx")
                {
                    // BepInEx 5.4.21's preloader has no Doorstop.Entrypoint shim; Doorstop 4 used this public entry directly.
                    // Doorstop 5 only launches the target DLL. Provide the path variables that
                    // the older BepInEx preloader expects and populate its cached EnvVars.
                    string managed = Path.Combine(root, "Human_Data");
                    managed = Path.Combine(managed, "Managed");
                    string coreDir = Path.GetDirectoryName(assemblyPath);
                    string[] names = { "DOORSTOP_INVOKE_DLL_PATH", "DOORSTOP_PROCESS_PATH", "DOORSTOP_MANAGED_FOLDER_DIR", "DOORSTOP_DLL_SEARCH_DIRS" };
                    string[] values = { assemblyPath, Path.Combine(root, "Human.exe"), managed, coreDir + ";" + managed + ";" + root };
                    for (int i = 0; i < names.Length; i++)
                    {
                        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(names[i])))
                            Environment.SetEnvironmentVariable(names[i], values[i]);
                        AppendLog(root, "env " + names[i] + "=" + Environment.GetEnvironmentVariable(names[i]));
                    }
                    Type envVars = asm.GetType("BepInEx.Preloader.EnvVars", false);
                    if (envVars != null)
                    {
                        MethodInfo load = envVars.GetMethod("LoadVars", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (load != null) load.Invoke(null, null);
                    }
                    Type runner = asm.GetType("BepInEx.Preloader.PreloaderRunner", false);
                    if (runner != null)
                        start = runner.GetMethod("PreloaderPreMain", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                }
                if (start == null) { AppendLog(root, label + ": managed entry point not found"); return false; }
                start.Invoke(null, null);
                AppendLog(root, label + ": entry " + start.DeclaringType.FullName + "." + start.Name + " returned");
                return true;
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                AppendLog(root, label + ": FAILED " + inner);
                return false;
            }
        }

        public static void Start()
        {
            lock (Sync)
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                AppendLog(root, "Chain bootstrap start");
                // BepInEx MUST run before YxMod. YxMod's Doorstop.Entrypoint.Start touches
                // UnityEngine.SceneManagement.SceneManager, which loads UnityEngine.CoreModule
                // immediately. If that happens before BepInEx's preloader patches assemblies,
                // BepInEx skips CoreModule as 'loaded too early', never patches Application..cctor,
                // never starts the chainloader, and the game stays white-screened.
                // BepInEx 5's preloader only needs mscorlib/System.IO/Reflection; it finishes by
                // Assembly.Load(byte[]) of every patched assembly (including UnityEngine.CoreModule),
                // so touching SceneManager afterwards binds to the already-patched in-memory image.
                int preUnity = 0;
                Assembly[] loadedBefore = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loadedBefore.Length; i++)
                {
                    string an = loadedBefore[i].GetName().Name;
                    if (an.StartsWith("UnityEngine", StringComparison.Ordinal) || an.StartsWith("UnityEditor", StringComparison.Ordinal)) preUnity++;
                }
                AppendLog(root, "UnityEngine assemblies loaded before BepInEx preloader: " + preUnity);
                bool bep = InvokeEntry(root, Path.Combine(root, Path.Combine("BepInEx", Path.Combine("core", "BepInEx.Preloader.dll"))), "BepInEx");
                bool yx = false;
                if (bep)
                {
                    AppendLog(root, "BepInEx preloader returned; starting YxMod Doorstop entrypoint");
                    yx = InvokeEntry(root, Path.Combine(root, "YxModDll.dll"), "YxMod");
                }
                else
                {
                    // BepInEx failed before loading any UnityEngine assembly: keep YxMod usable.
                    AppendLog(root, "BepInEx preloader failed; falling back to YxMod-only startup");
                    yx = InvokeEntry(root, Path.Combine(root, "YxModDll.dll"), "YxMod");
                }
                AppendLog(root, "Chain bootstrap done bepinex=" + bep + " yx=" + yx);
            }
        }
    }
}
