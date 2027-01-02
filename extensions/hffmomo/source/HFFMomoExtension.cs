using System;
using HarmonyLib;
using UnityEngine;
using YxModDll.Extensions;
using HFFHairPatch;

namespace HFFMomo.Extension
{
    // Stable YxMod extension entry point. Version 1.0.2 moves Kipfel hair/tail solving to a background CPU thread and culls far/off-screen instances.
    // Everything below is owned/updated by the HFFMomo repository, never by YxMod.
    public sealed class HFFMomoExtension : IYxExtension
    {
        private YxExtensionContext context;
        private Harmony harmony;
        private GameObject hostObject;

        public void Initialize(YxExtensionContext ctx)
        {
            context = ctx;
            Info("Initializing HFFMomo extension version=" + ctx.ExtensionVersion + " hostApi=" + ctx.ApiVersion + " gameRoot=" + ctx.GameRoot + " dir=" + ctx.ExtensionDirectory);
            try
            {
                harmony = new Harmony("com.hffmomo.kipfel.runtime");
                HFFMomoRuntimePatches.Apply(harmony, Info, Warn);
                Info("All runtime patches applied successfully.");
            }
            catch (Exception ex)
            {
                Error("Patch installation failed: " + ex);
                throw;
            }
            try { ExpressionSync.EnsureStarted(); }
            catch (Exception ex) { Warn("ExpressionSync startup failed: " + ex.Message); }
            try { RuntimePerformanceMode.Initialize(ctx.GameRoot); }
            catch (Exception ex) { Warn("Performance settings startup failed (physics stays enabled): " + ex.Message); }
            try { ExtensionModelInstaller.EnsureModels(ctx.GameRoot, ctx.ExtensionDirectory, Info, Warn); }
            catch (Exception ex) { Warn("Model bootstrap failed: " + ex.Message); }
            hostObject = new GameObject("HFFMomo Extension Host");
            UnityEngine.Object.DontDestroyOnLoad(hostObject);
            try
            {
                PlayerGuideHint guide = hostObject.AddComponent<PlayerGuideHint>();
                guide.Initialize();
            }
            catch (Exception ex) { Warn("Player guide hint startup failed: " + ex.Message); }
            try
            {
                ModelDownloadCard downloadCard = hostObject.AddComponent<ModelDownloadCard>();
                downloadCard.Initialize();
            }
            catch (Exception ex) { Warn("On-demand model download card startup failed: " + ex.Message); }
            Info("HFFMomo extension ready (models, hair/tail physics, gestures, network sync).");
        }

        public void Shutdown()
        {
            ExtensionModelInstaller.Shutdown();
            ExpressionSync.Shutdown();
            try
            {
                if (hostObject != null) UnityEngine.Object.Destroy(hostObject);
                hostObject = null;
                Info("HFFMomo extension shutdown.");
            }
            catch { }
        }

        private void Info(string message)
        {
            try { if (context != null) context.Info("[HFFMomo.Extension] " + message); }
            catch { try { Debug.Log("[HFFMomo.Extension] " + message); } catch { } }
        }

        private void Warn(string message)
        {
            try { if (context != null) context.Warn("[HFFMomo.Extension] " + message); }
            catch { try { Debug.LogWarning("[HFFMomo.Extension] " + message); } catch { } }
        }

        private void Error(string message)
        {
            try { if (context != null) context.Error("[HFFMomo.Extension] " + message); }
            catch { try { Debug.LogError("[HFFMomo.Extension] " + message); } catch { } }
        }
    }
}
