using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using HumanAPI;
using UnityEngine;
using HFFHairPatch;

namespace HFFMomo.BepInEx
{
    [BepInPlugin(PluginGuid, "HFFMomo Kipfel", PluginVersion)]
    public sealed class HFFMomoPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.hffmomo.kipfel.bepinex";
        public const string PluginVersion = "0.9.2";

        private Harmony harmony;

        private void Awake()
        {
            Logger.LogInfo("[HFFMomo.BepInEx] Awake version=" + PluginVersion + " (BepInEx runtime plugin; Assembly-CSharp is untouched)");
            try
            {
                harmony = new Harmony("com.hffmomo.kipfel.runtime");
                BepInExRuntimePatches.Apply(harmony, Logger);
                Logger.LogInfo("[HFFMomo.BepInEx] All runtime patches applied successfully.");
                ModelAutoInstaller.EnsureModels(Logger);
            }
            catch (Exception ex)
            {
                Logger.LogError("[HFFMomo.BepInEx] Patch installation failed: " + ex);
                Debug.LogException(ex);
            }
        }

        private void Start()
        {
            try { HFFHairPatch.AutoUpdateHook.EnsureStarted(); }
            catch (Exception ex) { Logger.LogWarning("AutoUpdateHook failed: " + ex.Message); }
            try { HFFMomo.BepInEx.ExpressionSync.EnsureStarted(); }
            catch (Exception ex) { Logger.LogWarning("ExpressionSync startup failed: " + ex.Message); }
        }
    }

    public static class BepInExRuntimePatches
    {
        private static ManualLogSource log;

        public static void Apply(Harmony h, ManualLogSource logger)
        {
            log = logger;
            Type flagsType = typeof(BepInExRuntimePatches);
            BindingFlags sf = BindingFlags.Static | BindingFlags.NonPublic;

            BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            log.LogInfo("[HFFMomo.BepInEx] RagdollPresetMetadata runtime type: " + typeof(RagdollPresetMetadata).AssemblyQualifiedName);
            MethodInfo bindToSkin = FindOne(typeof(RagdollCustomization), all, "BindToSkin", m => m.Name == "BindToSkin" && m.GetParameters().Length == 2);
            MethodInfo bindMenu = FindOne(typeof(CustomizationSelectModelMenuItem), all, "Bind", m => m.Name == "Bind" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(int));
            MethodInfo serialize = FindOne(typeof(RagdollPresetMetadata), all, "Serialize", m => m.Name == "Serialize" && m.GetParameters().Length == 0 && m.ReturnType == typeof(byte[]));
            MethodInfo deserialize = typeof(RagdollPresetMetadata).GetMethods(all).FirstOrDefault(m => m.Name == "Deserialize" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(byte[]) && m.ReturnType == typeof(RagdollPresetMetadata));

            h.Patch(bindToSkin, transpiler: new HarmonyMethod(RequireOwn(typeof(BepInExRuntimePatches), "BindToSkinTranspiler", sf)));
            h.Patch(bindMenu, transpiler: new HarmonyMethod(RequireOwn(typeof(BepInExRuntimePatches), "BindMenuTranspiler", sf)));
            h.Patch(serialize, transpiler: new HarmonyMethod(RequireOwn(typeof(BepInExRuntimePatches), "SerializeTranspiler", sf)));
            if (deserialize != null)
            {
                h.Patch(deserialize, transpiler: new HarmonyMethod(RequireOwn(typeof(BepInExRuntimePatches), "DeserializeTranspiler", sf)));
                log.LogInfo("[HFFMomo.BepInEx] Patched: RagdollCustomization.BindToSkin, CustomizationSelectModelMenuItem.Bind, RagdollPresetMetadata.Serialize/Deserialize transpilers.");
            }
            else
            {
                log.LogWarning("[HFFMomo.BepInEx] RagdollPresetMetadata.Deserialize(byte[]) NOT found on runtime type; skipped SkinFallback.Deserialize patch. Other three patches applied.");
            }
            log.LogInfo("[HFFMomo.BepInEx] Selected patch targets: " + Describe(bindToSkin) + " | " + Describe(bindMenu) + " | " + Describe(serialize) + " | deserialize=" + Describe(deserialize));
        }

        private static string Describe(MethodInfo m)
        {
            if (m == null) return "<null>";
            return m.DeclaringType.FullName + "." + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name).ToArray()) + "):" + m.ReturnType.Name;
        }

        private static MethodInfo RequireOwn(Type t, string name, BindingFlags flags)
        {
            MethodInfo m = t.GetMethod(name, flags);
            if (m == null) throw new MissingMethodException(t.FullName, name);
            return m;
        }

        private static MethodInfo FindOne(Type t, BindingFlags flags, string name, Func<MethodInfo, bool> predicate)
        {
            MethodInfo[] all = t.GetMethods(flags);
            MethodInfo[] named = all.Where(m => m.Name == name).ToArray();
            MethodInfo hit = null;
            for (int i = 0; i < named.Length; i++)
            {
                if (!predicate(named[i])) continue;
                if (hit != null)
                {
                    log.LogWarning("[HFFMomo.BepInEx] Multiple matches for " + t.FullName + "." + name + "; keeping first: " + Describe(hit));
                    break;
                }
                hit = named[i];
            }
            log.LogInfo("[HFFMomo.BepInEx] Lookup " + t.FullName + "." + name + ": allMethods=" + all.Length + " sameName=" + named.Length + " -> " + Describe(hit) + " [" + string.Join(" ; ", named.Select(m => Describe(m) + " params=" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.FullName).ToArray())).ToArray()) + "]");
            if (hit == null) throw new MissingMethodException("Patch target not found: " + t.FullName + "." + name + " (sameName candidates=" + named.Length + ")");
            return hit;
        }

// --- helpers added for diagnostics ---
                // Replicates the former static Cecil edits inside BindToSkin at runtime (only the local
        // model branch is touched; the builtin modelPrefab branch keeps its native code).
        private static IEnumerable<CodeInstruction> BindToSkinTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            MethodInfo ensure = typeof(RuntimeHelpers).GetMethod("EnsureRagdoll", BindingFlags.Static | BindingFlags.Public);
            MethodInfo bindModel = typeof(RuntimeHelpers).GetMethod("BindRagdollModel", BindingFlags.Static | BindingFlags.Public);
            MethodInfo keepBundle = typeof(RuntimeHelpers).GetMethod("KeepBundle", BindingFlags.Static | BindingFlags.Public);
            MethodInfo loadCached = typeof(RuntimeHelpers).GetMethod("LoadBundleCached", BindingFlags.Static | BindingFlags.Public);
            int ensureCount = 0, bindCount = 0, unloadCount = 0, loadCount = 0;
            foreach (CodeInstruction ci in list)
            {
                MethodInfo mi = ci.operand as MethodInfo;
                if (mi == null) continue;
                if (mi.Name == "GetComponent" && mi.IsGenericMethod && mi.GetGenericArguments().Length == 1
                    && mi.GetGenericArguments()[0].FullName == "HumanAPI.RagdollModel")
                {
                    if (ensureCount == 0)
                    {
                        ci.opcode = OpCodes.Call;
                        ci.operand = ensure;
                        ensureCount++;
                    }
                    continue;
                }
                if (mi.DeclaringType != null && mi.DeclaringType.FullName == "HumanAPI.RagdollModel" && mi.Name == "BindToRagdoll" && mi.GetParameters().Length == 1)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = bindModel;
                    bindCount++;
                    continue;
                }
                if (mi.DeclaringType != null && mi.DeclaringType.FullName == "UnityEngine.AssetBundle" && mi.Name == "Unload" && mi.GetParameters().Length == 1)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = keepBundle;
                    unloadCount++;
                    continue;
                }
                if (mi.DeclaringType != null && mi.DeclaringType.FullName == "WorkshopRepository" && mi.Name == "LoadBundle" && mi.GetParameters().Length == 1)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = loadCached;
                    loadCount++;
                    continue;
                }
            }
            log.LogInfo("[HFFMomo.BepInEx] BindToSkin transpiler: ensure=" + ensureCount + " bind=" + bindCount + " keepBundle=" + unloadCount + " loadCached=" + loadCount);
            if (ensureCount != 1 || bindCount != 1 || unloadCount != 1 || loadCount != 1)
                throw new Exception("BindToSkin transpiler matched unexpected call counts: ensure=" + ensureCount + " bind=" + bindCount + " unload=" + unloadCount + " load=" + loadCount);
            return list;
        }

        private static IEnumerable<CodeInstruction> BindMenuTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo helper = typeof(UiHelpers).GetMethod("Bind", BindingFlags.Static | BindingFlags.Public);
            return new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, helper),
                new CodeInstruction(OpCodes.Ret)
            };
        }

        private static IEnumerable<CodeInstruction> SerializeTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            MethodInfo before = typeof(SkinFallback).GetMethod("BeforeSerialize", BindingFlags.Static | BindingFlags.Public);
            MethodInfo after = typeof(SkinFallback).GetMethod("AfterSerialize", BindingFlags.Static | BindingFlags.Public);
            list.InsertRange(0, new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, before) });
            int rets = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].opcode != OpCodes.Ret) continue;
                CodeInstruction ld = new CodeInstruction(OpCodes.Ldarg_0);
                ld.labels.AddRange(list[i].labels);
                list[i].labels.Clear();
                list.InsertRange(i, new[] { ld, new CodeInstruction(OpCodes.Call, after) });
                rets++;
            }
            log.LogInfo("[HFFMomo.BepInEx] Serialize transpiler inserted into " + rets + " return path(s).");
            if (rets < 1) throw new Exception("Serialize transpiler found no ret");
            return list;
        }

        private static IEnumerable<CodeInstruction> DeserializeTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            MethodInfo after = typeof(SkinFallback).GetMethod("AfterDeserialize", BindingFlags.Static | BindingFlags.Public);
            int rets = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].opcode != OpCodes.Ret) continue;
                CodeInstruction dup = new CodeInstruction(OpCodes.Dup);
                dup.labels.AddRange(list[i].labels);
                list[i].labels.Clear();
                list.InsertRange(i, new[] { dup, new CodeInstruction(OpCodes.Call, after) });
                rets++;
            }
            log.LogInfo("[HFFMomo.BepInEx] Deserialize transpiler inserted into " + rets + " return path(s).");
            if (rets < 1) throw new Exception("Deserialize transpiler found no ret");
            return list;
        }
    }
}