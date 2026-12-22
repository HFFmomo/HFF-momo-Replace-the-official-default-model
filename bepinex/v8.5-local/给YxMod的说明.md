# HFFMomo × BepInEx × YxMod 本地兼容交接说明（v8.5-local）

## 一句话
- 游戏：Human Fall Flat x86 Unity Mono（Unity 2017.4.13f1）。
- 已在 HFFMomo 本机实测：**BepInEx 5.4.21 x86（Doorstop 5）先预加载 → 再启动 YxMod → HFFMomo 插件加载成功**；YxMod 日志出现 `[YxMod] Mod injected successfully after scene change.` / `YxMod 加载成功!`，HFFMomo 的 Kipfel 扩展正常绑定、注册头发/尾巴/表情/手臂与序列化兜底。
- 目标：用 BepInEx + HarmonyX 运行时补丁取代旧版硬改 `Assembly-CSharp.dll`；YxMod 原文件不改。

## 兼容关键点（给 YxMod 作者）
1. **启动顺序必须 BepInEx 预加载先、YxMod 后**。若先启动 YxMod，它的 `SceneManager.activeSceneChanged` 会过早加载 UnityEngine.CoreModule，BepInEx 5.4.21 会跳过该程序集补丁，Chainloader 永不启动，游戏白屏且没有 LogOutput.log。
2. 当前链引导 `HFFMomoChain.dll` 的 `Doorstop.Entrypoint.Start()` 正是做这件事：
   - 调 BepInEx 5.4.21 的 `BepInEx.Preloader.PreloaderRunner.PreloaderPreMain()`（先补齐 `DOORSTOP_INVOKE_DLL_PATH`、`DOORSTOP_PROCESS_PATH`、`DOORSTOP_MANAGED_FOLDER_DIR`、`DOORSTOP_DLL_SEARCH_DIRS`）；
   - 预加载返回后再加载游戏根目录 `YxModDll.dll` 并调用 `Doorstop.Entrypoint.Start()`；
   - 若 BepInEx 失败则回退到只启动 YxMod。日志写到游戏根 `BepInEx\HFFMomoChain.log`。
3. 必须用配套 **Mono.Cecil 0.10.4**（不能换 0.11.4）：0.11.4 与 0Harmony/MonoMod.Utils 22.1.29.1 签名不兼容，会在 Harmony `AccessTools` 抛 `MissingMethodException: Mono.Cecil.GenericParameter.get_Constraints`。
4. 不要用 BepInEx 5.4.23.6 x86：其预加载器依赖 netstandard 2.0，而游戏 Managed 目录没有；5.4.21 可正常运行。
5. 插件 `[BepInPlugin]` 版本必须是合法三段式（当前用 `0.9.0`；`0.9.0-local` 会让 BepInEx 直接跳过插件）。
6. Harmony 反射目标 `HumanAPI.RagdollPresetMetadata.Deserialize(byte[])` 是 **static** 方法，查找 flags 必须包含 `BindingFlags.Static`（BindToSkin/Bind/Serialize 是实例方法）。

## 部署布局（deploy 可直接合并到游戏根）
```
游戏根/
  winhttp.dll                    # x86 Doorstop 5 代理（来自 BepInEx 5.4.21 x86 包；22,528B）
  doorstop_config.ini            # target_assembly=BepInEx\core\HFFMomoChain.dll
  .doorstop_version              # 5
  BepInEx/
    core/                        # BepInEx 5.4.21 x86 core + 配套 Mono.Cecil 0.10.4 + HFFMomoChain.dll
    plugins/HFFMomo.Plugin.dll   # HFFMomo + HarmonyX 运行时补丁
    config/BepInEx.cfg           # 默认配置；已有配置时可不覆盖
```
备注：本包不包含 `YxModDll.dll`（游戏里保持原文件不动，SHA256 `ef00fd4c…ab04c8`）。如果 YxMod 自身有自己的代理 DLL / 启动器，请把本链引导的‘先 BepInEx 后 YxMod’顺序合并进你们的启动流程，而不是直接双开代理。

## HFFMomo 插件做了哪些运行时补丁（HFFMomo.Plugin.dll，0.9.0）
- `HumanAPI.RagdollCustomization.BindToSkin` transpiler：替换 4 个调用点为 `HFFHairPatch.RuntimeHelpers`（EnsureRagdoll / BindRagdollModel / KeepBundle / LoadBundleCached，匹配计数各=1）。
- `CustomizationSelectModelMenuItem.Bind(int,object)` transpiler：整方法替换为 `HFFHairPatch.UiHelpers.Bind`。
- `RagdollPresetMetadata.Serialize()` transpiler：头和每个返回前调用 `HFFHairPatch.SkinFallback.BeforeSerialize/AfterSerialize`（1 个返回点）。
- `RagdollPresetMetadata.Deserialize(byte[])` transpiler：每个返回前插 `dup; call SkinFallback.AfterDeserialize`（1 个返回点）。
- 本地插件版本 `v8.5-local`：表情热键为 **Alt+滚轮**，手臂/手掌 v8.5-local 目标掌心对齐，Kipfel 头发+尾巴 v7.4 求解器，1.1 倍缩放等既有功能全部随插件编译。

## 实机验证证据（2026-12-22 20:10:03，本地游戏 PID 30588，Responding=True）
- `BepInEx\LogOutput.log`：`1 plugins to load`、`Loading [HFFMomo Kipfel 0.9.0]`、`BindToSkin transpiler: ensure=1 bind=1 keepBundle=1 loadCached=1`、`Serialize transpiler inserted into 1 return path(s).`、`Deserialize transpiler inserted into 1 return path(s).`、`All runtime patches applied successfully.`
- 游戏 `output_log.txt`：`[YxMod] Mod injected successfully after scene change.`、`YxMod 加载成功!`；`[HFFHairPatch] Attached RagdollModel to full-body HFFChar_Kipfel(Clone)`、`Kipfel visual rig scale set to 1.10`、`Arm dir retargeting v5b enabled=True`、`Hand retarget v8.5-local mode=target-palm-align`、`Driver mode=FK_TORSO_ARMS_LEGACY_LEGS bones=173`、`Kipfel hair+tail solver v7.4 initialized ... hair=65 ... dynamic=48 pinned=23`、`Kipfel face system v8.5-local initialized ... shapes=10 ... input=hold-Alt + mouse-wheel cycle`、`Kipfel tail dynamics v7.4 active`。
- 错误扫描 `Exception / NullReference / Missing / The referenced script / async texture load / failed to load / IndexOutOfRange` 全 0。
- 本机完整日志快照保存在 HFFMomo 工程 `logs\runtime_bepinex_success_startup.log`、`logs\bepinex_success_LogOutput.log`（未放入本 zip 以减少无关用户信息）。

## 当前本机文件状态 / 注意
- `Human_Data\Managed\Assembly-CSharp.dll` 已恢复为游戏原版 2,664,448B SHA256 `501fcd606b87f67e22b081f80e9543d80fa68e74c1185a0cbca20eb0a0d2ec82`。
- 旧 `Human_Data\Managed\HFFHairPatch.dll` 已删除。
- 原版 `winhttp.dll` 在工程 `backup\working_v85_local_pre_bepinex\`；游戏根的 `winhttp.dll` 已替换为 Doorstop 5 x86 代理。
- 本机更新器 exe 仍改名为 `HFFMomoUpdater.exe.local_validation_disabled`（本地测试保护）；旧版自动更新/安装器/卸载器还是静态 DLL 方案，**尚未适配 BepInEx**。YxMod 侧接入后，剩下的一键部署/更新脚本接口由你们整合。
- GitHub / Gitee 仓库和线上 feed 未推送、未改动；本机实机目视（Alt+滚轮、轮盘文字、手掌朝向、YxMod 功能、联机无扩展玩家默认小人兜底）仍待用户确认，未发布。

## 本包内容
```
deploy/                         # 可直接合并到游戏根的 BepInEx + Doorstop + HFFMomo 插件
source/patch/bepinex/HFFMomoChain.cs
source/patch/bepinex/HFFMomoBepInExPlugin.cs
source/patch/HFFHairPatch.cs    # 插件主体（RamuneDriver/KipfelHairDriver/KipfelFaceDriver/RuntimeHelpers）
source/patch/AutoUpdateHook.cs
source/patch/SkinFallback.cs
source/scripts/compile_bepinex_plugin.ps1   # 本机编译脚本（路径为 HFFMomo 机器，可作参考）
source/scripts/stage_bepinex_chainfix.ps1   # 本机部署 staging 脚本
给YxMod的说明.md
```

## 校验哈希（SHA256）
- `HFFMomo.Plugin.dll` 67,584B：`f594ee4eeecdd2d54998d7d62150bf3c2b4374a70d6ceb86bc7da9dced454999`
- `HFFMomoChain.dll` 7,168B：`873b21d65593171513f2510f27a62b516702cf4418406e40f4dcceb1c2dd7c025`
- `winhttp.dll`（Doorstop 5 x86）22,528B：`a7dbf78f320144421fd964ef8d06c18b5b85ae419e7bda563360498f508185bd`
- 原版 `Assembly-CSharp.dll` 2,664,448B：`501fcd606b87f67e22b081f80e9543d80fa68e74c1185a0cbca20eb0a0d2ec82`
- `YxModDll.dll`（未动）3,521,536B：`ef00fd4c7cae56562d8df0fda89546f13519834d4f984db82001a1034aab04c8`