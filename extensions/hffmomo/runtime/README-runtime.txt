HFFMomo Runtime 2.0.3 (inner runtime for the fixed 2.0.0 bootstrap)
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

Version 2.0.3
 * Added a small transient hint popup shown only in the F8 free-roam camera
   while Alt is held (Kipfel and Q版gimine / Jinmei face drivers). It is a
   non-interactive Repaint-only panel (560 x 116 px at 1080p, centered near the
   bottom): title "F8 自由视角 · 表情切换", the current expression/gesture,
   "鼠标左键：上一个　·　鼠标右键：下一个" and "松开 Alt 关闭　·　滚轮仍用于镜头".
   It disappears when Alt is released (also on OnDisable/OnDestroy). In F8 the
   radial wheel is still never opened and scroll input is not read (the camera
   owns FOV zoom); Alt+left/right mouse still switches previous/next and the
   popup updates its current name live. In normal play Alt+wheel still opens
   the radial wheel and this popup is never drawn (f8HintVisible is cleared).

Version 2.0.2
 * Shrunk the player guide card at the user's request (it covered too much of the
   main menu): the whole card is scaled to 75% -- 600 x 204 px at 1080p instead
   of 800 x 272, with a 26px bottom-right margin. Title/body/warning/footer fonts
   and padding shrink proportionally to 16/20/17/17/14 px at 1080p; all six
   lines still fit on one line each (widest measured line 443px, available
   556.5px) and the card still scales with screen height. Text content, stage
   triggers, Repaint-only non-interactive drawing, normal Alt+wheel / F8
   Alt+left/right mouse expression controls and maintainer credit are unchanged.

Version 2.0.1
 * Added a non-interactive player guide card on the main menu and customization
   screens. It shows where downloaded models are selected
   (main menu -> Customize -> Edit -> Model) and explains Kipfel / Q版gimine
   expression shortcuts: in normal play hold Alt + mouse wheel; in the F8
   free-roam camera hold Alt + left mouse button for previous and Alt + right
   mouse button for next.
 * An amber warning line reminds players: 使用模型后不要点击「涂色」，否则会卡死。
 * A muted footer line credits the maintainers: HFFMomo 由 墨墨、六六、灰灰 共同维护。
   The card is 800 x 272 px at 1080p (six text lines) and scales with screen height.
 * The card draws only on IMGUI Repaint events, never consumes input and is hidden
   during gameplay, in the pause menu and on the model list page. It scales with
   screen height. No model, physics or network behavior changed; the fixed outer
   bootstrap 2.0.0 is untouched.
 * Expression controls for both KipfelFaceDriver and JinmeiFaceDriver:
   - Normal view keeps Alt + mouse wheel (wheel up = previous, down = next) exactly
     as before, with the existing radial wheel.
   - F8 free-roam camera: hold Alt + left mouse button = previous expression/
     gesture, Alt + right mouse button = next. It uses the existing expression
     apply/sync path and never unlocks the OS cursor. Menus are ignored.
   - F8 camera coexistence: the game's FreeRoamCam.Update reads
     Input.mouseScrollDelta to zoom the FOV, so while FreeRoamCam.allowFreeRoam is
     true both drivers refuse to open the expression wheel and ignore mouse-wheel
     input for expressions (closing an already-open wheel). The wheel belongs
     only to the camera in that mode.
   - There is no keyboard U/V shortcut; only Alt + wheel (normal) and Alt + mouse
     left/right buttons (F8) are used.

Future updates
Only rebuild/package a new runtime (new version, new manifest.json in
extensions/hffmomo/runtime/) and upload it to the HFFMomo repository. Do not
replace the outer 2.0.0 bootstrap manifest/package. The host remains untouched.

Included: HFFMomo.Runtime.dll, unmodified HarmonyX / MonoMod / Mono.Cecil
dependencies, Deploy-HFFMomoModels.ps1 and this README.