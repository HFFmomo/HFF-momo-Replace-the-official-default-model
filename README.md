# HFF-momo：Human Fall Flat 模型替换与本地自动更新

当前仓库发布：**Kipfel 全身版 v7.5**（游戏 Build `v109791198`）。

本地只需要保留一份固定启动器；模型、补丁和后续新功能全部由本仓库分发。启动器每次运行都会读取仓库里的 `manifest-v2.json`，自动下载缺失或变更的文件并部署，不用再反复下载整包或替换本地脚本。

## 玩家使用

1. 保留 `launcher/` 整个文件夹（4 个文件）在本地任意固定目录；也可以使用已交付的本地启动器目录。
2. 完全关闭游戏。
3. 双击 **`Start-HFF-momo.bat`**。
4. 启动器会自动查找 Steam 里的 Human Fall Flat，校验游戏版本，只下载有变化的文件并逐个校验 SHA256，备份后部署；首次写入可能需要确认一次 UAC 提权。部署完成会自动启动游戏。
5. 进入游戏：**编辑角色 → 模型 → Kipfel · 全身初版 → 应用**。

- 无需安装 Python、Unity、Blender，也无需 PMX 原文件。
- 部署失败时窗口会停止并显示原因：游戏未退出、游戏版本不匹配、网络/文件校验失败、`Assembly-CSharp.dll` 被其他模组修改等。
- **只检查不改文件**（仍会读取仓库清单并联网）：在命令行运行
  `powershell -ExecutionPolicy Bypass -File launcher\HFFMomoLauncher.ps1 -CheckOnly`。
- 启动器本身不需要跟随每次更新：以后发布新模型、新表情/功能时，只需要更新仓库里的文件和 `manifest-v2.json`，再运行本地启动器即可。

### 从旧版一键包迁移

如果电脑之前装过 `Kipfel_OneClick_v7.5` 一键包，直接运行新启动器即可：它会只读检查旧状态 `%LOCALAPPDATA%\KipfelHFF\current.json` 并复用其中的原版 `Assembly-CSharp.dll` 备份；如果游戏内已经是 v7.5，会显示全部“已是最新”，不会重复下载，随后写入新状态 `%LOCALAPPDATA%\HFFMomo\state.json`。旧目录不被修改。

## 卸载与回滚

完全关闭游戏后双击 **`Uninstall-HFF-momo.bat`**（仅处理新启动器管理的文件）：

- 用原版备份恢复 `Assembly-CSharp.dll`；恢复游戏目录权限不足时会弹 UAC。
- 删除本工具安装且哈希未被改动的 `HFFHairPatch.dll`、模型/功能文件；被其它工具改动过的文件会跳过并提示，不会误删；删除后留下的空模型目录一并清理。
- 写权限或备份缺失会在修改任何文件前报错停止。
- 成功后安装记录改名为 `%LOCALAPPDATA%\HFFMomo\state.restored_<时间>.json`，原版备份和旧状态继续保留在 `%LOCALAPPDATA%\HFFMomo\Backup\`。
- 若仍停留在旧一键包状态，请先成功运行一次新启动器完成迁移，再运行新卸载器；旧压缩包内的旧卸载器仍可独立使用。

## 与 YxMod 的边界

- 启动器不修改 `winhttp.dll`、`YxModDll.dll`、`YxModCache`、YxMod 配置或任何代理加载 DLL（`doorstop`、`bepinex`、`dinput8`、`version.dll` 等）；清单目标路径若包含这些目录/文件名会被拒绝。
- HFF-momo 只部署清单明确列出的文件，全部位于游戏 `Human_Data\` 下。补丁通过预构建的 `Assembly-CSharp.dll` 共存，不接管 YxMod 的注入入口。
- 若 `Assembly-CSharp.dll` 不是原版、也不是本工具上次安装的哈希，启动器会认为被其它程序/更新修改并**拒绝覆盖**，避免把 YxMod 或其它模组的改动冲掉。

## 仓库结构

```text
manifest-v2.json                     # 唯一更新入口（每次带时间戳参数读取，不走 CDN 旧缓存）
launcher/                         # 固定本地入口：2 个 ps1 + 2 个 bat
  HFFMomoLauncher.ps1
  Start-HFF-momo.bat
  HFFMomoUninstall.ps1
  Uninstall-HFF-momo.bat
runtime/Managed/
  Assembly-CSharp.original.dll    # 原版程序集（仅备份用，不部署到游戏）
  Assembly-CSharp.dll             # 打好补丁的程序集
  HFFHairPatch.dll                # HFF-momo 运行时支持库
models/HFFChar_Kipfel_v01/
  data                            # Unity 2017.4.13f1 AssetBundle（Kipfel 三分件模型）
  metadata.json                   # 本地模型清单（type=ModelFull, model=HFFChar_Kipfel）
  thumbnail.png                   # 选模界面缩略图
features/                         # 预留：以后按功能新增子目录与 package
releases/Kipfel_OneClick_v7.5.zip # 旧版一键包，归档保留
latest.json                       # 旧版一键包更新清单，归档保留（新启动器不读取）
```

## `manifest-v2.json` 说明

```json
{
  "schema": 1,
  "name": "HFF-momo",
  "release": "v7.5",
  "manifestRevision": 1,
  "gameBuild": "v109791198",
  "baseUrl": "https://raw.githubusercontent.com/HFFmomo/HFF-momo-Replace-the-official-default-model/87174d9/",
  "assembly": {
    "target": "Human_Data/Managed/Assembly-CSharp.dll",
    "originalSha256": "501FCD60…D2EC82",
    "originalUrl": "runtime/Managed/Assembly-CSharp.original.dll"
  },
  "packages": [
    { "id": "core", "kind": "core", "version": "7.5", "files": [
      { "path": "runtime/Managed/Assembly-CSharp.dll", "target": "Human_Data/Managed/Assembly-CSharp.dll", "sha256": "06CEC6CF…5AF6", "size": 2626560 },
      { "path": "runtime/Managed/HFFHairPatch.dll", "target": "Human_Data/Managed/HFFHairPatch.dll", "sha256": "11BC1EF2…C4BC9", "size": 36864 }
    ] },
    { "id": "model-kipfel", "kind": "model", "title": "Kipfel · 全身初版", "version": "7.5", "files": [
      { "path": "models/HFFChar_Kipfel_v01/data", "target": "Human_Data/Workshop/Models/HFFChar_Kipfel_v01/data", "sha256": "FE6C5F3C…73AEC3", "size": 7451458 },
      { "path": "models/HFFChar_Kipfel_v01/metadata.json", "target": "Human_Data/Workshop/Models/HFFChar_Kipfel_v01/metadata.json", "sha256": "AEAF0503…8ED33C", "size": 551 },
      { "path": "models/HFFChar_Kipfel_v01/thumbnail.png", "target": "Human_Data/Workshop/Models/HFFChar_Kipfel_v01/thumbnail.png", "sha256": "F543AEC9…CA100", "size": 138746 }
    ] }
  ]
}
```

- 实际文件使用完整 64 位哈希，上方仅为缩略展示；以仓库 `manifest-v2.json` 为准（`manifest.json` 保留为同内容镜像）。
- `baseUrl` 钉在包含本次发布文件的不可变提交 `87174d9`，文件经 Raw 读取时不受 `main` 分支 CDN 旧缓存影响；以后发新版时先提交文件，再把 `baseUrl` 更新为该提交号并提交清单。
- `.gitattributes` 设置 `* -text`，禁止 Git 自动转换换行；发布文件必须按字节原样入库，否则 `metadata.json` 等文本载荷的大小/SHA256 会与清单不符。
- `gameBuild` 必须与游戏根 `BuildVersion.txt` 完全一致，不一致时启动器拒绝部署。
- `packages` 里每个 `files` 项包含：仓库相对路径 `path`、游戏内目标 `target`、字节数 `size`、SHA256 `sha256`。目标只允许 `Human_Data/` 下；任何 `..`、绝对路径、YxMod/代理加载文件都会被拒绝。
- 启动器把 `packages` 内所有文件展开成一个部署计划；同一目标重复、哈希非法或清单缺字段都会在改动游戏前失败。

## 以后怎么加模型和功能（维护者）

所有更新只提交到仓库，不需要重新制作一键安装包，也不需要让玩家更新本地启动器：

1. **新增模型**：把模型包放进 `models/<唯一目录名>/`，在 `manifest-v2.json` 新增一个 `kind: "model"` 的 package，列出 `data`、`metadata.json`、`thumbnail.png` 的 `path/target/sha256/size`。每个本地模型目录对应 `Human_Data/Workshop/Models/<唯一目录名>`；启动器下次运行只下载新增/变更文件。
2. **新增功能（例如更多表情、动作、材质）**：如需改运行时，更新 `runtime/Managed/HFFHairPatch.dll` 与 `Assembly-CSharp.dll`（来自新的完整构建），在 `core` package 中更新它们的哈希和大小；如果功能带资源包，新增一个 `kind: "feature"` 的 package，把资源放到 `features/<功能名>/` 并部署到 `Human_Data/` 下约定位置。启动器对 package 的 `kind` 只做展示，不限制新增功能类型。
3. **同步版本**：更新 `release`，递增 `manifestRevision`，确保 `gameBuild` 仍是已适配版本；先提交并推送载荷文件，把 `manifest-v2.json` 的 `baseUrl` 指向该提交号，再提交推送清单；玩家再次运行 `Start-HFF-momo.bat` 即自动增量更新。
4. **不要改清单语义字段**：`schema` 保持 `1`、`assembly` 与 `core` 包保持原结构；只增加文件与 package 无需改动启动器。

## 当前版本：Kipfel v7.5（2026-12-22）

- 单个整身模型 `HFFChar_Kipfel`：43,799 顶点、66,781 三角形、173 源骨；选模界面显示标题 `Kipfel · 全身初版`。
- 三分件网格：`KipfelBody`（身体/服装/尾巴/配饰）、`KipfelHair`（长发，65 根头发骨中 44 根动态骨）、`KipfelHat`（帽子、鱼骨发饰、蝴蝶结，刚性随头不飘）。
- 头发：骨盆局部参照系的 Verlet 发链，重力、向后风、阻尼、14 个身体胶囊避让和地面约束；无 Unity 布料/刚体碰撞。
- 尾巴：`しっぽ3..6` 4 根动态骨，向后上方飘动并带左右摆动。
- 自然眨眼：从 PMX `まばたき` 提取的 3,347 顶点混合形状（BlendShape `Blink`），随机间隔 2.2～5.8 秒，约 14% 概率双眨。
- 远程联机首次加入改用游戏原生 `bindPose`，绑后检查 3 帧，修复首次进房浮空/腿抽搐；动态由各客户端本地模拟，不逐帧同步。
- 手臂重定向为 HFF 比例；材质已改为不透明 `HFFCustom/WholeBody`（仅 `Bag_alpha` 用 `WholeBodyCutout`），避免旧版透视感。
- 已知限制：极端姿势仍可能有轻微穿插或拉伸；仅适配 `v109791198`；表情/动作系统只实现了眨眼。

文件哈希（2026-12-22）：

| 文件 | 字节 | SHA256 |
|---|---:|---|
| `Assembly-CSharp.original.dll` | 2,664,448 | `501FCD606B87F67E22B081F80E9543D80FA68E74C1185A0CBCA20EB0A0D2EC82` |
| `Assembly-CSharp.dll` | 2,626,560 | `06CEC6CF4341D4EFA9A9491E107B112CBEBB9A2DC0C4C016377CC31CE8A45AF6` |
| `HFFHairPatch.dll` | 36,864 | `11BC1EF2C9EF16CB789AC47B24542381500252F78B7C31D01CFB85BEB60C4BC9` |
| Kipfel `data` | 7,451,458 | `FE6C5F3CB55CF45993FC23DBF1B334AC11C55A97811A7CDA697EEC7FEF73AEC3` |
| Kipfel `metadata.json` | 551 | `AEAF0503B18CA67E1CBB6F15FAE33A6465DE5FBD0EF0B2FDA6D777B6778ED33C` |
| Kipfel `thumbnail.png` | 138,746 | `F543AEC9FE27E1C398695F7FE6FCDBC8DCCD41C11B83F3F989473DA69F6CA100` |

## 旧版归档

- `releases/Kipfel_OneClick_v7.5.zip` 与 `latest.json` 是旧版一体包及其更新清单，保留用于历史回滚；新启动器不读取 `latest.json`，也不会下载该 zip。
- v7.5 历史提交 `8f67ff0`。

## 注意

- 只支持当前已适配的 Build `v109791198`；Steam 更新后请等待仓库更新适配，启动器发现版本不符会拒绝写入。
- 想让其他玩家看到 Kipfel 外观，对方也要安装同一仓库版本；只想自己看到时安装即可在本地模型槽选用。
- 模型作者保留其权利；本仓库为本地模型替换整合与学习娱乐用途。
