HFFMomo Bootstrap 2.0.1
=======================
The YxMod x64 host loads HFFMomo.Extension.dll. The bootstrap selects the
installed runtime if it is 2.0.8 or newer, otherwise it uses the bundled
runtime/ directory. HFFMomo.Updater.exe checks for newer packages in the
background. The next launch uses the staged version. Check
<game>/HFFMomo/Runtime/bootstrap.log for details.
