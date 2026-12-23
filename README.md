# HFFMomo · Human Fall Flat 角色模型与表情扩展

> 本仓库是 HFFMomo 的唯一发布源，只存放 **YxMod x64 扩展宿主（Host API v1）** 所需的扩展包、源码、模型与清单。不依赖也不包含 BepInEx，不修改游戏原版程序集。

## 模型与作者

| 游戏内模型名 | 目录 id | 模型作者 | 说明 |
|---|---|---|---|
| Kipfel · 全身初版 | `HFFChar_Kipfel_v01` | **银河9612** | 43,799 顶点 / 25 材质 / 173 骨；三分件（Body / Hair / Hat），头发与尾巴物理、自然眨眼、Alt+滚轮表情轮盘 |
| **Q版gimine**（原金妹 Q 版） | `HFFChar_Jinmei_v01` | **bruce5800** | 77,710 顶点 / 87,979 三角 / 9 材质 / 49 骨 / 10 个形态（8 个脸部表情 + 2 个猫耳趴耳，耳根固定、外耳渐变弯折）；独立 `JinmeiHair` 分件，头发与尾巴后台 CPU 物理，猫耳随机快速趴耳/立耳；Alt+滚轮 9 模式；整体放大到不含呆毛的真实头顶（猫耳尖）对齐官方 1.555 m、含呆毛顶部约 1.630 m，手臂在上一版基础上缩短 1/4（指尖 ±0.7382 m）；后发直立自然飘动，弯腰/趴下时按真实躯干前倾方向统一向正后方低角度平飘（约 7° 上扬，不垂落、不偏侧、不翘高） |
| 奶龙 · 全身模型 | `HFFChar_Nailong_v01` | **宾格洛** | 22,686 顶点 / 36,001 三角 / 1 材质 / 36 骨；高 1.62 m，双臂拉长约 25% 对齐 HFF 手位；无表情、无独立头发物理 |
| **Q版菲比** | `HFFChar_Feibi_v01` | **木子恶魔** | 17,327 顶点 / 26,712 三角 / 15 材质 / 87 骨；`FeibiBody` + 独立一整片后发 `FeibiHair`（不拆股），`FeibiHairDriver` 后台 CPU 单链 4 关节：直立下垂、弯腰整片按真实躯干前倾方向平行飘在正后方并略上扬（约 15°）；实心部件翻正绕序并使用 Cull Back 不透明材质，仅两片薄发双面；头顶不含帽 1.60 m（比官方略高），臂展 ±0.96 m（比官方略短，袖臂拉长、手掌 0.75 倍）；不驱动面部表情 |

> 模型版权归各位原作者所有：本仓库仅提供面向《Human Fall Flat》的本地外观转换与驱动适配，仅供个人娱乐，请勿商用或二次分发模型资产。

## 工作原理

1. 玩家的官方 x64 YxMod 启动时读取本仓库 `extensions/hffmomo/manifest.json`，把扩展安装到 `<游戏>\HFFMomo\Extensions\hffmomo\versions\<版本>_<sha8>\`（旧版本保留可回退，后台更新下次启动生效）。
2. 扩展启动时读取 `models/hffmomo_models.json`，用 `Deploy-HFFMomoModels.ps1` 把模型下载到 `<游戏>\Human_Data\Workshop\Models\<id>\`；逐文件校验 **大小 + SHA-256**，已一致则跳过。
3. 模型镜像顺序：**Gitee 优先 → GitHub raw → fastly/cdn jsDelivr**；Gitee 同步延迟或哈希不符时自动回退，`[Mirror]` 日志可查。
4. 联机时双方都需要安装扩展且本地有对应模型；表情数据走 Steam P2P 私有频道 3 的小包同步。

## 游戏内使用

- 编辑角色 → 模型 → 选择模型名（Kipfel · 全身初版 / Q版gimine / 奶龙 · 全身模型 / Q版菲比）→ 应用。
- Kipfel / Q版gimine：按住 **Alt + 鼠标滚轮** 切换表情。Q版菲比无表情驱动。
- 请勿在涂装界面保存这些模型。

## 仓库结构

```text
extensions/hffmomo/
  manifest.json                        # 扩展宿主清单（当前 1.0.5）
  packages/hffmomo-extension-1.0.5.zip # 扩展包（含 DLL + 依赖 + 模型下载脚本）
  source/                              # 扩展 C# 源码 + README-runtime.txt
models/
  hffmomo_models.json                  # 模型清单（schema 1，revision 11）
  HFFChar_Kipfel_v01/                  # data / metadata.json / thumbnail.png
  HFFChar_Jinmei_v01/                  # 同上（游戏内标题 Q版gimine）
  HFFChar_Nailong_v01/                 # 同上
  HFFChar_Feibi_v01/                   # 同上（游戏内标题 Q版菲比）
```

## 当前版本

| 项 | 值 |
|---|---|
| 扩展版本 | `1.0.5`（minHost 1） |
| 扩展包 | 491,616 B，SHA-256 `dcc3b7312fb3124bda1384a7e9fa27a0ce0b2c8915f52ab0b5ad301788ac3b47` |
| 模型清单 | revision 11（更新后请重跑 `verify_repo.py` 校验清单与文件一致） |

| 模型 | data 大小 | data SHA-256 |
|---|---:|---|
| Kipfel | 7,615,841 B | `150b768922ed78f26897ec22b77d4ef05de6af023ad9f743162fc018ed4c61af` |
| Q版gimine | 5,912,866 B | `8a4a7ff26e8fecca503fb15b02774427239e1f41b45ccbc4a974d3bec84f3d81` |
| 奶龙 | 2,024,253 B | `1f6ed1cfc61da138967cba10eee5b9f9fae6abde866b81cd9ced9c45606dd639` |
| Q版菲比 | 1,323,784 B | `2fa5364b6deca510327bd72ecca725f8d870b82815a612b8fa1757615dd62233` |

## 更新规则（维护者）

- **扩展**：新版本必须使用新 semver，新增包文件、更新 `manifest.json`，不覆盖已发布版本的 zip；改完跑 `verify_repo.py`。
- **模型**：覆盖对应 `models/<id>/` 文件后，更新 `hffmomo_models.json` 中 `files[].size` 与 `sha256`，并递增 `revision`。`installDir` 固定 `Human_Data/Workshop/Models/<id>`。
- **禁止热覆盖运行中的模型 data**：先退出游戏，等下次启动自动更新，否则会 `archive:/CAB-... is corrupted!`。
- **模型规范**：头部（不含帽子/头饰）整体等比放大到官方头顶高约 1.555 m 或略高，不拉长；手臂长度接近官方 0.728 m（可略短）；材质使用不透明 Geometry、ZWrite On、Blend Off，闭合部件 Cull Back，参考 Kipfel 亮度参数。
- **头发物理**：独立分件的驱动与模型一起交付；先离线渲染/构建验证，再实机冷启动看 `worker=True` 与异常日志。

## 历史版本说明

- 2026-12-24：扩展 1.0.4 / 模型清单 revision 10（已离线校验，未实机）：
  - 新增模型 **Q版菲比**（作者 木子恶魔，`HFFChar_Feibi_v01`，optional）。`FeibiBody` 14,482 顶点 / 21,280 三角 + 独立后发 `FeibiHair` 2,845 顶点 / 5,432 三角 / 1 材质（一整片、不拆股），共 87 骨；`FeibiHairDriver` 后台 CPU 线程 `HFFMomo-FeibiHairSolver` 单链 4 关节整体飘动（根部固定，3 段动态），直立自然下垂、弯腰整片平行飘在身后并略上扬。等比放大使头顶（不含帽）1.60 m，手臂分段拉长至指尖 ±0.96 m（比官方略短）。
  - **Q版gimine 调整**：身高改按不含呆毛的真实头顶（猫耳尖）对齐官方 1.555 m，含呆毛顶部约 1.630 m（此前误把呆毛尖当头顶对齐，导致本体偏矮）；`JinmeiHairDriver` 在弯腰/趴下（胸 up Y 0.92→0.20）时把三条后发链平滑混合到菲比式统一后飘方向 + 略上扬的阻尼弹簧导向，直立仍保留原 Verlet 风/重力，尾巴不变。
- 2026-12-24：扩展 1.0.5 / 模型清单 revision 11（已构建与离线校验，未实机）：
  - **Q版菲比材质修复**：VRM 镜像 X 后三角绕序全反（20/20 子网格为背面），叠加 Cull Off 导致法线翻反、双面叠画而洗白/半透明；重导出翻正绕序，13 个实心材质改 Cull Back，仅前/后两片薄发保持双面。模型 data 更新为 1,323,784 B。
  - **弯腰后发方向修复（Q版菲比 + Q版gimine）**：后发主体方向改用上身相对骨盆的真实水平前倾位移 `chest.position - hips.position`，不再使用深弯腰时退化的 forward 投影；两模型弯腰时头发均向正后方平行飘动，不再向右倾斜。
  - **Q版gimine 后发高度收敛**：满弯浮动上扬由 0.28 降至 0.12（约 7°），阻尼 15→22，后发不再翘太高；尾巴保持原物理。
- 2026-12-24：模型清单 revision 8：修复 Q版gimine 趴耳 `EarFoldL/R` 把整只耳朵一起转动导致耳根离开模型的问题；改为耳根轮廓权重 0 固定、按到耳根距离 smoothstep 渐增后叠加旋转，耳毛同步（扩展仍 1.0.3）。
- 2026-12-24：扩展 1.0.3 / 模型清单 revision 7：Q版gimine 拆出独立头发分件 `JinmeiHair`（15,353 顶点 / 14,867 三角），新增 `JinmeiHairDriver`（头发 3 链 6 动态 + 尾巴 9 动态，后台 CPU 线程 `HFFMomo-JinmeiHairSolver`，防穿模胶囊 15 个）与 `JinmeiEarDriver`（`EarFoldL/R` 随机快速趴耳/立耳）；手臂在上版基础上缩短 1/4（世界指尖 |x|≈0.7382 m），头顶仍 1.555 m。
- 2026-12-24：仓库整理，移除 BepInEx 时代旧文件（`bepinex/`、`runtime/`、`releases/`、`launcher/`、`autoupdate.txt`、`latest.json`、`manifest*.json`）；需要查阅可回溯 git 历史。
- 2026-12-24：金妹 Q 版更名为 **Q版gimine**（作者 bruce5800）；三模型在 `metadata.json` 与清单中加入作者署名；金妹/奶龙材质与比例修复，清单 revision 5 → 6。
- 旧 BepInEx / v8.x 一键安装器已废弃，不再随本仓库分发。
