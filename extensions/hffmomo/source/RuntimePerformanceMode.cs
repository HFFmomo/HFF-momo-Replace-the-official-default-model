using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace HFFHairPatch
{
    // Local-only performance preference. Stopping physics does not uninstall or disable anything:
    // models keep updating, the base skeleton still follows the ragdoll, and hair/tail simply stay
    // rigid with the head/body until the player turns the solvers back on.
    public static class RuntimePerformanceMode
    {
        private static bool physicsEnabled = true;
        private static bool guideHintDisabled = false;
        private static bool initialized;
        private static string settingsFile;
        private static int version = 1;

        public static bool PhysicsEnabled { get { return physicsEnabled; } }
        // Persistent "不再提示": hides the menu guide card from then on (stored locally only).
        public static bool GuideHintDisabled { get { return guideHintDisabled; } }
        // Incremented on every toggle so live RamuneDrivers can invalidate old solver state on resume.
        public static int Version { get { return version; } }
        public static string SettingsFile { get { return settingsFile; } }

        public static void Initialize(string gameRoot)
        {
            if (initialized) return;
            initialized = true;
            physicsEnabled = true;
            guideHintDisabled = false;
            try
            {
                string root = gameRoot;
                if (string.IsNullOrEmpty(root)) root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                settingsFile = Path.Combine(Path.Combine(root, "HFFMomo"), "runtime-settings.json");
                if (File.Exists(settingsFile))
                {
                    string text = File.ReadAllText(settingsFile, Encoding.UTF8);
                    string compact = text.Replace(" ", "").Replace("\t", "").Replace("\r", "").Replace("\n", "");
                    if (compact.IndexOf("\"physicsEnabled\":false", StringComparison.OrdinalIgnoreCase) >= 0) physicsEnabled = false;
                    else if (compact.IndexOf("\"physicsEnabled\":true", StringComparison.OrdinalIgnoreCase) >= 0) physicsEnabled = true;
                    if (compact.IndexOf("\"guideHintDisabled\":true", StringComparison.OrdinalIgnoreCase) >= 0) guideHintDisabled = true;
                }
                Debug.Log("[HFFMomo.Performance] settings loaded: physicsEnabled=" + (physicsEnabled ? "true" : "false") + " guideHintDisabled=" + (guideHintDisabled ? "true" : "false") + " file=" + settingsFile);
            }
            catch (Exception ex)
            {
                physicsEnabled = true;
                guideHintDisabled = false;
                Debug.LogWarning("[HFFMomo.Performance] settings load failed, keeping physics enabled and guide hint enabled: " + ex.Message);
            }
        }

        public static bool TogglePhysics(string source)
        {
            SetPhysicsEnabled(!physicsEnabled, source);
            return physicsEnabled;
        }

        public static void SetPhysicsEnabled(bool enabled, string source)
        {
            bool changed = enabled != physicsEnabled;
            physicsEnabled = enabled;
            if (changed) version++;
            Save();
            Debug.Log("[HFFMomo.Performance] physics " + (physicsEnabled ? "RESUMED" : "PAUSED") + " source=" + (source ?? "unknown") + " changed=" + (changed ? "true" : "false") + " version=" + version + " (hair/tail solvers " + (physicsEnabled ? "running" : "skipped; workers idle; base skeleton still active") + ") file=" + settingsFile);
        }

        // Player clicked "不再提示" on the menu guide card. Local-only and persistent; does not
        // touch physicsEnabled, F11, model updates, synchronization or any model files.
        public static void DismissGuideHint(string source)
        {
            if (guideHintDisabled) return;
            guideHintDisabled = true;
            bool saved = Save();
            Debug.Log("[HFFMomo.Performance] guide hint dismissed source=" + (source ?? "unknown") + " (card will not show again; saved=" + (saved ? "true" : "false") + ") file=" + settingsFile);
        }

        private static bool Save()
        {
            try
            {
                if (string.IsNullOrEmpty(settingsFile)) return false;
                string dir = Path.GetDirectoryName(settingsFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string json = "{\n  \"physicsEnabled\": " + (physicsEnabled ? "true" : "false") + ",\n  \"guideHintDisabled\": " + (guideHintDisabled ? "true" : "false") + "\n}\n";
                File.WriteAllText(settingsFile, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HFFMomo.Performance] settings save failed (runtime toggle/hide still active this session): " + ex.Message);
                return false;
            }
        }
    }
}

