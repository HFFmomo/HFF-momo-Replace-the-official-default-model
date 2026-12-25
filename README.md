# HFFMomo · Human Fall Flat 角色模型与表情扩展

> 本仓库是 HFFMomo 的唯一发布源，只存放 **YxMod x64 扩展宿主（Host API v1）** 所需的扩展包、源码、模型与清单。不依赖也不包含 BepInEx，不修改游戏原版程序集。

## 许可证（重要）

本项目由 HFFmomo 原创的代码、脚本、构建工具与文档采用 **[《HFFMomo 非商业源码公开许可证 1.0》](./LICENSE)**（source-available，非商业源码公开，并非允许商业使用的 OSI 开源许可证）：

- ✅ **允许**：任何人查看、学习、下载、修改源码，用于非商业目的；
- ❌ **禁止**：任何形式的商业使用、出售、私下/公开转售、付费下载、付费安装、付费整合包或其他变相售卖；
- ✍️ **二次修改请署名**：分发修改版必须保留原作者与原项目链接，明确标注修改者、修改内容和日期，说明非官方版本，并继续采用同一许可证；
- 第三方模型资产（Kipfel、Q版gimine、奶龙、Q版菲比、蓝色大肥鱼、大鲸鱼·低模全身版、娅娅、糯糯、咕嘎香企鹅、Q版灰太狼）版权归各原作者，**不适用本代码许可证**；第三方依赖按其原许可证。详见 [`NOTICE.md`](./NOTICE.md)。

原项目作者与贡献者：**HFFmomo 及贡献者**，名单见 [Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)。

商业使用须事先取得版权人的书面授权。

## 模型与作者

| 游戏内模型名 | 目录 id | 模型作者 | 说明 |
|---|---|---|---|
| Kipfel · 全身初版 | `HFFChar_Kipfel_v01` | **银河9612** | 43,799 顶点 / 25 材质 / 173 骨；三分件（Body / Hair / Hat），头发与尾巴物理、自然眨眼、表情切换（普通视角 Alt+滚轮，上=上一个 / 下=下一个；F8 自由视角按住 Alt+鼠标左键=上一个 / 右键=下一个） |
| **Q版gimine**（原金妹 Q 版） | `HFFChar_Jinmei_v01` | **bruce5800** | 77,710 顶点 / 87,979 三角 / 9 材质 / 49 骨 / 10 个形态（8 个脸部表情 + 2 个猫耳趴耳，耳根固定、外耳渐变弯折）；独立 `JinmeiHair` 分件，头发与尾巴后台 CPU 物理，猫耳随机快速趴耳/立耳；普通视角 Alt+滚轮（上=上一个 / 下=下一个）、F8 自由视角 Alt+鼠标左键=上一个 / 右键=下一个，9 模式；整体放大到不含呆毛的真实头顶（猫耳尖）对齐官方 1.555 m、含呆毛顶部约 1.630 m，手臂在上一版基础上缩短 1/4（指尖 ±0.7382 m）；后发直立自然飘动，弯腰/趴下时按真实躯干前倾方向统一向正后方低角度平飘（约 7° 上扬，不垂落、不偏侧、不翘高） |
| 奶龙 · 全身模型 | `HFFChar_Nailong_v01` | **宾格洛** | 22,686 顶点 / 36,001 三角 / 1 材质 / 36 骨；高 1.62 m，双臂拉长约 25% 对齐 HFF 手位；无表情、无独立头发物理 |
| **Q版菲比** | `HFFChar_Feibi_v01` | **木子恶魔** | 17,327 顶点 / 26,712 三角 / 15 材质 / 87 骨；`FeibiBody` + 独立一整片后发 `FeibiHair`（不拆股），`FeibiHairDriver` 后台 CPU 单链 4 关节：直立下垂、弯腰整片按真实躯干前倾方向平行飘在正后方并略上扬（约 15°）；实心部件翻正绕序并使用 Cull Back 不透明材质，仅两片薄发双面；头顶不含帽 1.60 m（比官方略高），臂展 ±0.96 m（比官方略短，袖臂拉长、手掌 0.75 倍）；不驱动面部表情 |
| **蓝色大肥鱼·中转站上班版** | `HFFChar_Dafeiyu_v01` | **木子恶魔/MZEM**（源模型《蓝色大肥鱼 中转站上班版》/ 肥鱼克.vrm）；转换适配：本地贡献者 | 32,334 顶点 / 54,968 三角 / 10 材质 / 222 骨（含 16 驱动骨）；头模不含帽 1.555 m、含前额细发丝 1.633 m；肩腕三维距离 0.728 m，手掌外露；全不透明 `HFFCustom/WholeBody`，闭合服装与头/身体 Cull Back、开放发片 Cull Off；被动 FK 腿，无独立头发/布料物理 |
| **大鲸鱼 · 低模全身版**（规格整改 v01） | `HFFChar_dajingyu_v01` | **突破次元的震震**（模之屋；源模型《哦鲸鲸》V0.18 · FBX 低模版）；转换适配：本地贡献者 | 7,742 顶点 / 10,363 三角 / 7 个材质子网格（5 种材质）/ 65 根蒙皮骨映射 HFF 16 段布娃娃驱动；主发顶 1.555 m、含呆毛尖 1.736 m；肩至腕 0.728 m，指尖到 \|x\|≈0.960 m；不透明 Geometry，闭合部件 Cull Back、开放薄片 Cull Off；无表情切换、IK、布料或发丝物理 |
| **娅娅（本地导入）** | `HFFChar_Yaya_v01` | **木子恶魔/MZEM**（模型原作，源模型《娅娅1》/ 娅娅1.vrm）；转换适配：HFFMomo 及贡献者 | 30,732 顶点 / 36,781 三角 / 4 个不透明材质子网格 / 120 根蒙皮骨映射 HFF 16 段布娃娃驱动（`JinmeiBody` FK 躯干/手臂/腿部）；完全保留源模型原始比例与尺寸（不做放大/拉伸，包围盒 0.728×0.998×0.543 m，身高约 1.0 m）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、`_Tint=0.88`），闭合部件 Cull Back、开放薄片 Cull Off；被动 FK 腿，无表情切换、IK、布料或发丝物理 |
| **糯糯（本地导入）** | `HFFChar_Nuonuo_v01` | **木子恶魔/MZEM**（模型原作，源模型《弗糯糯》/ 糯糯.vrm，bilibili：木子恶魔）；转换适配：HFFMomo 及贡献者 | 18,259 顶点 / 32,379 三角 / 6 个不透明材质子网格（Body_Closed / Clothing_Closed / Clothing_Open / Hair_Open / Head_Closed / Head_Open）/ 94 根蒙皮骨映射 HFF 16 段布娃娃驱动（`JinmeiBody` FK 躯干/手臂/腿部）；整体等比放大 1.59608454 倍（主发顶 1.560 m，官方 1.555 m 略高，不拉长；脸部颅顶 1.331 m），手臂按用户要求不拉伸、保持源模型原始比例（肩至腕 0.274305 m，腕 \|x\|≈0.4179 m，指尖 \|x\|≈0.5577 m）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、`_Tint=0.88`，亮度对齐 Kipfel：Body/Head 0.010、Hair 0.006、Clothing 0），闭合部件 Cull Back、开放发片/前襟细飘带/睫毛薄片 Cull Off；UV 顶点流按 Unity 16 字节对齐（stream0 后补 8 字节，UV 偏移 438,224），全部三角形绕序与法线一致；4 张 1024×1024 贴图；被动 FK 腿，无表情切换、IK、布料或发丝物理 |
| **咕嘎香企鹅（本地导入）** | `HFFChar_Gugaxiangqie_v01` | **木子恶魔/MZEM**（模型原作，源模型《咕嘎香企鹅》/ 香企鹅.vrm，bilibili：木子恶魔）；转换适配：HFFMomo 及贡献者 | 23,443 顶点 / 37,819 三角 / 6 个不透明材质子网格（Clothing_Closed / Clothing_Open / Hair_Closed / Hair_Open / Head_Closed / Head_Open）/ 86 根蒙皮骨映射 HFF 16 段布娃娃驱动（`JinmeiBody` FK 躯干/手臂/腿部）；整体等比放大 1.769385 倍（不含企鹅兜帽/头饰的主发顶 1.560 m，官方 1.555 m 略高 5 mm，不拉长；颅顶 1.449668 m、兜帽顶 1.764344 m）；手臂沿臂轴拉伸：上臂根至手腕 0.728 m（上臂 0.3736 m、前臂 0.3544 m，截面不放大，翼尖 \|x\|≈1.2272/1.2325 m）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、`_Tint=0.88`，亮度对齐 Kipfel：Head 0.010、Hair 0.006、Clothing 0），闭合部件与厚实体壳 Cull Back、开放发片/围巾飘带/嘴片/睫毛/唇片 Cull Off；全部 37,819 三角形绕序与法线一致；3 张 1024×1024 贴图；被动 FK 腿，无表情切换、IK、布料或发丝物理 |
| **Q版灰太狼（本地导入）** | `HFFChar_Huitailang_v01` | **扶摇din**（模型原作，源文件《灰太狼.blend》，上传包《Q版灰太狼_by_扶摇din》）；转换适配：HFFMomo 及贡献者 | 28,443 顶点 / 31,041 三角 / 12 个不透明材质子网格 / 21 根骨骼映射 HFF 16 段布娃娃驱动（`JinmeiBody` FK 躯干/手臂/腿部）；完全保留 Q 版原始比例与尺寸（不做头部/整体等比放大、不拉伸躯干或腿、不外扩腿；按狼耳尖归一总高 1.000 m，含帽最高 0.9935 m；髋/膝/踝 0.2150 / 0.1350 / 0.0550 m，双脚内侧净间距 0.0248 m）；手臂按用户最新要求不拉伸、保留源文件自然下垂短手臂（骨肩→腕 0.2008 m，几何肩到末端约 0.236 m，短于通用 0.728 m 规范）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、`_Tint=0.88`，亮度对齐 Kipfel：头/身体 0.010、毛发/四肢 0.006、腮红 0.008、补丁 0.005、衣饰/黑色 0），闭合部件 Cull Back、开放薄片（帽子缝线/左脸伤疤/腮红斜线）Cull Off；UV 顶点流按 Unity 16 字节对齐（stream0 后补 8 字节，UV 偏移 682,640），31,041 三角形绕序与法线一致；2 张 1024×1024 烘焙贴图；被动 FK 腿，无表情切换、IK、布料或发丝物理 |

> 模型版权归各位原作者所有：本仓库仅提供面向《Human Fall Flat》的本地外观转换与驱动适配，仅供个人娱乐，请勿商用或二次分发模型资产；模型资产不适用本仓库代码许可证，详见 [`NOTICE.md`](./NOTICE.md)。
> **蓝色大肥鱼**：源模型《蓝色大肥鱼 中转站上班版》（肥鱼克.vrm）由 **木子恶魔/MZEM** 制作。源模型声明允许个人非商业使用，但**禁止将模型文件以任何形式二次配布**；本条目仅应在取得原作者明确许可后公开分发。
> **大鲸鱼 · 低模全身版**：基于《哦鲸鲸》V0.18 · FBX 低模版（模型制作：**突破次元的震震**，模之屋；角色原型：DeepSeek 鲸鱼娘，非官方同人创作；形象风格参考：@Y悠嗖O、@这个刀子真甜）。原模型规则允许非商业修改与二次配布，但须保留完整规则、原作者署名、原始配布页面信息和借物表；本条目为本地格式转换与适配修改版，非官方作品。完整规则与借物表见 [`docs/Dajingyu_source_license.txt`](./docs/Dajingyu_source_license.txt) 与 [`docs/Dajingyu_credits.txt`](./docs/Dajingyu_credits.txt)。
> **娅娅（本地导入）**：源模型《娅娅1》（娅娅1.vrm）由 **木子恶魔/MZEM** 制作。源 VRM 元数据声明 `allowRedistribution: false`、`avatarPermission: onlyAuthor`、`modification: prohibited`（仅限作者本人使用、禁止修改、禁止二次配布）；本条目仅应在取得原作者明确许可后公开分发。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)），署名与说明见 [`docs/Yaya_credits.txt`](./docs/Yaya_credits.txt)。
> **糯糯（本地导入）**：源模型《弗糯糯》（糯糯.vrm）由 **木子恶魔/MZEM**（bilibili：木子恶魔）制作。源 VRM 元数据声明 `allowRedistribution: false`、`avatarPermission: onlyAuthor`、`modification: prohibited`（仅限作者本人使用、禁止修改、禁止二次配布）；本条目仅应在取得原作者明确许可后公开分发。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)），署名与说明见 [`docs/Nuonuo_credits.txt`](./docs/Nuonuo_credits.txt)。
> **咕嘎香企鹅（本地导入）**：源模型《咕嘎香企鹅》（香企鹅.vrm）由 **木子恶魔/MZEM**（bilibili：木子恶魔）制作。源 VRM 元数据声明 `allowRedistribution: false`、`avatarPermission: onlyAuthor`、`modification: prohibited`（仅限作者本人使用、禁止修改、禁止二次配布）；本条目仅应在取得原作者明确许可后公开分发。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)），署名与说明见 [`docs/Gugaxiangqie_credits.txt`](./docs/Gugaxiangqie_credits.txt)。
> **Q版灰太狼（本地导入）**：源模型《Q版灰太狼》（源文件《灰太狼.blend》，上传包《Q版灰太狼_by_扶摇din》）由 **扶摇din** 制作；源文件未内嵌授权元数据，本条目为依据用户提供源文件与上传指示进行的本地格式转换与驱动适配，非官方作品，保留原作者署名，如原作者对配布有异议请联系维护者下架。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)），署名与说明见 [`docs/Huitailang_credits.txt`](./docs/Huitailang_credits.txt)。

## 工作原理

1. 玩家的官方 x64 YxMod 启动时读取本仓库 `extensions/hffmomo/manifest.json`，把 **固定外层引导器（bootstrap 2.0.0）** 安装到 `<游戏>\HFFMomo\Extensions\hffmomo\versions\<版本>_<sha8>\`。从旧 1.0.5 升级需要最后一次退出重进。
2. 之后每次启动，外层引导器都会同步运行 `HFFMomo.Updater.exe` 检查 `extensions/hffmomo/runtime/manifest.json`（**内层可更新运行时**）：有新版本就弹窗下载、校验 SHA-256、解压到 `<游戏>\HFFMomo\Runtime\versions\<版本>_<sha8>\`，完成后**直接在本局加载新 runtime**，无需退出重进；无更新时不闪窗。
3. runtime 启动时读取 `models/hffmomo_models.json`，用 `Deploy-HFFMomoModels.ps1` 把模型下载到 `<游戏>\Human_Data\Workshop\Models\<id>\`；逐文件校验 **大小 + SHA-256**，已一致则跳过。
4. 下载镜像顺序：**Gitee 优先 → GitHub raw → fastly/cdn jsDelivr**；Gitee 同步延迟或哈希不符时自动回退，`[Mirror]` 日志可查。
5. 联机时双方都需要安装扩展且本地有对应模型；表情数据走 Steam P2P 私有频道 3 的小包同步。

## 游戏内使用

- 编辑角色 → 模型 → 选择模型名（Kipfel · 全身初版 / Q版gimine / 奶龙 · 全身模型 / Q版菲比 / 蓝色大肥鱼·中转站上班版 / 大鲸鱼 · 低模全身版（规格整改 v01） / 娅娅（本地导入） / 糯糯（本地导入） / 咕嘎香企鹅（本地导入） / Q版灰太狼（本地导入））→ 应用。
- Kipfel / Q版gimine：按住 **Alt + 鼠标滚轮** 切换表情。Q版菲比无表情驱动。
- 请勿在涂装界面保存这些模型。

## 仓库结构

```text
extensions/hffmomo/
  manifest.json                        # 外层引导器清单（固定 2.0.0）
  packages/hffmomo-extension-2.0.0.zip # 固定外层包（bootstrap + 启动更新器 + 模型脚本；1.0.x 旧包保留）
  bootstrap/source/                    # 固定外层源码（bootstrap / updater / zip）
  runtime/manifest.json                # 可更新内层运行时清单（当前 2.0.5，未实机）
  runtime/packages/hffmomo-runtime-2.0.5.zip # 内层运行时包（DLL + 依赖 + 模型脚本；2.0.0–2.0.4 旧包保留）
  source/                              # 内层运行时 C# 源码 + README-runtime.txt
models/
  hffmomo_models.json                  # 模型清单（schema 1，revision 17）
  HFFChar_Kipfel_v01/                  # data / metadata.json / thumbnail.png
  HFFChar_Jinmei_v01/                  # 同上（游戏内标题 Q版gimine）
  HFFChar_Nailong_v01/                 # 同上
  HFFChar_Feibi_v01/                   # 同上（游戏内标题 Q版菲比）
  HFFChar_Dafeiyu_v01/                  # 同上（游戏内标题 蓝色大肥鱼·中转站上班版）
  HFFChar_dajingyu_v01/                 # 同上（游戏内标题 大鲸鱼 · 低模全身版（规格整改 v01））
  HFFChar_Yaya_v01/                    # 同上（游戏内标题 娅娅（本地导入））
  HFFChar_Nuonuo_v01/                  # 同上（游戏内标题 糯糯（本地导入））
  HFFChar_Gugaxiangqie_v01/            # 同上（游戏内标题 咕嘎香企鹅（本地导入））
  HFFChar_Huitailang_v01/              # 同上（游戏内标题 Q版灰太狼（本地导入））
```

## 当前版本

| 项 | 值 |
|---|---|
| 外层引导器（固定） | `2.0.0`，`hffmomo-extension-2.0.0.zip` 23,909 B，SHA-256 `0ab0e803eba30625e995aab530f0f7a4b890eea750628351419d0a880df77a51` |
| 内层 runtime（可更新） | **当前（未实机）** `2.0.5`，`hffmomo-runtime-2.0.5.zip` 503,042 B，SHA-256 `30a73d9c46d1aa4cfbcf4de5e37c913f03f4d106dcf34b5fb65f3c5a2e63037c`；上一版 `2.0.4`，`hffmomo-runtime-2.0.4.zip` 501,938 B，SHA-256 `aa0e8996f9a65eb8b48e2e8d3091e36ec22544313e59909ec8c28669fdafb837` |
| 模型清单 | revision 17（更新后请重跑 `verify_repo.py` 校验清单与文件一致） |

| 模型 | data 大小（MB） | data SHA-256 |
|---|---:|---|
| Kipfel | 7.26 MB | `150b768922ed78f26897ec22b77d4ef05de6af023ad9f743162fc018ed4c61af` |
| Q版gimine | 5.64 MB | `8a4a7ff26e8fecca503fb15b02774427239e1f41b45ccbc4a974d3bec84f3d81` |
| 奶龙 | 1.93 MB | `1f6ed1cfc61da138967cba10eee5b9f9fae6abde866b81cd9ced9c45606dd639` |
| Q版菲比 | 1.26 MB | `2fa5364b6deca510327bd72ecca725f8d870b82815a612b8fa1757615dd62233` |
| 蓝色大肥鱼 | 42.42 MB | `8a1130aeaa708ba53024d9f4683568f4e7d5aacca520384b8635ad4e19b7720d` |
| 大鲸鱼 · 低模全身版 | 18.63 MB | `2a008469b7a70e417764351aac0f88ed5ceb762966c37b3af362bc5f94ce154a` |
| 娅娅（本地导入） | 22.19 MB | `dc515c6fbcdfb9185473fc70aa9c53ff51e9cca1d0da0d6fdd3b0359f0c8d81c` |
| 糯糯（本地导入） | 17.40 MB | `f63b88f57db3126c14c4e1419edc57b930ff5d6e9ebf74eeaece4182fc2e4934` |
| 咕嘎香企鹅（本地导入） | 13.75 MB | `28f3e2b2c40ef6dfc82948eb7bde33f5b33929f1ba8cf4feed0269d0c8b22622` |
| Q版灰太狼（本地导入） | 10.00 MB | `407f9c383e4448c1eaa37f096c1d0eec5e3b742206559789eba30fb71b0a9015` |

> 模型大小按 `1 MB = 1024 × 1024 字节` 换算，保留两位小数；清单中的原始字节数不变。

## 更新规则（维护者）

- **常规功能/性能更新只发内层 runtime**：改 `extensions/hffmomo/source/`，升 runtime 版本，新增 `runtime/packages/hffmomo-runtime-<新版本>.zip` 并更新 `runtime/manifest.json`；不覆盖旧版本 zip，**不要再改外层 `manifest.json`**（否则又会变成下次启动生效）。
- **外层引导器 2.0.0 固定**：只承担启动时检查并加载新 runtime；仅破坏性更新机制变更时才考虑新外层版本。改完跑 `verify_repo.py`。
- **模型**：覆盖对应 `models/<id>/` 文件后，更新 `hffmomo_models.json` 中 `files[].size` 与 `sha256`，并递增 `revision`。`installDir` 固定 `Human_Data/Workshop/Models/<id>`。
- **禁止热覆盖运行中的模型 data**：先退出游戏，等下次启动自动更新，否则会 `archive:/CAB-... is corrupted!`。
- **模型规范**：头部（不含帽子/头饰）整体等比放大到官方头顶高约 1.555 m 或略高，不拉长；手臂长度接近官方 0.728 m（可略短）；材质使用不透明 Geometry、ZWrite On、Blend Off，闭合部件 Cull Back，参考 Kipfel 亮度参数。
- **头发物理**：独立分件的驱动与模型一起交付；先离线渲染/构建验证，再实机冷启动看 `worker=True` 与异常日志。

## 历史版本说明

- 2026-12-25：**新增模型 Q版灰太狼（本地导入）**（模型原作 **扶摇din**，源文件《灰太狼.blend》，上传包《Q版灰太狼_by_扶摇din》；转换适配：HFFMomo 及贡献者，基于 HFFMomo 扩展，原项目作者 HFFmomo 及贡献者：<https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors>；`HFFChar_Huitailang_v01`，optional）。模型清单 revision 16 → 17；扩展 runtime 未改动。data 10.00 MB（10,483,589 B），SHA-256 `407f9c383e4448c1eaa37f096c1d0eec5e3b742206559789eba30fb71b0a9015`。28,443 顶点 / 31,041 三角 / 12 个不透明材质子网格 / 21 根骨骼（16 段布娃娃驱动，`JinmeiBody` FK 躯干/手臂/腿部）；完全保留 Q 版原始比例与尺寸（不做头部/整体等比放大、不拉伸躯干或腿、不外扩腿；按狼耳尖归一总高 1.000 m，含帽最高 0.9935 m；髋/膝/踝 0.2150 / 0.1350 / 0.0550 m；双脚内侧净间距 0.0248 m）；手臂按用户最新要求不拉伸，保留源文件自然下垂短手臂（骨肩→腕 0.2008 m，几何肩到末端约 0.236 m，短于通用 0.728 m 规范）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、ZWrite On、Blend Off、`_Tint=0.88`，亮度对齐 Kipfel：头/身体 0.010、毛发/四肢 0.006、腮红 0.008、补丁 0.005、衣饰/黑色 0），闭合部件 Cull Back、开放薄片（帽子缝线/左脸伤疤/腮红斜线）Cull Off；UV 顶点流按 Unity 16 字节对齐（stream0 后补 8 字节，UV 偏移 682,640），31,041 三角形绕序与法线一致；2 张 1024×1024 RGBA32 烘焙贴图（眼睛/肚皮贴花叠加不透明灰底）；无表情切换、IK、布料或发丝物理。**已验证**：离线构建、AssetBundle 回读、UV/绕序/贴图/骨骼长度复核、清单大小与 SHA-256；同模型早先版本曾在游戏内模型选择页与主菜单正常加载显示。**待确认**：当前不拉伸手臂版本的实机动作表现；源文件未内嵌授权条款，公开配布依据用户上传指示，如原作者有异议可下架。
- 2026-12-25：**新增模型 咕嘎香企鹅（本地导入）**（模型原作 **木子恶魔/MZEM**，源模型《咕嘎香企鹅》/ 香企鹅.vrm，bilibili：木子恶魔；转换适配：HFFMomo 及贡献者，基于 HFFMomo 扩展，原项目作者 HFFmomo 及贡献者：<https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors>；`HFFChar_Gugaxiangqie_v01`，optional）。模型清单 revision 15 → 16；扩展 runtime 未改动。data 13.75 MB（14,413,045 B），SHA-256 `28f3e2b2c40ef6dfc82948eb7bde33f5b33929f1ba8cf4feed0269d0c8b22622`。23,443 顶点 / 37,819 三角 / 6 个不透明材质子网格（Clothing_Closed / Clothing_Open / Hair_Closed / Hair_Open / Head_Closed / Head_Open，16-bit 索引）/ 86 根蒙皮骨（16 段布娃娃驱动，`JinmeiBody` FK 躯干/手臂/腿部）；整体绕地面原点等比放大 1.769385 倍（网格与骨骼一同放大，X/Y/Z 同比例、不拉长；不含企鹅兜帽/头饰的主发顶 1.560000 m，官方 1.555 m 略高 5 mm；颅顶 1.449668 m，兜帽顶 1.764344 m）；手臂按模型规范沿臂轴拉伸：上臂根（upper_arm）至手腕（hand）三维距离由 0.271543 m 拉伸至 0.728000 m（上臂 0.3736 m、前臂 0.3544 m，轴向系数 2.68097，截面不放大，按臂骨权重平滑门控，头发/头部臂骨权重为 0，翼尖 \|x\|≈1.2272/1.2325 m）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、ZWrite On、Blend Off、`_Tint=0.88`，亮度对齐 Kipfel：Head 0.010、Hair 0.006、Clothing 0），闭合部件（发夹、双脚、围巾闭合扣环、闭合五官件）与厚实体壳（连体服主体、脸部主壳）Cull Back，开放薄片（整片头发、围巾飘带、企鹅嘴片、睫毛、唇片及小型开放面部片）Cull Off；全 37,819 三角形绕序与法线一致；3 张 1024×1024 RGBA32 贴图；省略 BiaoQing 表情叠加层（60 三角）与 19 个形态键；无表情切换、IK、布料或发丝物理。**已验证**：离线构建、AssetBundle 回读、清单大小与 SHA-256、游戏内模型列表卡片与缩略图、实机绑定（86 骨驱动、Bind health 正常、布娃娃动画无异常日志）。**待确认**：源 VRM 元数据声明禁止修改与二次配布，公开合并前须取得原作者明确许可。
- 2026-12-25：**新增模型 糯糯（本地导入）**（模型原作 **木子恶魔/MZEM**，源模型《弗糯糯》/ 糯糯.vrm，bilibili：木子恶魔；转换适配：HFFMomo 及贡献者，基于 HFFMomo 扩展，原项目作者 HFFmomo 及贡献者：<https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors>；`HFFChar_Nuonuo_v01`，optional）。模型清单 revision 14 → 15；扩展 runtime 未改动。data 17.40 MB（18,245,101 B），SHA-256 `f63b88f57db3126c14c4e1419edc57b930ff5d6e9ebf74eeaece4182fc2e4934`。18,259 顶点 / 32,379 三角 / 6 个不透明材质子网格（Body_Closed / Clothing_Closed / Clothing_Open / Hair_Open / Head_Closed / Head_Open）/ 94 根蒙皮骨（16 段布娃娃驱动，`JinmeiBody` FK 躯干/手臂/腿部）；整体绕地面原点等比放大 1.59608454 倍（主发顶 1.560 m，官方 1.555 m 略高，不拉长；脸部颅顶 1.331 m），手臂按用户要求不做拉伸、保持源模型原始比例（肩至腕 0.274305 m，上臂 0.1549 m、前臂 0.1195 m，腕 |x|≈0.4179 m，指尖 |x|≈0.5577 m）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、ZWrite On、Blend Off、`_Tint=0.88`，亮度对齐 Kipfel：Body/Head 0.010、Hair 0.006、Clothing 0），闭合部件 Cull Back、开放发片/前襟细飘带/睫毛薄片 Cull Off；UV 顶点流按 Unity 16 字节对齐（stream0 后补 8 字节，UV 偏移 438,224），全部 32,379 三角形绕序与法线一致；4 张 1024×1024 RGBA32 贴图；无表情切换、IK、布料或发丝物理。**已验证**：离线构建、AssetBundle 回读、UV/绕序/贴图复核、清单大小与 SHA-256、游戏内实机外观（编辑角色界面贴图对齐正常、短手臂原比例、绑定健康 94 骨）。**待确认**：源 VRM 元数据声明禁止修改与二次配布，公开合并前须取得原作者明确许可。
- 2026-12-25：**新增模型 娅娅（本地导入）**（模型原作 **木子恶魔/MZEM**，源模型《娅娅1》/ 娅娅1.vrm；转换适配：HFFMomo 及贡献者，基于 HFFMomo 扩展，原项目作者 HFFmomo 及贡献者：<https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors>；`HFFChar_Yaya_v01`，optional）。模型清单 revision 13 → 14；扩展 runtime 未改动。data 22.19 MB，SHA-256 `dc515c6fbcdfb9185473fc70aa9c53ff51e9cca1d0da0d6fdd3b0359f0c8d81c`。30,732 顶点 / 36,781 三角 / 4 个不透明材质子网格 / 120 根蒙皮骨（16 段布娃娃驱动）；完全保留源模型原始体型比例与尺寸（包围盒 0.728×0.998×0.543 m，身高约 1.0 m，未做头/臂/腿放大拉伸）；不透明 Geometry（`_Mode=3`、`_Fill=0.028`、ZWrite On、Blend Off、`_Tint=0.88`，亮度对齐 Kipfel），闭合部件 Cull Back、开放薄片 Cull Off；UV 已按 Unity(v-up) 翻转；无表情切换、IK、布料或发丝物理。**已验证**：离线构建、AssetBundle 回读、贴图与 UV 复核、清单大小与 SHA-256。**待确认**：游戏内实机外观；源 VRM 元数据声明禁止修改与二次配布，公开合并前须取得原作者明确许可。
- 2026-12-25：**runtime 2.0.5（未实机）：引导卡新增「不再提示」按钮**（外层 bootstrap 2.0.0、模型 catalog rev13/6 模型未改动）。
  - **交互**：在 600×204@1080p 引导卡的标题行右上角新增小型胶囊按钮 `不再提示`（1080p 93×24px，720p 67×20px；低饱和淡紫底、普通字重，悬停变亮）。它只占右上角很小一块，不与标题、维护署名或右下角的物理暂停/恢复按钮重叠。点击左键后立即隐藏整张引导卡，并弹出 2.6 秒 toast `提示已关闭 · 不再自动显示`；只有该按钮消费鼠标事件，其余区域照旧不拦截输入。
  - **本地持久化**：`RuntimePerformanceMode`（`<game>/HFFMomo/runtime-settings.json`）新增 `guideHintDisabled`（默认 false）。旧版只有 `physicsEnabled` 的设置文件仍照常显示卡片；点击后保存为 true，之后重启游戏、切换物理暂停或更新 runtime 都保持隐藏。隐藏的只是菜单引导卡，F11 物理按钮/提示、表情切换、F8 提示、模型校验下载和联机都不受影响。想恢复提示：退出游戏后把该本地文件的 `"guideHintDisabled"` 改为 `false` 再启动（删除文件会同时把 `physicsEnabled` 恢复为默认 true）。
  - **验证**：`compile_runtime.ps1` exit0（仅旧 5 条 CS0414）；`package_runtime.py --version 2.0.5 --min-bootstrap 2.0.0 --stage-repo`；`verify_repo.py` → `VERIFY REPO OK (bootstrap 2.0.0 + runtime 2.0.5)`。DLL 162,304 B SHA-256 `2e8a8f1bf9be083d70b70fe0652ccd46dfc9a135eaafd0408079d3a033c4e2e3`；zip 503,042 B SHA-256 `30a73d9c46d1aa4cfbcf4de5e37c913f03f4d106dcf34b5fb65f3c5a2e63037c`；runtime manifest 437 B SHA-256 `67f45be2873bc7d55388ed24f0f8591fe1adac83c001693d4e334a98db90ebb0`。Mono harness 加载编译后 DLL：旧设置（physicsEnabled=false、无新键）读为可见 → DismissGuideHint 写回两个键 → 连续两个新进程读回 guideHintDisabled=true，期间 TogglePhysics 保留隐藏标记。PIL 离线预览（非实机）`build/hint_preview/hint_mock_1080.png`、`hint_toast_dismissed_1080.png`；1080p 按钮文字宽 64px/按钮 93px，720p 56px/67px。**未实机验证**。
- 2026-12-25：**runtime 2.0.4：引导卡整卡上移 + 本地一键暂停物理解算（按钮/F11）+ 模型更新后台暂存（已推送 commit `2676c29`，未实机）**（外层 bootstrap 2.0.0、模型 catalog rev13/6 模型未改动）。
  - **引导卡**：不是加高，而是恢复紧凑的 600×204@1080p（宽 800×0.75、基准高 272 不变，字号仍 16/20/17/17/14，六行文案/颜色/显示阶段不变）；右下边距改为 `CardBottomOffset=88f` 乘 `s`，1080p 底距 26→66px，整卡从 y=850 上移到 y=810（上移 40px），右距仍 26px。卡片右下署名行右侧新增胶囊按钮（184×24px@1080p，字号 16）：运行时紫底 `暂停物理解算 · F11`，暂停时琥珀底 `恢复物理解算 · F11`；仅该按钮区域消费鼠标左键，其他区域不拦输入。`F11` 任意时刻可切换，顶部居中 380×48px 暖色 toast 2.6s：`物理解算已暂停 · F11 恢复` / `物理解算已恢复 · F11 暂停`。
  - **一键停止（本地、不卸载）**：`source/RuntimePerformanceMode.cs` 读写 `<game>/HFFMomo/runtime-settings.json`（默认 true，重启保持）；暂停时 `RamuneDriver.LateUpdate` 仍执行基础骨架、表情/同步/耳动，但跳过 Kipfel/Jinmei/Feibi 三个 hair/tail 求解器的 `Simulate` 提交，后台 worker 无任务休眠几乎零 CPU；模型目录与更新检查完全不动。恢复时版本号变化触发各驱动 `InvalidateForResume()` 清旧 mailbox/epoch，下一帧从当前骨架姿态重置求解；不需要重启或重下。
  - **启动/更新黑屏卡顿修复**：根因是 `ExtensionModelInstaller.EnsureModels` 在 Unity 主线程同步启动 PowerShell 并 `WaitForExit(600000)`，每次启动都要联网查 Gitee/GitHub/jsDelivr、校验/下载大模型。现启动先同步执行极快的 `ApplyStagedModels`（把 `<game>/HFFMomo/ModelStaging/<id>/` 完整包替换进 live `Models/<id>`，旧目录备份到 `_applied/<id>_<ticks>`，失败回滚；仅本地磁盘移动），随后 PowerShell 由 BelowNormal 后台线程运行，日志经队列由 `PlayerGuideHint.Update` 的 `PumpLogs` 输出到游戏日志，主线程立即返回。
  - **模型更新脚本**：`tools/Deploy-HFFMomoModels.ps1` 新增 `-StageDir`（package_runtime 打进 runtime 包；固定外层 bootstrap 内旧脚本不改）。stage-only 绝不写 live Models：只读复用长度+SHA 有效的本地文件，缺失文件下载到 `_partial_<id>` 并逐文件复验大小+SHA-256，全部通过后写 `.hffmomo_ready` 并原子重命名为 `<id>`；完整暂存包下一次启动由 `ApplyStagedModels` 应用，因此**新下载模型/更新下次启动生效**，首次升级后的第一次启动尚无暂存包，只后台检查下载，不再阻塞黑屏。
  - **验证**：`compile_runtime.ps1` exit0（仅旧 5 条 CS0414）；`package_runtime.py --version 2.0.4 --min-bootstrap 2.0.0 --stage-repo`；`verify_repo.py` → `VERIFY REPO OK (bootstrap 2.0.0 + runtime 2.0.4)`（verifier 对固定 bootstrap 包内旧 Deploy 脚本改用 SHA-256 pin `270049a9…9f0ab`，runtime 需与 tools 新脚本字节一致）。DLL `160,256 B` SHA-256 `21cf158b0ec7f53eea779e59406b9d7b7999a9caaa5fdeaa34b58a3ec468286c`；zip 501,938 B SHA-256 `aa0e8996f9a65eb8b48e2e8d3091e36ec22544313e59909ec8c28669fdafb837`；runtime manifest 437 B SHA-256 `c7f21f3c9148aec0ed80d30e5662db7ad043ecc55b67594688a93e80218b8f84`。
  - **离线/harness 验证**：fake 根 + 真实 PowerShell 5.1 staging 下载 rev13 菲比三件成功、live 目录始终未被 stage-only 改写；本地校验齐全时 already up to date；缺 thumbnail 时复用本地 data/meta 仅补下 thumbnail（reusedValidLocal=2, downloaded=1）；mono harness 实测 EnsureModels 约 76ms 返回，后台 worker 日志仅随后由 PumpLogs 输出，ApplyStagedModels 实际换目录并备份旧目录；mono+最小 UnityEngine stub 实测物理设置默认 true→切换写 false→新进程读回 false→切回 true 的持久化。PIL 离线预览（非实机）`build/hint_preview/hint_mock_1080.png`（运行态紫按钮 sha `0167becf…b6f9`）、`hint_mock_paused_1080.png`（琥珀按钮）、`hint_toast_resumed_1080.png`、`hint_toast_paused_1080.png`；1080p 卡片 600×204 位置 (1294,810)，按钮 184×24，文字/按钮/toast 均容纳。**未实机验证**：真机启动黑屏改善、实际 F11/按钮点击与恢复、模型后台下载耗时/首次新模型需重启；小白人切换按用户要求不做。
- 2026-12-25：**runtime 2.0.3：F8 自由视角下按住 Alt 显示临时小提示弹窗**（外层 bootstrap 2.0.0、模型 catalog rev13 未改动）。新增 `source/F8ExpressionHint.cs`（纯绘制、仅 Repaint，不读输入不拦事件），Kipfel 与 Q版gimine（Jinmei）两个面部驱动接入 `f8HintVisible`：仅 `FreeRoamCam.allowFreeRoam && Alt 按住 && 菜单非激活` 时在屏幕底部居中绘制 560×116@1080p 圆角小卡（距底 66px，左侧渐变竖条，标题 `F8 自由视角 · 表情切换`、右上实时 `当前：<表情/口型名>`、主行 `鼠标左键：上一个　·　鼠标右键：下一个`、副行 `松开 Alt 关闭　·　滚轮仍用于镜头`），松开 Alt（或退出 F8 / 禁用组件）立即消失；F8 下仍不打开径向轮盘、不读取滚轮（滚轮只给 FreeRoamCam 调 FOV），Alt+左键/右键仍切换上一个/下一个且弹窗当前名实时更新。普通模式 Alt+滚轮照旧开轮盘，绝不绘制此弹窗。DLL 148,992 B，SHA-256 `40d20728dca912003aec53f4e00e47ba4a1889ac655cc2b3361c3b91d35a5965`；runtime 包 494,939 B，SHA-256 `12a3feaf20d0fd4fb8b68cc68bf7ecdac1860da9743e8dc53732469e82b898cf`；runtime manifest 437 B，SHA-256 `a947084af3dbd35308591e83229bcb55254d9a4c92a1a6a0b7de090d18bbddc9`。**已验证**：`compile_runtime.ps1` exit0（仅 5 条旧 CS0414）、打包 stage-repo、`verify_repo.py` → `VERIFY REPO OK (bootstrap 2.0.0 + runtime 2.0.3)`；CecilDump 确认编译后的两个驱动 `OnGUI/UpdateWheelInput` 都只在 `FreeRoamCam.allowFreeRoam`+`f8HintVisible` 时调用 `F8ExpressionHint::Draw`，DLL 内嵌四条弹窗文案；PIL 离线预览 `build/hint_preview/f8_popup_mock_1080.png`（非实机截图）排版四行宽约 220/133/420/273px，可用 505px。**待确认**：2.0.3 实机加载、弹窗外观/按住与松开 Alt 的显示时机（2.0.1 已由用户实机加载并确认普通 Alt+滚轮轮盘及 F8 下 Alt+左右键切换；2.0.2 未单独实机）。
- 2026-12-25：**runtime 2.0.2：游戏内引导卡片整体缩小到 75%（修正主菜单遮挡角色）**（外层 bootstrap 2.0.0、模型 catalog rev13 未改动）。用户实机截图反馈原 800×272@1080p 卡片「太大了」；`PlayerGuideHint.cs` 新增 `CardScale = 0.75f` 并乘到布局缩放 `s` 上（`s = Clamp(Screen.height/1080, 0.72, 2.5) * 0.75f`），整卡线性缩至 **600×204@1080p**（原约 56% 面积），右下边距 34→26px、字号约 16/20/17/17/14、圆角与竖条/阴影/间距等比缩小；720p 下约 432×147。**六行文案、显示的菜单阶段、仅 Repaint 非交互绘制、普通 Alt+滚轮与 F8 下 Alt+鼠标左键/右键切表情、涂色警告与署名 `HFFMomo 由 墨墨、六六、灰灰 共同维护` 全部不变**；无输入逻辑改动。DLL 144,896 B，SHA-256 `dbf2bbfa4f9acf80516e1d9ae75510299c0658ae386cfb8c8eb9d0ba9543add9`；runtime 包 493,440 B，SHA-256 `a880123e5f48e6e3999bc8ecb2444fb7ec9efda908cd2614da825a0f68184074`；runtime manifest 437 B，SHA-256 `e06c47dc635f64fb7a6887c728545dd55187a86d9430d5a7314d7fd8edbfce13`。**已验证**：`compile_runtime.ps1` exit0（仅 5 条旧 CS0414）、`package_runtime.py --version 2.0.2 --min-bootstrap 2.0.0 --stage-repo`、`verify_repo.py` → `VERIFY REPO OK (bootstrap 2.0.0 + runtime 2.0.2)`；PIL 复刻离线预览 `build\hint_preview\hint_mock_1080.png` 实测 1080p 卡片 600×204、位置 (1294,850)、可用文本宽 556.5px，六行实测宽约 154/446/410/443/391/264px（定制根页/编辑页两行下一步文案缩后 480/494px 也容纳），720p 最小字号约束下可容纳；外层包/清单与模型清单均未动。**待确认**：2.0.2 实机加载与实机显示（2.0.1 已由用户实机加载并确认 F8 下 Alt+左右键可切换；F8 下不显示轮盘属有意设计）。
- 2026-12-25：**runtime 2.0.1：新增游戏内玩家引导卡片 + 普通视角 Alt+滚轮 / F8 自由视角 Alt+鼠标左键/右键切表情**（外层 bootstrap 2.0.0、模型 catalog rev13 未改动）。主菜单右下角显示模型入口 `主界面 →「定制」→「编辑」→「模型」`；引导卡片六行说明（五行原有提示 + 底部维护署名）：`换表情（Kipfel / Q版gimine）｜普通视角：Alt+滚轮`、`F8 自由视角：Alt+鼠标左键 上一个 · Alt+鼠标右键 下一个`，并以琥珀色醒目文字警告 `注意：使用模型后不要点击「涂色」，否则会卡死。`，底部以低饱和淡紫色署名 `HFFMomo 由 墨墨、六六、灰灰 共同维护`。定制根页/编辑页给出下一步提示并同样显示警告，模型列表页、游戏中与暂停时不显示。仅 Repaint 绘制的非交互卡片，不拦截输入。**表情切换**：`KipfelFaceDriver`/`JinmeiFaceDriver` 的 `UpdateWheelInput` 普通模式下完全保留按住 Alt+滚轮（上=上一个 / 下=下一个、径向轮盘、轮盘帮助/日志）；仅当 `FreeRoamCam.allowFreeRoam`（F8 自由摄像机）为真时关闭已开轮盘、滚轮留给游戏调 FOV，并改为按住 Alt 时 `GetMouseButtonDown(0)`=上一个、`GetMouseButtonDown(1)`=下一个，走原有 `ApplyWheelExpression`/`ApplyMode` 表情应用与同步路径，菜单界面忽略。不移动/解锁光标；无 U/V 键盘快捷键。`OpenWheel` 仍保留 `FreeRoamCam.allowFreeRoam` 守卫。源码 `extensions/hffmomo/source/PlayerGuideHint.cs` 与 `HFFHairPatch.cs`。DLL 144,896 B，SHA-256 `17f860b7abbba0b75383056b4f3ee6d607e5f1e95f27ac5e53b9996c7097ab95`；runtime 包 493,133 B，SHA-256 `d5d89ca3e609d6d71a38082c32cff7fe1dd079d72091fb4edb830508c0788f0a`；runtime manifest 437 B，SHA-256 `5d418005304fb76d9ba2d3721382bf21ba843e9c22211c6f4dec178d30fe2bde`。**已验证**：`compile_runtime.ps1` exit0（仅 5 条旧 CS0414）、`package_runtime.py --version 2.0.1 --min-bootstrap 2.0.0 --stage-repo`、`verify_repo.py` → `VERIFY REPO OK (bootstrap 2.0.0 + runtime 2.0.1)`；CIL 扫描确认两个驱动的 `UpdateWheelInput` 先读 `FreeRoamCam.allowFreeRoam`，其分支内 `GetMouseButtonDown(0)` / `GetMouseButtonDown(1)` 分别调用上一/下一个，普通模式 `get_mouseScrollDelta` 路径保留，两个 `OpenWheel` 守卫仍在，扫描无 KeyCode.U/V 引用；DLL 内含 UTF-16 署名文本、包内 README 含署名；PIL 复刻离线预览 `build\hint_preview\hint_mock_1080.png` 校验六行文本宽 210/580/552/599/529/361px（可用 742；卡片 800×272@1080p）。**待确认**：游戏内实际菜单位置、实机显示及 F8 下 Alt+左右键切换与游戏/YxMod 默认鼠标绑定是否冲突、滚轮调镜头共存（未实机）。
- 2026-12-25：**新增模型 大鲸鱼 · 低模全身版（哦鲸鲸）**（原作者 **突破次元的震震**，模之屋；源模型《哦鲸鲸》V0.18 · FBX 低模版；转换适配：本地贡献者；`HFFChar_dajingyu_v01`，optional）。模型清单 revision 12 → 13；扩展 runtime 未改动。data 18.63 MB，SHA-256 `2a008469b7a70e417764351aac0f88ed5ceb762966c37b3af362bc5f94ce154a`。7,742 顶点 / 10,363 三角 / 7 个材质子网格（5 种材质）/ 65 根蒙皮骨；主发顶 1.555 m、含呆毛尖 1.736 m，肩至腕 0.728 m、指尖 ±0.960 m；不透明 Geometry，闭合部件 Cull Back，开放薄片 Cull Off；无表情切换、IK、布料或发丝物理。**已验证**：离线构建、AssetBundle 回读（`VERIFY DONE ALL_OK`）、清单大小与 SHA-256、游戏内模型选择页卡片与预览。**待确认**：实机全身动作与步态。原模型规则允许非商业二次配布，须保留完整规则、署名与借物表。
- 2026-12-25：**新增模型 蓝色大肥鱼·中转站上班版**（原作者 **木子恶魔/MZEM**，源模型 肥鱼克.vrm；转换适配：本地贡献者；`HFFChar_Dafeiyu_v01`，optional）。模型清单 revision 11 → 12；扩展 runtime 未改动。data 42.42 MB，SHA-256 `8a1130aeaa708ba53024d9f4683568f4e7d5aacca520384b8635ad4e19b7720d`。32,334 顶点 / 54,968 三角 / 10 个不透明材质 / 222 骨；头部保持 1.555 m（含前额细发丝 1.633 m），肩腕三维距离 0.728 m，手掌外露；闭合服装与头/身体 Cull Back，开放发片 Cull Off；被动 FK 腿。**已验证**：离线构建、AssetBundle 回读、清单大小与 SHA-256 校验。**待确认**：游戏内实机外观与步态；源模型声明禁止二次配布，公开合并前须取得原作者明确许可。
- 2026-12-24：**双层更新架构 2.0.0**（离线校验通过；运行时功能等同 1.0.5，模型清单 rev11 未变）：外层固定引导器 + 可更新内层 runtime；启动时同步弹出进度窗更新并在同一次启动直接加载新版，无需退出重进；更新失败自动回退本地可用版本。1.0.5 旧单层入口与历史包仍保留。
- 2026-12-24：扩展 1.0.4 / 模型清单 revision 10（已离线校验，未实机）：
  - 新增模型 **Q版菲比**（作者 木子恶魔，`HFFChar_Feibi_v01`，optional）。`FeibiBody` 14,482 顶点 / 21,280 三角 + 独立后发 `FeibiHair` 2,845 顶点 / 5,432 三角 / 1 材质（一整片、不拆股），共 87 骨；`FeibiHairDriver` 后台 CPU 线程 `HFFMomo-FeibiHairSolver` 单链 4 关节整体飘动（根部固定，3 段动态），直立自然下垂、弯腰整片平行飘在身后并略上扬。等比放大使头顶（不含帽）1.60 m，手臂分段拉长至指尖 ±0.96 m（比官方略短）。
  - **Q版gimine 调整**：身高改按不含呆毛的真实头顶（猫耳尖）对齐官方 1.555 m，含呆毛顶部约 1.630 m（此前误把呆毛尖当头顶对齐，导致本体偏矮）；`JinmeiHairDriver` 在弯腰/趴下（胸 up Y 0.92→0.20）时把三条后发链平滑混合到菲比式统一后飘方向 + 略上扬的阻尼弹簧导向，直立仍保留原 Verlet 风/重力，尾巴不变。
- 2026-12-24：扩展 1.0.5 / 模型清单 revision 11（已构建与离线校验，未实机）：
  - **Q版菲比材质修复**：VRM 镜像 X 后三角绕序全反（20/20 子网格为背面），叠加 Cull Off 导致法线翻反、双面叠画而洗白/半透明；重导出翻正绕序，13 个实心材质改 Cull Back，仅前/后两片薄发保持双面。模型 data 更新为 1.26 MB。
  - **弯腰后发方向修复（Q版菲比 + Q版gimine）**：后发主体方向改用上身相对骨盆的真实水平前倾位移 `chest.position - hips.position`，不再使用深弯腰时退化的 forward 投影；两模型弯腰时头发均向正后方平行飘动，不再向右倾斜。
  - **Q版gimine 后发高度收敛**：满弯浮动上扬由 0.28 降至 0.12（约 7°），阻尼 15→22，后发不再翘太高；尾巴保持原物理。
- 2026-12-24：模型清单 revision 8：修复 Q版gimine 趴耳 `EarFoldL/R` 把整只耳朵一起转动导致耳根离开模型的问题；改为耳根轮廓权重 0 固定、按到耳根距离 smoothstep 渐增后叠加旋转，耳毛同步（扩展仍 1.0.3）。
- 2026-12-24：扩展 1.0.3 / 模型清单 revision 7：Q版gimine 拆出独立头发分件 `JinmeiHair`（15,353 顶点 / 14,867 三角），新增 `JinmeiHairDriver`（头发 3 链 6 动态 + 尾巴 9 动态，后台 CPU 线程 `HFFMomo-JinmeiHairSolver`，防穿模胶囊 15 个）与 `JinmeiEarDriver`（`EarFoldL/R` 随机快速趴耳/立耳）；手臂在上版基础上缩短 1/4（世界指尖 |x|≈0.7382 m），头顶仍 1.555 m。
- 2026-12-24：仓库整理，移除 BepInEx 时代旧文件（`bepinex/`、`runtime/`、`releases/`、`launcher/`、`autoupdate.txt`、`latest.json`、`manifest*.json`）；需要查阅可回溯 git 历史。
- 2026-12-24：金妹 Q 版更名为 **Q版gimine**（作者 bruce5800）；三模型在 `metadata.json` 与清单中加入作者署名；金妹/奶龙材质与比例修复，清单 revision 5 → 6。
- 旧 BepInEx / v8.x 一键安装器已废弃，不再随本仓库分发。
