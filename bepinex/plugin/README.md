# HFFMomo runtime plugin (BepInEx x64)

本目录是 HFFMomo 自己仓库内的运行时插件发布位置；YxMod 侧只提供加载/扩展入口，不再把 HFFMomo 插件逻辑写进 YxMod 仓库。

- 当前插件：`HFFMomo.Plugin.dll`，版本 `0.9.2-local`，102,400 B，SHA256 `91520518bbc97f88b74939b8a7ff2295f02dcfb23094953f93fc3783195ee268`。
- 清单：`plugin_manifest.json`（版本、哈希、安装目标、下载源顺序 Gitee → GitHub raw → jsDelivr）。
- 源码快照：`source/`（`HFFHairPatch.cs`、`ExpressionSync.cs`、`HFFMomoBepInExPlugin.cs`、`SkinFallback.cs`、`ModelAutoInstaller.cs`、`AutoUpdateHook.cs`、编译脚本）。
- 模型与模型清单仍由本仓库 `models/` 管理（`models/hffmomo_models.json`，三种模型）。

## 0.9.2-local 内容

- 保持 0.9.1 的自定义整身模型、骨骼驱动、头发/尾巴动态、眨眼与口型、SkinFallback v2、Gitee 优先模型自动下载。
- 新增 `ExpressionSync`：Kipfel（10 模式）与金妹Q版（9 模式）的 Alt+滚轮选择通过独立 Steam P2P 频道 3 的小可靠包在双方均安装 0.9.2+ 时同步；房主转发并给后加入者补发快照；自动眨眼仍由本机计算；奶龙不参与。
- 同步包最大 391 字节，不进入 HFF 的 0/1 频道或 YxMod ModChannel 的 2 频道，不进入 YxMod「超大包保护」只检查频道 1 大包的分支。
- 离线校验：Unity Mono mcs 编译通过；对成品 DLL 的封包/解包反射测试通过（`EXPRSYNC PACKET REFLECT TEST OK`）。双人实机目视尚待验证。

## 玩家/集成方安装

1. 游戏为 64 位 x64 环境 + 官方 BepInEx 5.4.23.6 x64（YxMod wrapper 4.0.0）。
2. 从 Gitee 优先、GitHub raw / jsDelivr 备用下载 `bepinex/plugin/HFFMomo.Plugin.dll` 并校验 SHA256，放入 `BepInEx/plugins/HFFMomo.Plugin.dll`。
3. 模型首次启动由插件自动从本仓库 `models/hffmomo_models.json` 下载到 `Human_Data/Workshop/Models/`。
4. 联机双方更新到同一新版插件后，Kipfel/金妹的 Alt+滚轮表情才互见。

> 旧根目录 `autoupdate.txt`、`manifest.json`、`releases/HFFMomo_Setup_v8.4.zip` 是 v8.4 静态 DLL 方案的历史归档，不适用于本 BepInEx 0.9.2 插件；Gitee 镜像需与 GitHub main 同步后才会包含本目录。