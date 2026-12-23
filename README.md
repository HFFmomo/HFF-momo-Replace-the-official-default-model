# HFF-momo：Human Fall Flat 角色模型 · 一键部署 + 启动时自动更新

> **2026-12-23 当前 BepInEx 版本（插件 0.9.2-local）**：本仓库现在是 HFFMomo 的维护源头。BepInEx x64 插件、源码快照、版本清单在 [`bepinex/plugin/`](bepinex/plugin/)（当前 `HFFMomo.Plugin.dll` 102,400 B，SHA256 `91520518bbc97f88b74939b8a7ff2295f02dcfb23094953f93fc3783195ee268`，含 Kipfel/金妹表情联机同步）；模型与模型清单在 `models/`。YxMod 侧只负责提供 BepInEx 加载/扩展入口，不再把 HFFMomo 功能反复写进 YxMod；后续插件更新也从本仓库清单拉取。
>
> **下面 v8.4 章节仅为旧静态 DLL / 旧一键安装器历史归档**，其中的 `autoupdate.txt`、`releases/HFFMomo_Setup_v8.4.zip` 不适用于 BepInEx 0.9.2 插件。下载顺序以 Gitee 为首选，Gitee 缺失或落后时由脚本回退 GitHub raw 与 jsDelivr；Gitee 仓库需与 GitHub main 同步后才会出现 `bepinex/plugin/` 最新文件。

当前发布：**v8.4（历史归档）**（Kipfel 全身模型整体放大 1.1 倍 + 按住 Ctrl + 滚轮切换表情 + 层级式手臂重定向、手随前臂 + 头发/尾巴动态 + 无 Mod 玩家默认小人兜底，游戏 Build `v109791198`，Unity 2017.4.13f1，Steam 版）。

> **v8.5-local（BepInEx 迁移本地验证归档，非自动更新版）**：BepInEx/Harmony 加载、Alt+滚轮切表情、手掌朝向修复的本地验证源码与交接包已归档在 [`bepinex/v8.5-local/`](bepinex/v8.5-local/) 与 [`releases/HFFMomo_BepInEx_Handoff_v8.5-local_20261222.zip`](releases/HFFMomo_BepInEx_Handoff_v8.5-local_20261222.zip)。该版本尚未接入本仓库的自动更新器/一键安装器，下面的公开稳定发布与 `autoupdate.txt` 仍为 **v8.4（静态 DLL 方案）**，请勿把本归档手动覆盖进正在使用的旧安装；详见[第九节](#九v85-local-bepinex-迁移本地验证归档)。

从 v8.0 开始玩家不再需要保留本地启动器或反复下载脚本：
**新玩家只需下载一次 zip、双击一次「一键部署.bat」，之后每次启动游戏自动从本仓库检查并更新。**

---

## 一、玩家怎么用（只需做一次）

1. 下载本仓库的 [releases/HFFMomo_Setup_v8.4.zip](releases/HFFMomo_Setup_v8.4.zip)（或管理员直接发的一键包；已装 v8.0 / v8.1 的玩家无需重装，启动游戏即会自动更新）。
2. 把 zip **完整解压**到任意文件夹。
3. **完全退出游戏**，双击 **`一键部署.bat`**：
   - 自动查找 Steam 的 Human Fall Flat；找不到时会提示输入游戏目录（含 `Human.exe` 的文件夹）。
   - 校验游戏版本 `v109791198` 与程序集；需要写入权限时会弹出 UAC，请点“是”。
   - 把补丁运行库、自动更新器与 Kipfel 模型安装到游戏目录，备份原版程序集。
   - **不会启动游戏**。看到“部署成功”后按任意键关闭窗口即可。
4. 正常启动游戏：**编辑角色 → 模型 → Kipfel · 全身初版 → 应用**。
   游戏内**按住 Ctrl 不松开，滚动鼠标滚轮**切换表情：滚轮上 = 上一个，滚轮下 = 下一个（循环）；松开 Ctrl 关闭轮盘。默认状态保留自然眨眼。
5. 想彻底还原：完全退出游戏后双击压缩包里的 **`一键卸载.bat`**。

> 每个想看到 Kipfel 外观的玩家（包括联机好友）都需要各自部署一次。动态效果由各客户端本地模拟。
> 未部署本包的玩家看到的是游戏默认小人（v8.1 起发送端自动兜底，不再隐形）；部署了同版本的玩家才能看到 Kipfel。

---

## 二、启动时自动更新（无需运行本地脚本）

部署后游戏目录里会有：

- `Human_Data/Managed/Assembly-CSharp.dll`：原版程序集 + HFF-momo 的 IL 补丁；在 `Multiplayer.App.Awake` 中只调用一次 `HFFHairPatch.AutoUpdateHook.EnsureStarted()`。
- `Human_Data/Managed/HFFHairPatch.dll`：运行时功能 + 自动更新钩子。
- `Human_Data/Managed/HFFMomo/HFFMomoUpdater.exe`：独立的小型自动更新进程（.NET Framework 4.x，无额外依赖）。
- `Human_Data/Managed/HFFMomo/sources.txt`：更新源顺序。
- `Human_Data/Workshop/Models/HFFChar_Kipfel_v01/`：Kipfel 模型包（`data`、`metadata.json`、`thumbnail.png`）。

工作流程：

1. 启动游戏时，补丁以隐藏窗口启动 `HFFMomoUpdater.exe --game-pid <pid> --game-dir "<游戏目录>"`；钩子任何异常只写日志，不影响游戏启动。
2. 更新器读取 `sources.txt`（bootstrap 默认顺序），**按顺序尝试**：
   - GitHub raw：`https://raw.githubusercontent.com/HFFmomo/HFF-momo-Replace-the-official-default-model/main/`
   - jsDelivr（Fastly）：`https://fastly.jsdelivr.net/gh/HFFmomo/HFF-momo-Replace-the-official-default-model@main/`
   - jsDelivr（cdn）：`https://cdn.jsdelivr.net/gh/HFFmomo/HFF-momo-Replace-the-official-default-model@main/`
   前一个源超时/404/哈希不符会自动切换到下一个，然后带时间戳参数读取 **`autoupdate.txt`**。feed 内每个文件还附有 Gitee 候选 URL；若 Gitee 镜像落后导致大小或哈希不符，会自动回退到 GitHub。
3. 比较版本与本地每个文件的 SHA256，只下载有变化的文件；边下载边校验大小与 SHA256，第一镜像失败自动回退到同一文件的其他镜像。
4. **游戏运行期间只下载、不替换正在使用的文件**；等游戏进程退出后再应用（失败自动回滚，状态不变）。
5. 更新落地后**下次启动游戏生效**。已是最新时直接退出，不做任何替换。

状态与日志（都在用户目录，不在游戏目录）：

- 版本/安装记录：`%LOCALAPPDATA%\HFFMomo\state.ini`（当前状态版本应为 8.4）
- 下载暂存与事务备份：`%LOCALAPPDATA%\HFFMomo\staging`、`transactions`
- 更新日志：`%LOCALAPPDATA%\HFFMomo\logs\updater.log`
- 临时关闭自动更新（排障用）：设置环境变量 `HFFMOMO_DISABLE_AUTOUPDATE=1` 后再启动游戏。

### Gitee 镜像状态

- Gitee 公开仓库：`https://gitee.com/hffmomo/HFF-momo-Replace-the-official-default-model`（默认分支 `main`）。v8.0 / v8.2 曾人工同步并实测；该仓库不是自动镜像，v8.4 发布后若 Gitee 尚未同步 main，其 raw 内容可能仍是旧版。
- 为避免旧 feed 导致无法升级或降级，v8.1 起的 bootstrap `sources.txt` **先读取 GitHub raw，再回退 jsDelivr，当前不把 Gitee 作为 feed 检查源**；feed 内单个文件仍带 Gitee 候选 URL，旧文件大小/哈希不符会自动改用 GitHub。
- Gitee 同步可由仓库主人在 Gitee 页面手动同步/推送 main；若 Gitee 仍落后，对已安装 v8.0 的旧用户可让其在首次安装时使用新版 zip 覆盖部署，或由仓库主人在 Gitee 同步后再启动自动更新。

---

## 三、一键卸载

1. 退出游戏（若卸载脚本发现该游戏仍在运行，会先请求关闭窗口；超时未关闭则停止并提示手动退出）。
2. 双击 **`一键卸载.bat`**（或压缩包内同款脚本），必要时确认 UAC。
3. 行为：
   - 将 `Assembly-CSharp.dll` 恢复为原版（哈希 `501fcd60…d2ec82`）并校验。
   - 按 `state.ini` 记录，逐个校验并删除 HFF-momo 安装的运行时/模型文件；自动更新新加的文件也会一并清理。
   - 删除空掉的 `Managed/HFFMomo`、模型目录；若模型目录里还有非本工具文件则保留。
   - 全部清理干净后删除自己的 `%LOCALAPPDATA%\HFFMomo` 状态目录。
   - 若 `Assembly-CSharp.dll` 被未知第三方改成不属于原版/本工具已知版本的哈希，会拒绝卸载以免误伤。
4. 不触碰：`winhttp.dll`、`YxModDll.dll`、YxMod 配置/缓存、Steam 存档、其他工坊/本地模型、`%LOCALAPPDATA%\KipfelHFF` 旧状态。

---

## 四、兼容范围与限制

- 仅支持 `BuildVersion.txt = v109791198`。Steam 更新游戏后，需要等待发布适配新版本的新 zip；旧包会拒绝部署。
- 首次部署前必须是**原版 Assembly-CSharp.dll**，或**已知的 HFF-momo 旧版**（v7.5 `06cec6cf…5af6`、v8.0 `46a50a00…9a03`，以及 v8.1–v8.4 共用的程序集补丁 `9badbc23…90a3`）。被其他 Mod 改成未知哈希时安装器会拒绝覆盖，避免冲突。
- 自动更新器自身 `HFFMomoUpdater.exe` 与 `sources.txt` **不参与自更新**（稳定启动器设计）；它们固定来自 bootstrap zip。后续更新内容通过 `autoupdate.txt` 增量分发（运行库、模型及未来新增的 `Human_Data` 下白名单资源）。
- 更新器目标白名单：仅 `Human_Data\Managed\` 与 `Human_Data\Workshop\Models\`，拒绝绝对路径、`..`、`HFFMomo` 目录、YxMod/代理加载相关文件名。
- 如果使用旧 v7.5 一键包/旧本地启动器，它们会与本 bootstrap 的托管文件/状态命名不完全相同；建议直接用 v8.4 的 `一键部署.bat` 覆盖升级（旧版自有文件会被接管，卸载时不会残留旧补丁），不要再同时运行旧启动器。

---

## 五、仓库结构（v8.4）

```text
autoupdate.txt                         # 自动更新器唯一 feed（每次带时间戳参数读取）
releases/HFFMomo_Setup_v8.4.zip        # 新玩家一键部署/卸载包（约 8.4 MB）
runtime/Managed/
  Assembly-CSharp.dll                  # 原版 + HFF-momo 补丁（含自动更新钩子）
  HFFHairPatch.dll                     # 运行时补丁（含自动更新钩子）
  Assembly-CSharp.original.dll         # 原版备份（仅用于卸载恢复/校验）
models/HFFChar_Kipfel_v01/
  data                                 # Unity 2017.4.13f1 AssetBundle：Kipfel 三分件
  metadata.json                        # type=ModelFull, model=HFFChar_Kipfel
  thumbnail.png
releases/Kipfel_OneClick_v7.5.zip      # 历史归档，新流程不读取
manifest.json / manifest-v2.json      # 旧本地启动器清单，历史归档；v8.0 自动更新器不读取
launcher/                             # 旧固定本地启动器，历史归档
latest.json                           # 旧版通知清单，历史归档
```

### `autoupdate.txt` 格式（维护者）

```text
schema=1
product=hff-momo
version=8.4
gameBuild=v109791198
notes=版本说明（单行）
file=<游戏内目标路径>|<字节数>|<sha256>|<url1>;<url2>;<url3>
```

当前 v8.4 feed 包含 5 个文件：`Assembly-CSharp.dll`、`HFFHairPatch.dll`、`data`、`metadata.json`、`thumbnail.png`。每个文件给 Gitee / GitHub raw / jsDelivr 三条 URL（附 `?v=8.3.1` 避免旧缓存），更新器按顺序回退。更新器首读 GitHub；文件下载若某源失败或哈希不符则自动回退下一源（Gitee 镜像落后时自动回退 GitHub）。生成器在项目工作区 `scripts/build_repo_feed.py`。

发新版流程（已有 v8.0 及以后版本的玩家启动游戏即可自动升级到 v8.4，不用重新下载 zip）：

1. 在游戏里验证并重新构建运行库/模型（`HFFHairPatch.dll`、`Assembly-CSharp.dll`、模型包）。
2. 运行生成器：更新 `runtime/Managed`、`models` 文件、`autoupdate.txt`（提升 version/notes/文件哈希/URL 的 `?v=`），并按需把新 bootstrap zip 放进 `releases/`；同步新 zip 内 payload 供新玩家首次安装。
3. Git 提交并推送 `main`。
4. 玩家启动游戏 → 更新器在后台下载并校验 → 退出游戏后应用 → 下次启动生效。

> 注意：如果新版本修改了 **更新器 exe 自身/引导脚本/补丁钩子 ABI**，旧 bootstrap 的更新器无法自更新，需要发布新 zip 让玩家重新部署；普通模型、功能 DLL 和资源更新不需要。

---

## 六、v8.4 内置内容（继承自已验证的 v7.5）

- Kipfel 全身模型：43,799 顶点 / 66,781 三角形 / 173 源骨 / 25 材质，单个 `ModelFull` 但渲染拆为三分件：
  - `KipfelBody`：身体、服饰、背包、尾巴、配饰；
  - `KipfelHair`：长发（65 根头发骨中 44 根动态骨，Verlet 发链、重力、向后风、阻尼、14 个身体胶囊避让、地面约束）；
  - `KipfelHat`：帽子/鱼骨发饰/蝴蝶结，刚性随头，不飘。
- 尾巴：`しっぽ3..6` 4 根动态骨，向后上方飘动并左右摆动。
- 自然眨眼：PMX `まばたき` → BlendShape `Blink`（3,347 顶点），随机间隔 2.2～5.8 秒，约 14% 概率双眨。
  - 本地玩家**按住 Ctrl 不松开 + 滚动鼠标滚轮**循环切换 10 个表情（默认 → 微笑 → 开心 → 惊讶 → 生气 → 难过 → 委屈 → 星星眼 → 晕 → 俏皮吐舌）：滚轮上 = 上一个，滚轮下 = 下一个，松开 Ctrl 关闭轮盘；不滚动松开则保持原表情。轮盘只做可视化提示，**不再解锁/依赖系统鼠标指针，也不改写 MenuSystem 输入状态**。9 个表情全部由源 PMX 形态键合成，共 10 个 BlendShape；闭眼/单眼表情期间暂停自动眨眼，其余保留自然眨眼。远程玩家不打开轮盘，仍显示自己的表情/眨眼。
- 模型缩放：Kipfel 整身在绑定根节点绕地面原点放大 **1.1 倍**（不改源网格与骨架参数，驱动自动适配），解决与默认 HFF 小人并排偏小的问题。
- 无扩展玩家兜底：发送皮肤序列化时把本工具整身模型路径临时替换为官方 `builtin:HumanDefaultBody` 并在 description 写入 `[hffmomo-full:mdl:HFFChar_...]` 标记；未装本包的玩家看到默认 HFF 小人（不隐形）；v8.1 及以后客户端反序列化时若本机仓库有同一整身模型则恢复 Kipfel，没有则保留默认小人。不改变网络字节长度/CRC。
- 联机修复：远程绑定使用游戏原生 `bindPose` 并在绑定后检查 3 帧，修复首次进房浮空/腿抽搐。
- 手臂按 HFF 比例拉长；全不透明 `HFFCustom/WholeBody`（仅 `Bag_alpha` 用 `WholeBodyCutout`），不再有透视感。
- **v8.4（当前）**：
  - 表情轮盘改为 **Ctrl+滚轮**：按住 Ctrl 打开（屏幕中央轮盘按扇区显示，标签位于对应扇区内），滚动切换并立即显示表情，松开关闭；完全不碰 Cursor/MenuSystem，不再出现鼠标锁死或轮盘指针不动。
  - 手臂重定向改为层级式：上臂做 roll-neutral 最短弧重定向；前臂继承上臂旋转后在肘部仅做弯曲修正 `R_fore = FromToRotation(R_arm*F0, f)*R_arm`；腕/手/五指及袖口跟随前臂，**不再使用 HFF 球形手关节（driver 6/12）的自旋**——旧版正是它导致手掌乱转、袖口扭曲。肩锁骨仍跟胸，腿/发/尾驱动不变。
  - 在 1.1 倍整体缩放下的手臂长度补偿（v8.3 模型包）保留；头发/帽子/尾巴、不透明队列、联机兜底与自动更新不变。

### v8.4 关键文件哈希

| 文件 | 字节数 | SHA256 |
|---|---:|---|
| `releases/HFFMomo_Setup_v8.4.zip` | 8,387,045 | `5168792ef298e87caac1ac7d3a047f2ec0202e424ee62eeec943df0ddb5afb6d` |
| `Human_Data/Managed/HFFMomo/HFFMomoUpdater.exe`（zip 内） | 29,184 | `4e7212f565228ebd6e2eeb168200738e9ef41278a8508706c1428b6b31834235` |
| `runtime/Managed/Assembly-CSharp.dll` | 2,626,560 | `9badbc2399091bcd7e9e3af419351485539f5320d765c363de5702ab531a90a3` |
| `runtime/Managed/HFFHairPatch.dll` | 57,344 | `3c72dce685b98364f2b47092f203cea2a8a300679bc3898ea8fa35d291a6071d` |
| `models/HFFChar_Kipfel_v01/data` | 7,615,841 | `150b768922ed78f26897ec22b77d4ef05de6af023ad9f743162fc018ed4c61af` |
| `models/HFFChar_Kipfel_v01/metadata.json` | 551 | `aeaf0503b18ca67e1cbb6f15fae33a6465de5fbd0ef0b2fda6d777b6778ed33c` |
| `models/HFFChar_Kipfel_v01/thumbnail.png` | 138,746 | `f543aec9fe27e1c398695f7fe6fcdbc8dccd41c11b83f3f989473da69f6ca100` |
| `autoupdate.txt` | 3,022 | `31e99109cd2572c3bc083faad50ad0ab09cffba33338a0e3d2f09211e0c9b213` |
| 原版 `Assembly-CSharp.original.dll` | 2,664,448 | `501fcd606b87f67e22b081f80e9543d80fa68e74c1185a0cbca20eb0a0d2ec82` |

---

## 七、测试记录（沙盒，不涉及真实游戏目录）

- 更新器单元/故障测试：已是最新无操作、增量下载与新文件、第一镜像 404 回退、路径穿越拒绝、未知程序集拒绝、等待游戏进程退出、移除文件、锁定文件导致事务回滚、状态目录不一致、不可达源不崩溃 → 全部通过。
- 打包后 zip 端到端：
  - 原版游戏 → 运行包内 `Install.ps1`（一键部署.bat 调用）→ 7 个目标哈希全匹配、原版备份正确、YxMod/winHttp/其他 Mod/其他模型哨兵不变、不启动游戏 → 重装幂等；
  - 安装后的 `HFFMomoUpdater.exe` 经本地 HTTP 测试（第一源 404 回退第二源）更新到 8.5 沙盒 feed（新增模型文件 + 替换运行库/模型），状态更新；
  - 运行包内 `Uninstall.ps1` → 恢复原版 501F、删除原始与更新新增的全部自有文件、清理空目录和状态目录、哨兵不变；
- 2026-12-22 v8.1 沙盒复测：`ALL SETUP E2E TESTS PASS`（新装 v8.1 → 本地 HTTP feed 8.2 增量更新并新增文件 → 卸载；未知 Assembly 零写入；旧 v7.5 覆盖升级 v8.1 + 卸载；哨兵及真实游戏二进制未变）。
- 2026-12-22 v8.4 沙盒复测：`ALL SETUP E2E TESTS PASS`（新装 v8.4 → 本地 HTTP feed 8.5 增量更新并新增文件 → 卸载；未知 Assembly 零写入；旧 v7.5 覆盖升级 v8.4 + 卸载；哨兵及真实游戏二进制未变）。
- 2026-12-22 v8.2 沙盒复测（历史）：`ALL SETUP E2E TESTS PASS`（新装 v8.2 → 本地 HTTP feed 8.3 增量更新并新增文件 → 卸载；未知 Assembly 零写入；旧 v7.5 覆盖升级 v8.2 + 卸载；哨兵及真实游戏二进制未变）。
  - 未知 Assembly 场景被拒绝且零写入；旧 v7.5 已修补游戏的升级/卸载通过；真实游戏二进制哈希在沙盒测试前后未变。
- 真实电脑还原与 zip 实机验证由仓库主人在本地执行（见交付说明）；本仓库不包含任何玩家本地状态。

---

## 八、版权与来源

- Kipfel 模型源：BOOTH / VRChat 角色，PMX 转换 `キプフェル-PMX格式_by_银河9612`；仅供本地外观转换与个人娱乐，版权归原作者所有，请勿商用或二次分发模型资产。
- HFF-momo 只修改/分发本工具的运行补丁、自动更新器与转换后的本地模型数据。v8.4 及此前公开发布包不包含 `winhttp.dll`、`YxModDll.dll` 或任何代理加载 DLL；v8.5-local 交接归档包含 BepInEx 5.4.21 x86 官方 Doorstop 的 `winhttp.dll` 供 YxMod 侧接入验证，不包含 `YxModDll.dll`，也未改动任何用户仓库或线上 feed。

---

## 九、v8.5-local：BepInEx 迁移本地验证归档

状态：**本地验证 / 待接入发布，不是公开自动更新版**。本仓库的 `autoupdate.txt`、`runtime/`、`releases/HFFMomo_Setup_v8.4.zip` 仍保持 v8.4 稳定发布不变；旧更新器/安装器/卸载器尚未适配 BepInEx，本机测试时更新器已临时停用。

### 改动
- 加载方式：从硬改 `Human_Data\Managed\Assembly-CSharp.dll` + `Managed\HFFHairPatch.dll`，迁移为 **BepInEx 5.4.21 x86（Doorstop 5） + HarmonyX 运行时补丁**；游戏原版 `Assembly-CSharp.dll`（2,664,448B，`501fcd60…d2ec82`）已恢复，旧托管 `HFFHairPatch.dll` 已移除，`YxModDll.dll` 保持原样。
- 插件 `HFFMomo.Plugin.dll` 版本 `0.9.0`：Harmony 转译 `RagdollCustomization.BindToSkin`、`CustomizationSelectModelMenuItem.Bind`、`RagdollPresetMetadata.Serialize()` 与 `Deserialize(byte[])`，由 `HFFHairPatch.RuntimeHelpers` 承担模型缓存/绑定、菜单、联机无扩展玩家兜底。
- 在 v8.4 已有功能（Kipfel 三分件、头发 v7.4、尾巴 v7.4、10 个表情形态键与自然眨眼、1.1 倍缩放、拉长手臂）基础上保留/更新：
  - 表情热键改为 **按住 Alt + 鼠标滚轮**循环（避开 Ctrl 冲突）；
  - 手臂/手掌重定向 v8.5-local：按目标掌心方向对齐（垂手朝身体、前伸朝下、抓地朝后）；
  - 轮盘改为按住修饰键时显示、滚轮切换；本机已完成加载/绑定/初始化与滚轮日志验证。

### BepInEx 兼容关键点（YxMod 接入用）
1. **启动顺序：BepInEx 预加载先、YxMod 后**。若先启动 YxMod，它订阅的 `SceneManager.activeSceneChanged` 会过早加载 UnityEngine.CoreModule，BepInEx 5.4.21 会跳过该程序集补丁并导致 Chainloader 不启动（白屏、无 LogOutput.log）。
2. 链引导 `BepInEx/core/HFFMomoChain.dll`（`Doorstop.Entrypoint.Start()`）先补齐 `DOORSTOP_*` 环境变量并调用 `BepInEx.Preloader.PreloaderRunner.PreloaderPreMain()`，返回后再加载游戏根 `YxModDll.dll` 并调用其 `Doorstop.Entrypoint.Start()`；BepInEx 失败时回退到仅 YxMod。
3. 必须使用配套 **Mono.Cecil 0.10.4**（0.11.4 与 0Harmony/MonoMod.Utils 22.1.29.1 签名不兼容，会在 Harmony `AccessTools` 抛 `GenericParameter.get_Constraints` 缺失）。BepInEx 5.4.23.6 依赖 netstandard 2.0，本游戏不适用。
4. `[BepInPlugin]` 版本用合法三段式 `0.9.0`；`RagdollPresetMetadata.Deserialize(byte[])` 是 **static**，反射 flags 必须包含 `BindingFlags.Static`。
5. 若 YxMod 侧已有自己的 `winhttp.dll`/Doorstop 代理，将上述“先 BepInEx 后 YxMod”流程合并进现有启动器，**不要同时放两个代理**。

### 归档文件
- [`bepinex/v8.5-local/给YxMod的说明.md`](bepinex/v8.5-local/给YxMod的说明.md)：交接主文档。
- `bepinex/v8.5-local/deploy/`：可直接合并到游戏根的归档部署目录（Doorstop 5 x86 `winhttp.dll`、`.doorstop_version`、`doorstop_config.ini`、`BepInEx/{core,plugins,config}`）。
- `bepinex/v8.5-local/source/`：`HFFMomoChain.cs`、`HFFMomoBepInExPlugin.cs`、`HFFHairPatch.cs`、`AutoUpdateHook.cs`、`SkinFallback.cs` 与编译/staging 脚本。
- [`releases/HFFMomo_BepInEx_Handoff_v8.5-local_20261222.zip`](releases/HFFMomo_BepInEx_Handoff_v8.5-local_20261222.zip)：以上归档的同内容 zip，便于发送。

### 本地验证与哈希（2026-12-22 20:10，HFF 游戏 PID 30588）
- BepInEx `LogOutput.log`：`1 plugins to load`、`BindToSkin transpiler: ensure=1 bind=1 keepBundle=1 loadCached=1`、`Serialize/Deserialize transpiler inserted into 1 return path(s)`、`All runtime patches applied successfully.`
- 游戏 `output_log.txt`：`[YxMod] Mod injected successfully after scene change.`、`YxMod 加载成功!`；Kipfel 绑定、1.10 缩放、`Hand retarget v8.5-local mode=target-palm-align`、`Driver mode=FK_TORSO_ARMS_LEGACY_LEGS bones=173`、`Kipfel hair+tail solver v7.4`、`Kipfel face system v8.5-local ... input=hold-Alt + mouse-wheel cycle` 均出现；错误关键字扫描全 0。尚未替换旧自动更新器/安装器；本机实机目视（Alt+滚轮轮盘、手掌方向、联机兜底）仍待确认。

| 文件 | 字节数 | SHA256 |
|---|---:|---|
| `deploy/BepInEx/plugins/HFFMomo.Plugin.dll` | 67,584 | `f594ee4eeecdd2d54998d7d62150bf3c2b4374a70d6ceb86bc7da9dced454999` |
| `deploy/BepInEx/core/HFFMomoChain.dll` | 7,168 | `873b21d65593171513f2510f27a62b516702cf4418406e40f4dcceb1c2dd7c025` |
| `deploy/winhttp.dll`（Doorstop 5 x86） | 22,528 | `a7dbf78f320144421fd964ef8d06c18b5b85ae419e7bda563360498f508185bd` |
| `bepinex/v8.5-local/source/patch/HFFHairPatch.cs` | 100,666 | `b148bb469ed6271a816f3b76cd3e2fd4cf7ec23899db72914c9022b6ac3807cc` |
| `bepinex/v8.5-local/source/patch/bepinex/HFFMomoChain.cs` | 6,390 | `2caedf71daa12fe623f903e889438f541279608f6bf8e34118091a5a2dc7cea1` |
| `bepinex/v8.5-local/source/patch/bepinex/HFFMomoBepInExPlugin.cs` | 11,928 | `c4c5c4e0eeb5d31a237a9c4a5af66c0a5517e09d33767e60604afd96a4f1eda0` |
| `releases/HFFMomo_BepInEx_Handoff_v8.5-local_20261222.zip` | 708,519 | `CD2E0008A20CACEF68220D9AC4BA1222242E27BB075CBCBF69B912F9057DA5AB` |

### 尚未完成 / 发布前待办
- YxMod 作者侧接入 BepInEx 启动顺序/接口；本仓库不改动也不替代 YxMod 仓库。
- 面向 BepInEx 的一键部署、卸载与自动更新器（含 feed 布局）尚未改造；不得把本归档的 `winhttp`/BepInEx 文件与旧 v8.4 静态 DLL 方案混装上线。
- 本机确认 Alt+滚轮 UI、手掌朝向、YxMod 功能与联机兜底后，再决定是否将 v8.5 作为公开稳定版发布。
