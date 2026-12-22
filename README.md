# HFF-momo：Human Fall Flat 模型替换

当前发布：**Kipfel 全身版 v7.5**（适配游戏 Build `v109791198`）。

把《Human Fall Flat》原版人物替换成 Kipfel 整身模型：头发、帽子、衣装、背包、尾巴等合并在同一个模型包内；头发与尾巴带程序化动力学，帽子刚性随头，并带自然眨眼。

## 下载

- 最新一键包：[releases/Kipfel_OneClick_v7.5.zip](releases/Kipfel_OneClick_v7.5.zip)（8,234,151 字节）
- 自动更新清单：[latest.json](latest.json)
- 一键包 SHA256：`56CBCB4A44A5CE01B0FF424898CE6B9C6BF5880E5D1F0C03B549A14D29E43522`

## 安装

1. 完全关闭游戏。
2. 下载并完整解压 `Kipfel_OneClick_v7.5.zip`。
3. 双击 `一键部署.bat`；脚本会自动查找游戏目录，找不到时可手动输入包含 `Human.exe` 的目录。
4. 看到「部署成功」后启动游戏，进入「编辑角色 → 模型 → Kipfel · 全身初版 → 应用」。

无需安装 Python、Unity、Blender，也不需要原始 PMX 文件。房主与朋友想看到彼此外观时都要安装同版本一键包。

## v7.5 更新内容

- 远程首次加入绑定改用游戏原生 `bindPose`，并在绑定后检查 3 帧，修复朋友首次进房浮空、走路腿抽搐的问题。
- 从 PMX 的 `まばたき` 提取真实 BlendShape；自然眨眼：随机间隔 2.2～5.8 秒，约 14% 概率双眨，快闭稍慢睁。
- 保留 v7.4：头发独立网格与骨盆局部 Verlet 动力学、尾巴 `しっぽ3..6` 动态、帽子不飘、14 个身体胶囊避让。
- 保留拉长至 HFF 比例的手臂与不透明材质修复。

## 文件说明

```text
README.md
latest.json
releases/Kipfel_OneClick_v7.5.zip
```

### latest.json

供启动器/更新脚本检查版本。`url` 指向本仓库 `main` 分支 `releases/` 下的压缩包，`sha256` 用于下载后校验。


```json
{
  "version": "v7.5",
  "gameBuild": "v109791198",
  "url": "https://raw.githubusercontent.com/HFFmomo/HFF-momo-Replace-the-official-default-model/main/releases/Kipfel_OneClick_v7.5.zip",
  "sha256": "56CBCB4A44A5CE01B0FF424898CE6B9C6BF5880E5D1F0C03B549A14D29E43522",
  "notes": "Kipfel v7.5：修复远程首次加入浮空/腿抽搐；新增自然眨眼。",
  "minVersion": "v7.5",
  "force": false
}
```

默认分支：`main`。

## 卸载

完全关闭游戏后，解压目录内双击 `一键卸载.bat`。也可按安装时自动生成的说明恢复备份（位于 `%LOCALAPPDATA%\KipfelHFF\Backup\`）。

## 注意

- 仅支持当前已适配的 Build `v109791198`；Steam 更新后请等待新适配包。
- 联机动态在各自客户端本地模拟，不逐帧同步；所有想看到自定义外观的玩家需安装相同版本。
- 模型原作者保留其权利；本仓库为本地模型替换整合包，仅供学习与娱乐使用。
