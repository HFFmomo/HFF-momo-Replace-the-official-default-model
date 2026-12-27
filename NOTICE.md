# NOTICE — 版权、署名与第三方组件声明

Copyright (c) 2026 HFFmomo 及其贡献者（HFFmomo and contributors）

原项目：**HFFMomo — Human Fall Flat 角色模型与表情扩展**  
GitHub：<https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model>  
Gitee 镜像：<https://gitee.com/hffmomo/HFF-momo-Replace-the-official-default-model>

本文件说明 [`LICENSE`](./LICENSE)（HFFMomo 非商业源码公开许可证 1.0）的适用范围、模型与第三方组件的权利归属，以及二次修改时推荐的署名格式。

## 1. 本许可证覆盖的内容

由 HFFmomo 及贡献者原创并纳入本仓库的以下内容，适用本许可证：

- `extensions/hffmomo/source/` 下的扩展运行时源码；
- `extensions/hffmomo/bootstrap/source/` 下的引导器、更新器与安全解压源码；
- `extensions/hffmomo/` 下的清单、说明与由上述源码构建的原始扩展包；
- 本仓库中由 HFFmomo 原创的构建/打包/部署脚本、文档与原创配置。

除非文件自身另有明确许可声明，上述内容均按《HFFMomo 非商业源码公开许可证 1.0》提供。

## 2. 模型资产（不在本许可证授权范围内）

模型资产的权利归各自原作者所有。本仓库仅提供面向《Human Fall Flat》的本地格式转换、绑定适配和驱动代码，不改变模型原件及角色形象的权利归属。

| 模型 | 仓库目录 | 原作者（按 README 署名） |
|---|---|---|
| Kipfel · 全身初版 | `models/HFFChar_Kipfel_v01/` | 银河9612 |
| Q版gimine（原金妹 Q 版） | `models/HFFChar_Jinmei_v01/` | bruce5800 |
| 奶龙 · 全身模型 | `models/HFFChar_Nailong_v01/` | 宾格洛 |
| Q版菲比 | `models/HFFChar_Feibi_v01/` | 木子恶魔 |
| 蓝色大肥鱼·中转站上班版 | `models/HFFChar_Dafeiyu_v01/` | 木子恶魔/MZEM |
| 大鲸鱼 · 低模全身版（哦鲸鲸） | `models/HFFChar_dajingyu_v01/` | 突破次元的震震（模之屋） |
| 娅娅（本地导入） | `models/HFFChar_Yaya_v01/` | 木子恶魔/MZEM |
| 糯糯（本地导入） | `models/HFFChar_Nuonuo_v01/` | 木子恶魔/MZEM |
| 咕嘎香企鹅（本地导入） | `models/HFFChar_Gugaxiangqie_v01/` | 木子恶魔/MZEM |
| Q版灰太狼（本地导入） | `models/HFFChar_Huitailang_v01/` | 扶摇din |
| Doro（本地导入） | `models/HFFChar_Doro_v01/` | 木子恶魔/MZEM |
| 原神·可莉（本地导入） | `models/HFFChar_Klee_v01/` | miHoYo（原神，模型版权）；神帝宇（模型编辑） |
| 莱亚Q（本地导入） | `models/HFFChar_Laiya_v01/` | 白泽（模型编辑）；战双帕弥什（原模型版权） |
| 原神·派蒙（本地导入） | `models/HFFChar_Paimon_v01/` | miHoYo（原神，模型版权）；神帝宇（模型编辑） |
| 原神·纳西妲（本地导入） | `models/HFFChar_Naxidan_v01/` | miHoYo（原神，模型版权）；模型编辑作者未标注 |
| 桑多涅猫猫（修改版） | `models/HFFChar_SandroneCat_v01/` | 突破次元的震震（模型制作，模之屋）；miHoYo（《原神》角色与设计来源，非官方同人） |

**蓝色大肥鱼**源模型《蓝色大肥鱼 中转站上班版》（肥鱼克.vrm）由 **木子恶魔/MZEM** 制作，其原始声明明确禁止将模型文件以任何形式二次配布；取得原作者明确书面许可前，不得公开合并或分发本模型条目。

**大鲸鱼 · 低模全身版**源模型《哦鲸鲸》V0.18 · FBX 低模版由 **突破次元的震震**（模之屋）制作；角色原型为 DeepSeek 鲸鱼娘（非官方同人创作），形象风格参考 @Y悠嗖O、@这个刀子真甜（bilibili）。原模型使用与配布规则允许非商业修改与二次配布，但须保留完整规则、原作者署名、原始配布页面信息和借物表；本条目为本地格式转换与适配修改版，非官方作品。完整规则与借物表见 [`docs/Dajingyu_source_license.txt`](./docs/Dajingyu_source_license.txt) 与 [`docs/Dajingyu_credits.txt`](./docs/Dajingyu_credits.txt)。

**娅娅（本地导入）**源模型《娅娅1》（娅娅1.vrm）由 **木子恶魔/MZEM** 制作；其内嵌 VRM 元数据声明 `allowRedistribution: false`、`avatarPermission: onlyAuthor`、`modification: prohibited`，即仅限作者本人使用、禁止修改、禁止二次配布。本条目仅做了面向 Human Fall Flat 的格式转换与驱动适配，**必须在取得原作者明确许可后才可公开分发**；署名、源授权字段与转换说明见 [`docs/Yaya_credits.txt`](./docs/Yaya_credits.txt)。

**糯糯（本地导入）**源模型《弗糯糯》（糯糯.vrm）由 **木子恶魔/MZEM**（bilibili：木子恶魔）制作；其内嵌 VRM 元数据声明 `allowRedistribution: false`、`avatarPermission: onlyAuthor`、`modification: prohibited`，即仅限作者本人使用、禁止修改、禁止二次配布。本条目仅做了面向 Human Fall Flat 的格式转换与驱动适配，**必须在取得原作者明确许可后才可公开分发**；署名、源授权字段与转换说明见 [`docs/Nuonuo_credits.txt`](./docs/Nuonuo_credits.txt)。

**咕嘎香企鹅（本地导入）**源模型《咕嘎香企鹅》（香企鹅.vrm）由 **木子恶魔/MZEM**（bilibili：木子恶魔）制作；其内嵌 VRM 元数据声明 `allowRedistribution: false`、`avatarPermission: onlyAuthor`、`modification: prohibited`，即仅限作者本人使用、禁止修改、禁止二次配布。本条目仅做了面向 Human Fall Flat 的格式转换与驱动适配，**必须在取得原作者明确许可后才可公开分发**；署名、源授权字段与转换说明见 [`docs/Gugaxiangqie_credits.txt`](./docs/Gugaxiangqie_credits.txt)。

**Q版灰太狼（本地导入）**源模型《Q版灰太狼》（源文件《灰太狼.blend》，上传包《Q版灰太狼_by_扶摇din》）由 **扶摇din** 制作；源文件未内嵌作者/授权元数据，本条目依据用户提供的源文件与上传指示进行面向 Human Fall Flat 的本地格式转换与驱动适配，非官方作品，模型及角色形象权利归原作者所有；如原作者对配布有异议可联系维护者下架。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)），署名与说明见 [`docs/Huitailang_credits.txt`](./docs/Huitailang_credits.txt)。

**Doro（本地导入）**源模型《Doro》（Doro.vrm，VRM 1.0）由 **木子恶魔/MZEM**（bilibili：木子恶魔）制作；其内嵌 VRM 元数据声明 `allowRedistribution: false`、`avatarPermission: onlySeparatelyLicensedPerson`、`modification: prohibited`，原附带《免责声明》允许个人非商业使用与不影响基础外观的轻量修改，但明确禁止二次配布且修改后的版本不得二次配布。本条目仅做了面向 Human Fall Flat 的格式转换与驱动适配，**必须在取得原作者明确许可后才可公开分发**；署名、源授权字段与转换说明见 [`docs/Doro_credits.txt`](./docs/Doro_credits.txt) 与 [`docs/Doro_source_model_disclaimer.txt`](./docs/Doro_source_model_disclaimer.txt)。

**原神·可莉（本地导入）**源模型《可莉》（源文件「可莉2.0.pmx」，压缩包《可莉_by_原神》）模型编辑 **神帝宇**，模型版权 **miHoYo**（原神）；源包《使用规则.txt》与 PMX 注释写明：允许改造、优化骨骼和刚体、重制 UV，但**请勿二次配布、请勿用于商业用途**（另禁止用于 18 禁、极端宗教宣传、血腥恐怖猎奇、人身攻击等）。本条目仅做了面向 Human Fall Flat 的格式转换与驱动适配，**必须在取得模型编辑者与权利人明确许可后才可公开分发**；署名、源规则与转换说明见 [`docs/Klee_credits.txt`](./docs/Klee_credits.txt)。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)）。

**莱亚Q（本地导入）**源模型《莱亚Q》（源文件「莱亚Q.pmx」，源包《【战双帕弥什】莱亚Q_配布用_by_白泽》）模型编辑 **白泽**（bilibili：<https://space.bilibili.com/1855686587>），角色与模型版权属 **战双帕弥什**（官方模型配布：<https://www.aplaybox.com/u/870811726>）。源包《Readme.txt》要求借物表注明「模型：战双帕弥什/白泽」，允许改造与物理、权重、表情、spa、toon 等优化，但**禁止拆取部件/贴图、禁止「制作视频以外的用途」、禁止「对于模型的二次配布（无论是否改造）」**，并禁止改造为其他角色、用于违法/R18/血腥暴力/侮辱角色/违反公序良俗的内容、商业使用及谎称原作者。本条目仅做了面向 Human Fall Flat 的格式转换与驱动适配，**已取得模型编辑作者白泽与权利人的明确许可，可在本仓库公开配布（仅限非商业；2026-12-26 维护者 huiawa 确认）**；如需下架或调整署名请联系维护者。完整源规则与借物表见 [`docs/Laiya_source_license.txt`](./docs/Laiya_source_license.txt) 与 [`docs/Laiya_credits.txt`](./docs/Laiya_credits.txt)。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)）。

**原神·派蒙（本地导入）**源模型《派蒙》（源文件「派蒙.pmx」，压缩包《派蒙_by_原神》）模型编辑 **神帝宇**，模型版权 **miHoYo**（原神）；源包《使用规则.txt》与 PMX 注释写明：允许改造、优化骨骼和刚体、重制 UV，但**请勿二次配布、请勿用于商业用途**（另禁止用于 18 禁、极端宗教宣传、血腥恐怖猎奇、人身攻击等）。本条目仅做了面向 Human Fall Flat 的格式转换与驱动适配，**必须在取得模型编辑者与权利人明确许可后才可公开分发**；署名、源规则与转换说明见 [`docs/Paimon_credits.txt`](./docs/Paimon_credits.txt) 与 [`docs/Paimon_source_license.txt`](./docs/Paimon_source_license.txt)。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者；[Contributors](https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model/graphs/contributors)）。

**桑多涅猫猫（修改版）**源模型《桑多涅猫猫》V24 · FBX 低模版（`Sandrone-Cat.fbx`）由 **突破次元的震震**（模之屋；B站 UID 1220436433）制作；角色与设计来源为 **miHoYo**《原神》桑多涅（「木偶」，非官方同人模型）。源《配布规则 V1.0》允许非商业修改、格式转换与转换版/修改版的免费二次配布，条件为保留完整规则、原作者署名、原始配布页面信息和借物表并明确标注「修改版」，禁止商业用途。本条目为面向 Human Fall Flat 的转换适配修改版（含手臂缩短三分之一的改动），非官方作品。完整源规则与借物表见 [`docs/SandroneCat_source_license.txt`](./docs/SandroneCat_source_license.txt) 与 [`docs/SandroneCat_credits.txt`](./docs/SandroneCat_credits.txt)。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者）。

**原神·纳西妲（本地导入）**源模型《纳西妲》（源文件「纳西妲.pmx」），角色与模型版权属 **miHoYo**（原神）；源包未附带作者信息与授权条款，模型编辑作者未标注。本条目为依据用户提供的源文件与上传指示进行的面向 Human Fall Flat 的本地格式转换与驱动适配，非官方作品，保留并注明模型与角色版权归属；**如原作者（模型编辑者）对配布有异议，可联系维护者下架或调整署名**。署名、转换记录与源文件说明见 [`docs/Naxidan_credits.txt`](./docs/Naxidan_credits.txt)。转换适配基于 **HFFMomo**（原作者：HFFmomo 及贡献者）。

**模型资产仅按各原作者授权/说明用于个人非商业娱乐；未经原作者及必要权利人许可，不得商用、转售、付费分发或二次分发模型资产。** 下载或使用本仓库代码，不代表获得模型版权的转授权。模型使用还应遵守模型来源页面的原始许可。

## 3. 第三方组件

扩展包内随附的第三方组件（包括但不限于 **0Harmony / HarmonyX、MonoMod.RuntimeDetour、MonoMod.Utils、Mono.Cecil 及相关程序集**）版权归各自项目原作者所有，并继续按各自的原许可证（如 MIT 等）授权。它们不属于 HFFmomo 原创代码，也不因本许可证而被重新许可或改变许可条件。具体以各依赖包随附的许可证及上游项目页面为准。

## 4. 游戏、宿主与商标

- 《Human Fall Flat》及其内容版权归其权利人所有；本仓库与游戏发行商/开发商无隶属或官方合作关系。
- Unity、Steam 为各自权利人的商标；YxMod 为其作者维护的宿主项目，本仓库不对其代码主张版权，也未获授权代表其发表声明。
- 本许可证不授予使用上述名称、商标或标识作商业推广或暗示官方认可的权利。

## 5. 二次修改的署名格式

当你基于本作品制作并分发修改版时，可在 README、发行说明或“关于”页使用以下格式：

> 本修改版基于 **HFFMomo**（原作者：HFFmomo 及贡献者；原项目：<https://github.com/HFFmomo/HFF-momo-Replace-the-official-default-model> ）。  
> 修改者：<你的名称/ID>  
> 修改日期：<YYYY-MM-DD>  
> 修改内容：<简述修改的文件或功能，例如：调整头发求解参数、修复某模型驱动问题等>  
> 本修改版与原作者官方版本无关，依《HFFMomo 非商业源码公开许可证 1.0》分发，仅限非商业用途。如需查看完整条款，见随附的 LICENSE。

同时请保留原版权声明、许可证文本以及随附模型/第三方组件的原有署名和许可信息。

## 6. 商业授权

本仓库未通过上述许可证授予任何商业使用权。如希望获得商业使用授权，请先通过仓库主页所示联系方式（如 GitHub Issues）联系版权人；未取得书面授权前，请勿将本作品或修改版用于任何商业目的或进行售卖。
