HFFMomo Fixed Bootstrap 2.0.0
==============================
This is the fixed outer extension loaded by the YxMod x64 extension host.
It intentionally contains no gameplay logic and does not need to be updated.

On every start it launches HFFMomo.Updater.exe, which checks the HFFMomo
repository (Gitee first, then GitHub raw / jsDelivr) for a newer inner runtime,
shows a progress window if needed, verifies and installs it under
<game>/HFFMomo/Runtime/versions/, and switches HFFMomo/Runtime/state.json.
The bootstrap then loads HFFMomo.Runtime.dll from the active runtime directory
and forwards Initialize/Shutdown to it. If the network is unavailable, the
locally active runtime is used. The game does not need to be restarted after
an update.

Included: HFFMomo.Extension.dll (bootstrap), HFFMomo.Updater.exe,
Deploy-HFFMomoModels.ps1 (fallback) and this README.