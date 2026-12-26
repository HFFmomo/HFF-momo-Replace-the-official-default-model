using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using HumanAPI;
using UnityEngine;

namespace HFFMomo.Extension
{
    // Runtime protection for HFFMomo custom full-body models against the game's paint/unwrap pipeline.
    // Upstream paint works on padded copies of every renderer (BakeMesh + GeneratePadded). Custom models
    // have split, open meshes and extra renderers, so entering that pipeline is extremely slow / can hang.
    // AllowPaint=false only hides the button; RagdollTexture.LoadFromPreset later forces paintingEnabled=true
    // and may load a painted ModelFull.png saved by an accidental paint session. These patches keep custom
    // models completely out of painting, ignore stale painted textures, and quarantine the stray PNG.
    internal static class PaintSafety
    {
        private const string LogPrefix = "[HFFMomo.PaintGuard] ";
        private static Action<string> info;
        private static Action<string> warn;
        private static FieldInfo paintPartsField;
        private static int blockedClicks;
        private static int skippedTextureLoads;
        private static int quarantinedFiles;
        private static int paddedSkips;
        private static int toolFilters;

        public static bool IsProtectedModelName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.StartsWith("HFFChar_", StringComparison.Ordinal) || name.StartsWith("HFFHair_", StringComparison.Ordinal);
        }

        private static bool IsProtectedModel(RagdollModel model)
        {
            if (model == null || model.gameObject == null) return false;
            return IsProtectedModelName(model.gameObject.name);
        }

        private static void Info(string msg) { if (info != null) info(LogPrefix + msg); }
        private static void Warn(string msg) { if (warn != null) warn(LogPrefix + msg); }

        public static void Apply(Harmony h, Action<string> infoCallback, Action<string> warnCallback)
        {
            info = infoCallback; warn = warnCallback;
            BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            Assembly gameAsm = typeof(RagdollModel).Assembly;

            MethodInfo loadPreset = null;
            MethodInfo[] textureMethods = typeof(RagdollTexture).GetMethods(all);
            for (int i = 0; i < textureMethods.Length; i++)
            {
                MethodInfo m = textureMethods[i];
                if (m.Name == "LoadFromPreset" && m.GetParameters().Length == 2) { loadPreset = m; break; }
            }
            if (loadPreset == null) throw new MissingMethodException("RagdollTexture.LoadFromPreset(RagdollPresetMetadata,bool) not found");
            h.Patch(loadPreset, prefix: new HarmonyMethod(typeof(PaintSafety).GetMethod("LoadFromPresetPrefix", BindingFlags.Static | BindingFlags.NonPublic)));

            PropertyInfo allowProp = typeof(RagdollCustomization).GetProperty("AllowPaint", all);
            if (allowProp == null || allowProp.GetGetMethod(true) == null) throw new MissingMemberException("RagdollCustomization.AllowPaint getter not found");
            h.Patch(allowProp.GetGetMethod(true), prefix: new HarmonyMethod(typeof(PaintSafety).GetMethod("GetAllowPaintPrefix", BindingFlags.Static | BindingFlags.NonPublic)));

            Type editType = gameAsm.GetType("CustomizationEditMenu", false);
            MethodInfo paintClick = null;
            if (editType != null)
            {
                MethodInfo[] editMethods = editType.GetMethods(all);
                for (int i = 0; i < editMethods.Length; i++)
                {
                    if (editMethods[i].Name == "PaintClick" && editMethods[i].GetParameters().Length == 0) { paintClick = editMethods[i]; break; }
                }
            }
            if (paintClick == null) throw new MissingMethodException("CustomizationEditMenu.PaintClick() not found");
            h.Patch(paintClick, prefix: new HarmonyMethod(typeof(PaintSafety).GetMethod("PaintClickPrefix", BindingFlags.Static | BindingFlags.NonPublic)));

            // Defense in depth: if any other route opens PaintTool, strip protected models from its parts list
            // and never build padded unwrap meshes for them.
            Type paintToolType = gameAsm.GetType("PaintTool", false);
            if (paintToolType != null)
            {
                paintPartsField = paintToolType.GetField("parts", all);
                MethodInfo init = null;
                MethodInfo[] toolMethods = paintToolType.GetMethods(all);
                for (int i = 0; i < toolMethods.Length; i++)
                {
                    MethodInfo m = toolMethods[i];
                    ParameterInfo[] ps = m.GetParameters();
                    if (m.Name == "Initialize" && ps.Length == 1 && ps[0].ParameterType == typeof(RagdollCustomization)) { init = m; break; }
                }
                if (init != null && paintPartsField != null)
                {
                    h.Patch(init, postfix: new HarmonyMethod(typeof(PaintSafety).GetMethod("PaintToolInitializePostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                }
                else Warn("optional PaintTool.Initialize filter skipped (method or parts field missing).");
            }
            Type paddedType = gameAsm.GetType("RagdollPaddedModel", false);
            if (paddedType != null)
            {
                MethodInfo create = null;
                MethodInfo[] padMethods = paddedType.GetMethods(all);
                for (int i = 0; i < padMethods.Length; i++)
                {
                    if (padMethods[i].Name == "CreatePaddedMesh" && padMethods[i].GetParameters().Length == 1) { create = padMethods[i]; break; }
                }
                if (create != null)
                {
                    h.Patch(create, prefix: new HarmonyMethod(typeof(PaintSafety).GetMethod("CreatePaddedMeshPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
                }
                else Warn("optional RagdollPaddedModel.CreatePaddedMesh guard skipped (method missing).");
            }
            Info("installed: LoadFromPreset/LoadFromPreset skip, AllowPaint=false, PaintClick block" + (paintPartsField != null ? ", PaintTool parts filter" : "") + ", padded-mesh guard.");
        }

        // Runs instead of RagdollTexture.LoadFromPreset for HFFMomo models. Native paint setup must not run:
        // it would read a saved painted PNG / bytes, resize/compress it and force paintingEnabled=true.
        private static bool LoadFromPresetPrefix(RagdollTexture __instance, RagdollPresetMetadata __0)
        {
            if (__instance == null) return true;
            string goName = null;
            try { goName = __instance.gameObject.name; } catch { }
            if (!IsProtectedModelName(goName)) return true;
            try { __instance.paintingEnabled = false; } catch (Exception ex) { Warn("paintingEnabled=false failed: " + ex.GetType().Name + ": " + ex.Message); }
            skippedTextureLoads++;
            if (skippedTextureLoads <= 4) Info("native LoadFromPreset skipped for custom model '" + goName + "' (painted texture/bytes ignored, paintingEnabled=false). count=" + skippedTextureLoads);
            if (goName.StartsWith("HFFChar_", StringComparison.Ordinal)) QuarantineSavedPaint(__0);
            return false;
        }

        private static void QuarantineSavedPaint(RagdollPresetMetadata preset)
        {
            try
            {
                if (preset == null || string.IsNullOrEmpty(preset.folder)) return;
                string folder = preset.folder;
                if (folder.IndexOf("://", StringComparison.Ordinal) >= 0) return;
                string painted = Path.Combine(folder, "ModelFull.png");
                if (!File.Exists(painted)) return;
                string backup = painted + ".hffmomo-saved-paint-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
                File.Move(painted, backup);
                quarantinedFiles++;
                Info("quarantined painted texture left by an accidental paint save: " + painted + " -> " + backup + " (backup kept; custom model will not load it).");
            }
            catch (Exception ex) { Warn("could not quarantine saved painted texture (runtime still ignores it): " + ex.GetType().Name + ": " + ex.Message); }
        }

        private static bool GetAllowPaintPrefix(RagdollCustomization __instance, ref bool __result)
        {
            try
            {
                if (__instance != null && IsProtectedModel(__instance.main)) { __result = false; return false; }
            }
            catch { }
            return true;
        }

        private static bool PaintClickPrefix()
        {
            try
            {
                CustomizationController cc = CustomizationController.instance;
                if (cc != null && cc.activeCustomization != null && IsProtectedModel(cc.activeCustomization.main))
                {
                    blockedClicks++;
                    if (blockedClicks <= 4) Info("blocked PaintClick for custom model '" + cc.activeCustomization.main.gameObject.name + "' (paint menu/unwrap never entered). count=" + blockedClicks);
                    return false;
                }
            }
            catch (Exception ex) { Warn("PaintClick guard error (allowing vanilla click): " + ex.GetType().Name + ": " + ex.Message); }
            return true;
        }

        private static void PaintToolInitializePostfix(MonoBehaviour __instance)
        {
            try
            {
                if (__instance == null || paintPartsField == null) return;
                List<RagdollModel> parts = paintPartsField.GetValue(__instance) as List<RagdollModel>;
                if (parts == null) return;
                int removed = 0;
                for (int i = parts.Count - 1; i >= 0; i--)
                {
                    RagdollModel model = parts[i];
                    if (!IsProtectedModel(model)) continue;
                    try { if (model.texture != null) model.texture.paintingEnabled = false; model.AllowPaint = false; } catch { }
                    parts.RemoveAt(i);
                    removed++;
                }
                if (removed > 0)
                {
                    toolFilters++;
                    if (toolFilters <= 4) Info("removed " + removed + " protected model(s) from PaintTool parts (defense in depth). count=" + toolFilters);
                }
            }
            catch (Exception ex) { Warn("PaintTool parts filter error: " + ex.GetType().Name + ": " + ex.Message); }
        }

        private static bool CreatePaddedMeshPrefix(MonoBehaviour __instance)
        {
            try
            {
                if (__instance != null && IsProtectedModelName(__instance.gameObject.name))
                {
                    paddedSkips++;
                    if (paddedSkips <= 4) Info("skipped CreatePaddedMesh for protected model '" + __instance.gameObject.name + "' (unwrap/padding never runs). count=" + paddedSkips);
                    return false;
                }
            }
            catch { }
            return true;
        }
    }
}
