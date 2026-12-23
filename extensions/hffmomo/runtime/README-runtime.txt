HFFMomo Runtime 2.0.0 (inner runtime for the fixed 2.0.0 bootstrap)
==========================================================================
This directory is an immutable runtime version installed by HFFMomo.Updater.exe
under <game>/HFFMomo/Runtime/versions/<version>_<sha8>/.
It is loaded directly by the fixed bootstrap extension after the pre-launch
update check; the outer bootstrap package never needs to be replaced again.

Startup flow
 * Every game start YxMod calls the fixed HFFMomo bootstrap (v2.0.0).
 * The bootstrap runs HFFMomo.Updater.exe synchronously. The updater checks
   Gitee -> GitHub raw -> jsDelivr for extensions/hffmomo/runtime/manifest.json,
   selects the highest valid version, shows a progress window if an update is
   needed, verifies package size and SHA-256, extracts safely, and atomically
   switches HFFMomo/Runtime/state.json. If the network fails, the active local
   runtime is kept and the game still starts.
 * The bootstrap then loads this runtime DLL and initializes it with the
   runtime version and this version directory as ExtensionDirectory.
 * The runtime applies the HFFMomo patches, starts expression/gesture sync,
   and runs Deploy-HFFMomoModels.ps1 -Models all (in this directory) to update
   the models from the remote catalog (Gitee first, mirrors as fallback).

Future updates
Only rebuild/package a new runtime (new version, new manifest.json in
extensions/hffmomo/runtime/) and upload it to the HFFMomo repository. Do not
replace the outer 2.0.0 bootstrap manifest/package. The host remains untouched.

Included: HFFMomo.Runtime.dll, unmodified HarmonyX / MonoMod / Mono.Cecil
dependencies, Deploy-HFFMomoModels.ps1 and this README.