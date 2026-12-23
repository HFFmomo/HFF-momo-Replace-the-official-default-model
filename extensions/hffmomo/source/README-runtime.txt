HFFMomo Extension 1.0.2 for YxMod x64 extension host API v1
-------------------------------------------------------------------
This package is installed automatically by the YxMod extension host into
<game>/HFFMomo/Extensions/hffmomo/versions/<version>_<sha8>/.
No BepInEx, no manual model installation and no file replacement in the game
installation are required.

What it does on first start
 * Applies the HFFMomo runtime patches (local full-body models, UI binding,
   multiplayer fallback, appearance serialization).
 * Starts expression/gesture network sync on a private Steam P2P channel.
 * Runs Deploy-HFFMomoModels.ps1 -Models all, which reads the remote model
   catalog and installs missing or updated models into
   Human_Data/Workshop/Models/<id>/. Installed files are hash-verified and
   skipped on later starts. Updates are staged and rolled back on failure.

Updates
HFFMomo models and this extension are updated independently of YxMod. The
host checks the HFFMomo repository at startup and activates a newly staged
version on the next launch. Roll back by editing state.json or deleting the
newest versions folder (an older valid version is kept).

Included components: HFFMomo.Extension.dll, Deploy-HFFMomoModels.ps1 and
unmodified HarmonyX / MonoMod / Mono.Cecil runtime dependencies.

Version 1.0.2
 * Kipfel hair/tail physics now runs asynchronously on a dedicated background
   CPU thread per visible Kipfel. The main thread only snapshots the rigid bones,
   applies the latest solved pose in pelvis-local space (one frame latency, still
   attached while moving), and never waits for the solver.
 * Distance / visibility LOD: beyond 18 m a Kipfel is not simulated at all; beyond
   4.5 m instances outside the main camera frustum are skipped. Skipped hair stays
   rigid with the skull and resets to a clean state when visible again.
 * Visual wind, gravity, damping, collision shapes and the tail parameters are
   unchanged from 1.0.1.

Version 1.0.1
 * Bounded substeps (max 2), capsule bounding-sphere broadphase, precomputed
   anchor-inside masks and affine ground clamp.
