HFFMomo Runtime 2.1.0
=====================
Supports the original 2.0.0 bootstrap and the asynchronous 2.0.1 bootstrap.
The latter includes this runtime for offline use and stages future updates
in HFFMomo/Runtime/versions/ for the next launch.

Version 2.1.0
 * On-demand model downloads: startup automatically checks/stages ONLY the required Kipfel
   model (HFFChar_Kipfel_v01). The other 26 enabled optional catalog models are never
   auto-downloaded at startup.
 * New menu-only card "模型下载（按需）" (ModelDownloadCard.cs, top-right, 600x450 at 1080p,
   collapsible to a small "模型下载 · 展开" pill; completely inert outside the main-menu
   flow and independent of the guide-hint '不再提示' setting). It lists 5 optional models
   per page from HFFMomo/ModelStaging/model-status.tsv with title, author, size and state:
   下载 (purple) / 更新 (blue, re-check an installed model) / 下载中… and 排队中 (disabled)
   / 待生效 (teal, verified and waiting for restart) / 重试 (amber after a failed job).
   Only a left click on Download/Update/Retry calls RequestModelDownload(id); unclicked
   models are never fetched. Clicks on disabled buttons and inside the card are consumed.
   Footer shows page, installed count and pending count; notices report queueing, success,
   already-up-to-date or failure.
 * ExtensionModelInstaller now runs one serialized background job queue: the Kipfel-only
   startup check runs first, menu requests wait as queued and download one selected model
   id at a time via Deploy-HFFMomoModels.ps1 -StageDir ... -StatusFile ... -FailOnOptionalError
   (PowerShell named splat, stdout/stderr redirected inside PowerShell to
   ModelStaging\download-<id>.log; Windows Job Object cleanup and exit handling preserved).
   New files are hash-verified and staged only, never hot-overwritten; the next launch
   applies them before game load, while already installed models stay in place.
   A failed job is reported as failed and can be retried; stale model-status.tsv is removed
   at startup so the card cannot show last session's 待生效 state for applied models.
 * Deploy-HFFMomoModels.ps1 adds -StatusFile and -FailOnOptionalError: writes an atomic UTF-8
   TSV snapshot (catalog revision, per-model title/author/size, installed/pending/required/
   enabled); stage-only mode never touches live Models and returns non-zero for strict
   optional failures. Manual CLI -Models all / comma lists keep their previous behavior.
 * Startup remains non-blocking for the game: local ApplyStagedModels is fast disk work;
   the PowerShell worker is background/below-normal and is terminated by the job object on
   shutdown. The menu card performs only O(1) stage checks and a throttled TSV read while
   in the main-menu flow.
 * Verified offline only: compile (4 pre-existing warnings), PowerShell parse, real
   PowerShell 5.1 staging into an isolated fake game root, and a Mono harness exercising
   the built runtime DLL end-to-end: EnsureModels returned in ~70-90 ms; startup staged
   only Kipfel; requesting Feibi queued and staged only Feibi; a second launch applied both
   before game load and reported installed=1 pending=0; an installed-model Update check
   completed already-up-to-date; a nonexistent optional id ended in job state failed.
   Not yet tested in the real game.

Version 2.0.8
 * Stop expression sync and cancel model staging on shutdown. The staging
   worker owns the PowerShell and curl process tree in a Windows Job.
 * Model checks and downloads write to HFFMomo/ModelStaging/download.log.
   Complete, verified models are applied on the next launch.

Version 2.0.7
 * Paint-freeze protection for HFFMomo custom models (PaintSafety.cs, new Harmony guards).
   The game's native paint flow bakes every renderer and calls BuildPaddedMesh.GeneratePadded
   for every SkinnedMeshRenderer; its open-edge matching is quadratic in open boundary edges,
   and HFFMomo models have many split/open meshes and extra renderers. AllowPaint=false only
   hid the button: RagdollTexture.LoadFromPreset still forced paintingEnabled=true and could
   load a ModelFull.png saved by an accidental paint session, so the hang could persist after
   restart. 2.0.7 now: (1) skips native RagdollTexture.LoadFromPreset for HFFChar_/HFFHair_
   models and leaves paintingEnabled=false (painted texture/bytes are never read); (2) forces
   RagdollCustomization.AllowPaint=false for those models; (3) blocks CustomizationEditMenu.PaintClick
   for a protected main model, so the paint menu is never entered; (4) defense in depth removes
   protected models from PaintTool.parts after Initialize and skips RagdollPaddedModel.CreatePaddedMesh
   for them. Existing accidental saves are recovered automatically: the stray painted
   MainCharacter/ModelFull.png is renamed to ModelFull.png.hffmomo-saved-paint-<utc>.bak in the
   same folder (kept as backup, never loaded by custom models); vanilla models are untouched.
   Logs are prefixed [HFFMomo.PaintGuard]. Offline build/IL verified only, not yet real-game tested.
Version 2.0.6
 * Performance fix for the menu guide card (PlayerGuideHint): while the card was
   enabled, every OnGUI Repaint called DetectStage(), which ran up to four
   FindObjectOfType<T>() scene scans (CustomizationSelectModelMenu,
   CustomizationEditMenu, CustomizationRootMenu, MainMenu) on the Unity main
   thread every frame - even in gameplay where the card is not shown. On the
   reporting player's machine a fresh single-player run still dropped frames
   with the card enabled; clicking '不再提示' skipped the scans and restored
   full vsync (~162-165 FPS, 1% low 162). The card content and artwork are
   unchanged. Stage detection is now O(1) and event-driven instead of polling:
   it first checks MenuSystem.instance.state. Outside MenuSystemState.MainMenu
   (normal gameplay, pause menu, free-roam, loading) it returns immediately -
   no FindObjectOfType<T>, no scene scan and no polling timer at all. In the
   main-menu flow it reads the game's own MenuSystem.activeMenu reference and
   maps MainMenu -> 1, CustomizationRootMenu -> 2, CustomizationEditMenu -> 3,
   CustomizationSelectModelMenu (and every other active menu) -> hidden. The
   game updates activeMenu in FadeInForward/FadeInBack and clears it in
   ExitMenus/HideMenus, so page changes are reflected immediately without any
   throttle or input invalidation. Dismissed cards still return before any
   lookup; the lightweight F11 input check and F11 toast/hotkey are untouched.
   Verified offline only (compile and IL inspection); the new DLL needs an
   in-game run to confirm.

Version 2.0.5
 * Guide card: added a small top-right pill button "不再提示" (do not show again).
   It is 93x24 px at 1080p / 67x20 px at 720p (top-right inside the card,
   clear of the title); the card stays 600x204 at 1080p and all six text lines
   are unchanged. Clicking it hides the menu guide card immediately and
   persists guideHintDisabled=true in <game>/HFFMomo/runtime-settings.json,
   the same local-only file used for physicsEnabled. Existing settings files
   without this key default to showing the card. The hidden choice survives
   restarts and runtime updates and does not disable the F11 physics toggle,
   its toast, model downloads, expressions, multiplayer or any other feature.
   A 2.6s toast confirms '提示已关闭 · 不再自动显示'. To restore the card later,
   edit the local settings file to "guideHintDisabled": false (or delete the
   file; deleting it also resets physicsEnabled to its default true).
 * Verified offline: runtime compiled; a Mono harness loading the built DLL
   read legacy settings (physicsEnabled=false, no guide key) as visible,
   dismissed it once, wrote both keys, then two fresh processes loaded
   guideHintDisabled=true while a physics toggle preserved the hidden flag.

Version 2.0.4
 * Guide card lifted instead of made taller (user correction): base height is
   back to 272 and width stays 800 at CardScale 0.75, so the compact 600x204
   card at 1080p keeps its old fonts(16/20/17/17/14)/lines. Bottom offset base
   88*s = 66px at 1080p (was 26px), lifting the whole card 40px; right margin
   stays 26px. A bottom-right pill button on the credit row toggles optional
   hair/tail physics: violet '暂停物理解算 · F11' when running, amber
   '恢复物理解算 · F11' when paused. F11 works in game too; a 2.6s amber toast
   (380x48px @1080p, above the F8 hint area) confirms '物理解算已暂停 · F11 恢复'
   or '物理解算已恢复 · F11 暂停'. Pausing is local-only and persisted in
   <game>/HFFMomo/runtime-settings.json; it never uninstalls models, stops
   automatic model checks/updates, or disables the base skeleton. Only the
   Kipfel/Jinmei/Feibi hair+tail solver Simulate jobs are skipped (workers sit
   idle); faces, expressions, multiplayer and F8 controls keep working. On
   resume the solvers invalidate old mailbox state and restart from the current
   skeleton pose. Ear idle animation is not part of physics and stays on.
 * Startup/update hitch fix: ExtensionModelInstaller no longer blocks the main
   thread in WaitForExit up to 10 minutes. ApplyStagedModels runs first (local
   directory swap before workshop load, rollback to previous folder on failure,
   backup in HFFMomo/ModelStaging/_applied), then PowerShell runs hidden in the
   background and output is pumped to the log from PlayerGuideHint.Update.
   Stage-only mode never creates or modifies live Models: valid local files are
   reused read-only, missing files are downloaded to _partial_<id>, every file
   is re-verified (size+SHA-256), .hffmomo_ready marks a complete package and
   it is renamed to <id> only when complete. A newly downloaded model is thus
   available on the NEXT launch, not mid-session; the very first startup after
   this change has no staged package and just checks/downloads in background.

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
