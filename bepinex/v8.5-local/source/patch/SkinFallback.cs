using System;
using UnityEngine;
using HumanAPI;

namespace HFFHairPatch
{
    // v8.1: network skin fallback for players who do NOT have HFF-momo installed.
    // The preset sent on the wire advertises the official builtin full-body model instead of our
    // local mdl:HFFChar_* package, and remembers the real package path in a harmless suffix of
    // the preset description. Unmodded clients can therefore render a normal default HFF body.
    // Clients with this patch decode the marker and bind the local custom package again.
    public static class SkinFallback
    {
        public const string BuiltinFullPath = "builtin:HumanDefaultBody";
        private const string MarkerPrefix = "[hffmomo-full:";
        private const char MarkerSuffix = ']';

        [ThreadStatic] private static bool active;
        [ThreadStatic] private static string savedPath;
        [ThreadStatic] private static string savedDescription;
        [ThreadStatic] private static bool savedDescriptionWasNull;

        private static bool IsCustomFullPath(string path)
        {
            return !string.IsNullOrEmpty(path) && path.StartsWith("mdl:HFFChar_", StringComparison.Ordinal);
        }

        public static void BeforeSerialize(RagdollPresetMetadata preset)
        {
            active = false; savedPath = null; savedDescription = null; savedDescriptionWasNull = false;
            if (preset == null || preset.main == null) return;
            string path = preset.main.modelPath;
            if (!IsCustomFullPath(path)) return;
            string desc = preset.description ?? string.Empty;
            int old = desc.IndexOf(MarkerPrefix, StringComparison.Ordinal);
            if (old >= 0)
            {
                int oldEnd = desc.IndexOf(MarkerSuffix, old + MarkerPrefix.Length);
                if (oldEnd >= 0) desc = desc.Remove(old, oldEnd - old + 1).TrimEnd('\n');
            }
            savedPath = path;
            savedDescription = preset.description;
            savedDescriptionWasNull = preset.description == null;
            active = true;
            preset.main.modelPath = BuiltinFullPath;
            string marked = desc.Length > 0 ? desc + "\n" + MarkerPrefix + path + MarkerSuffix : MarkerPrefix + path + MarkerSuffix;
            preset.description = marked;
            Debug.Log("[HFFHairPatch] SkinFallback: advertising " + path + " as " + BuiltinFullPath + " for unmodded clients (marker saved in description)");
        }

        public static void AfterSerialize(RagdollPresetMetadata preset)
        {
            if (!active) return;
            active = false;
            try
            {
                if (preset != null)
                {
                    if (preset.main != null && savedPath != null) preset.main.modelPath = savedPath;
                    preset.description = savedDescriptionWasNull ? null : savedDescription;
                }
            }
            finally
            {
                savedPath = null; savedDescription = null; savedDescriptionWasNull = false;
            }
        }

        public static void AfterDeserialize(RagdollPresetMetadata preset)
        {
            if (preset == null || preset.main == null) return;
            string desc = preset.description;
            if (string.IsNullOrEmpty(desc)) return;
            int start = desc.IndexOf(MarkerPrefix, StringComparison.Ordinal);
            if (start < 0) return;
            int end = desc.IndexOf(MarkerSuffix, start + MarkerPrefix.Length);
            if (end < 0) return;
            string path = desc.Substring(start + MarkerPrefix.Length, end - start - MarkerPrefix.Length);
            if (!IsCustomFullPath(path)) return;
            bool installed = false;
            try
            {
                ModelPartRepository repo = WorkshopRepository.instance.GetPartRepository(WorkshopItemType.ModelFull);
                installed = repo != null && repo.GetItem(path) != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HFFHairPatch] SkinFallback: model repository lookup failed for " + path + ": " + ex.Message);
            }
            if (!installed)
            {
                Debug.Log("[HFFHairPatch] SkinFallback: network request " + path + " not installed here; keeping default HFF fallback model");
                return;
            }
            preset.description = desc.Remove(start, end - start + 1).TrimEnd('\n');
            preset.main.modelPath = path;
            Debug.Log("[HFFHairPatch] SkinFallback: network preset restored local full-body model " + path + " (installed, v8.1) renderer-visible");
        }
    }
}
