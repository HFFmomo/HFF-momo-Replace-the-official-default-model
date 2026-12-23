using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using HumanAPI;

namespace HFFHairPatch
{
    // SkinFallback v2: network preset adapter for HFFMomo full-body models.
    // On the wire, every custom mdl: part (main/head/upper/lower) is replaced by a safe official
    // builtin path and its unused paint colors are cleared, so unmodded clients do not render a
    // black or broken fallback. The original parts/colors are carried in a Base64 marker in the
    // description (old [hffmomo-full:...] markers from v8.1 remain readable).
    public static class SkinFallback
    {
        public const string BuiltinFullPath = "builtin:HumanDefaultBody";
        public const string BuiltinHeadPath = "builtin:HairFemale4";
        private const string LegacyMarkerPrefix = "[hffmomo-full:";
        private const string MarkerPrefix = "[hffmomo-skin2:";
        private const char MarkerSuffix = ']';
        private const int PartCount = 4;

        private sealed class PartSnapshot
        {
            public int index;
            public RagdollPresetPartMetadata part;
            public string path;
            public string color1;
            public string color2;
            public string color3;
            public byte[] bytes;
        }

        [ThreadStatic] private static bool active;
        [ThreadStatic] private static PartSnapshot[] savedParts;
        [ThreadStatic] private static string savedDescription;
        [ThreadStatic] private static bool savedDescriptionWasNull;

        private static bool IsCustomFullPath(string path)
        {
            return !string.IsNullOrEmpty(path) && path.StartsWith("mdl:HFFChar_", StringComparison.Ordinal);
        }

        private static bool IsCustomPartPath(string path)
        {
            return !string.IsNullOrEmpty(path) && path.StartsWith("mdl:", StringComparison.Ordinal);
        }

        private static RagdollPresetPartMetadata GetPart(RagdollPresetMetadata preset, int index)
        {
            if (preset == null) return null;
            switch (index)
            {
                case 0: return preset.main;
                case 1: return preset.head;
                case 2: return preset.upperBody;
                case 3: return preset.lowerBody;
                default: return null;
            }
        }

        private static WorkshopItemType GetPartType(int index)
        {
            switch (index)
            {
                case 1: return WorkshopItemType.ModelHead;
                case 2: return WorkshopItemType.ModelUpperBody;
                case 3: return WorkshopItemType.ModelLowerBody;
                default: return WorkshopItemType.ModelFull;
            }
        }

        private static string GetFallbackPath(int index)
        {
            switch (index)
            {
                case 0: return BuiltinFullPath;
                case 1: return BuiltinHeadPath;
                default: return string.Empty;
            }
        }

        private static string EscapeField(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Replace("%", "%25").Replace("|", "%7C").Replace("\r", "%0D").Replace("\n", "%0A");
        }

        private static string UnescapeField(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Replace("%0A", "\n").Replace("%0D", "\r").Replace("%7C", "|").Replace("%25", "%");
        }

        private static string RemoveMarker(string desc, string prefix)
        {
            if (string.IsNullOrEmpty(desc)) return string.Empty;
            int start = desc.IndexOf(prefix, StringComparison.Ordinal);
            if (start < 0) return desc;
            int end = desc.IndexOf(MarkerSuffix, start + prefix.Length);
            if (end < 0) return desc;
            return desc.Remove(start, end - start + 1).TrimEnd('\n');
        }

        public static void BeforeSerialize(RagdollPresetMetadata preset)
        {
            active = false; savedParts = null; savedDescription = null; savedDescriptionWasNull = false;
            if (preset == null || preset.main == null) return;
            string mainPath = preset.main.modelPath;
            if (!IsCustomFullPath(mainPath)) return;

            string desc = preset.description ?? string.Empty;
            desc = RemoveMarker(desc, MarkerPrefix);
            desc = RemoveMarker(desc, LegacyMarkerPrefix);

            PartSnapshot[] snapshots = new PartSnapshot[PartCount];
            StringBuilder payload = new StringBuilder();
            payload.Append("v2");
            List<string> changedNames = new List<string>();
            string[] names = { "main", "head", "upperBody", "lowerBody" };
            for (int i = 0; i < PartCount; i++)
            {
                RagdollPresetPartMetadata part = GetPart(preset, i);
                if (part == null) continue;
                string path = part.modelPath;
                if (!IsCustomPartPath(path)) continue;

                PartSnapshot s = new PartSnapshot();
                s.index = i; s.part = part; s.path = path;
                s.color1 = part.color1; s.color2 = part.color2; s.color3 = part.color3;
                s.bytes = part.bytes;
                snapshots[i] = s;
                changedNames.Add(names[i]);

                // Only custom parts are encoded; unchanged parts stay exactly as the game wrote them.
                payload.Append('\n').Append(i).Append('|').Append(EscapeField(path)).Append('|')
                    .Append(EscapeField(s.color1)).Append('|').Append(EscapeField(s.color2)).Append('|').Append(EscapeField(s.color3));

                part.modelPath = GetFallbackPath(i);
                part.color1 = string.Empty; part.color2 = string.Empty; part.color3 = string.Empty;
                part.bytes = null;
            }
            if (changedNames.Count == 0) return;

            savedParts = snapshots;
            savedDescription = preset.description;
            savedDescriptionWasNull = preset.description == null;
            active = true;

            string token = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload.ToString()));
            string marked = string.IsNullOrEmpty(desc) ? MarkerPrefix + token + MarkerSuffix : desc + "\n" + MarkerPrefix + token + MarkerSuffix;
            preset.description = marked;
            Debug.Log("[HFFHairPatch] SkinFallback v2: advertising safe builtin wire fallback; custom parts=" + string.Join(",", changedNames.ToArray()) + " main=" + mainPath);
        }

        public static void AfterSerialize(RagdollPresetMetadata preset)
        {
            if (!active) return;
            active = false;
            try
            {
                if (preset != null)
                {
                    if (savedParts != null)
                    {
                        for (int i = 0; i < savedParts.Length; i++)
                        {
                            PartSnapshot s = savedParts[i];
                            if (s == null || s.part == null) continue;
                            s.part.modelPath = s.path; s.part.color1 = s.color1; s.part.color2 = s.color2; s.part.color3 = s.color3; s.part.bytes = s.bytes;
                        }
                    }
                    preset.description = savedDescriptionWasNull ? null : savedDescription;
                }
            }
            finally
            {
                savedParts = null; savedDescription = null; savedDescriptionWasNull = false;
            }
        }

        private static bool IsInstalled(WorkshopItemType type, string path)
        {
            try
            {
                ModelPartRepository repo = WorkshopRepository.instance.GetPartRepository(type);
                return repo != null && repo.GetItem(path) != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HFFHairPatch] SkinFallback: model repository lookup failed for " + path + ": " + ex.Message);
                return false;
            }
        }

        public static void AfterDeserialize(RagdollPresetMetadata preset)
        {
            if (preset == null || preset.main == null) return;
            string desc = preset.description;
            if (string.IsNullOrEmpty(desc)) return;
            int start = desc.IndexOf(MarkerPrefix, StringComparison.Ordinal);
            if (start >= 0)
            {
                int end = desc.IndexOf(MarkerSuffix, start + MarkerPrefix.Length);
                if (end < 0) return;
                string token = desc.Substring(start + MarkerPrefix.Length, end - start - MarkerPrefix.Length);
                string payload;
                try { payload = Encoding.UTF8.GetString(Convert.FromBase64String(token)); }
                catch (Exception ex) { Debug.LogWarning("[HFFHairPatch] SkinFallback v2: invalid marker ignored: " + ex.Message); return; }
                string[] lines = payload.Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length < 2 || lines[0] != "v2") return;

                string mainPath = null;
                List<int> indices = new List<int>();
                List<string> paths = new List<string>();
                List<string> c1 = new List<string>();
                List<string> c2 = new List<string>();
                List<string> c3 = new List<string>();
                for (int li = 1; li < lines.Length; li++)
                {
                    string[] fields = lines[li].Split('|');
                    if (fields.Length < 5) continue;
                    int index;
                    if (!int.TryParse(fields[0], out index) || index < 0 || index >= PartCount) continue;
                    string path = UnescapeField(fields[1]);
                    if (!IsCustomPartPath(path)) continue;
                    indices.Add(index); paths.Add(path);
                    c1.Add(UnescapeField(fields[2])); c2.Add(UnescapeField(fields[3])); c3.Add(UnescapeField(fields[4]));
                    if (index == 0) mainPath = path;
                }
                if (string.IsNullOrEmpty(mainPath)) return;

                preset.description = desc.Remove(start, end - start + 1).TrimEnd('\n');
                if (!IsInstalled(WorkshopItemType.ModelFull, mainPath))
                {
                    Debug.Log("[HFFHairPatch] SkinFallback v2: remote custom full-body " + mainPath + " not installed here; keeping official default HFF fallback");
                    return;
                }

                List<string> restored = new List<string>();
                List<string> missing = new List<string>();
                for (int k = 0; k < indices.Count; k++)
                {
                    int idx = indices[k];
                    string path = paths[k];
                    RagdollPresetPartMetadata part = GetPart(preset, idx);
                    if (part == null) continue;
                    if (idx != 0 && !IsInstalled(GetPartType(idx), path)) { missing.Add(path); continue; }
                    part.modelPath = path; part.color1 = c1[k]; part.color2 = c2[k]; part.color3 = c3[k];
                    restored.Add(path);
                }
                Debug.Log("[HFFHairPatch] SkinFallback v2: network preset restored local parts [" + string.Join(",", restored.ToArray()) + "]" + (missing.Count > 0 ? "; missing optional custom parts kept as official fallback [" + string.Join(",", missing.ToArray()) + "]" : string.Empty));
                return;
            }

            // Backward compatibility: v8.1 main-only marker in plain text.
            int oldStart = desc.IndexOf(LegacyMarkerPrefix, StringComparison.Ordinal);
            if (oldStart < 0) return;
            int oldEnd = desc.IndexOf(MarkerSuffix, oldStart + LegacyMarkerPrefix.Length);
            if (oldEnd < 0) return;
            string oldPath = desc.Substring(oldStart + LegacyMarkerPrefix.Length, oldEnd - oldStart - LegacyMarkerPrefix.Length);
            if (!IsCustomFullPath(oldPath)) return;
            if (!IsInstalled(WorkshopItemType.ModelFull, oldPath))
            {
                Debug.Log("[HFFHairPatch] SkinFallback: network request " + oldPath + " not installed here; keeping default HFF fallback model");
                return;
            }
            preset.description = desc.Remove(oldStart, oldEnd - oldStart + 1).TrimEnd('\n');
            preset.main.modelPath = oldPath;
            Debug.Log("[HFFHairPatch] SkinFallback: network preset restored local full-body model " + oldPath + " (installed, legacy marker)");
        }
    }
}