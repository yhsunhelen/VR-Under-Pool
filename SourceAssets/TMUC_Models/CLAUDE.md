# Ten Minutes Until Closing — 项目交接说明

UW Techin599 的单人 VR 课程项目，目标平台是 Meta Quest 2，引擎为 Unity（URP + XR Interaction Toolkit）。
本文件写于 2026-11-01，汇总了之前在另一台电脑上与 Claude 的多轮讨论。完整原始对话导出在 `docs/`。

**和用户交流用中文；游戏里出现的所有文字（海报、标牌、广播等）一律用英文。**

## 故事和玩法（已定稿）
- 玩家是曙光游泳馆（Dawn Aquatic Center，1999 年开馆，即将拆除）的闭馆清洁员。整个游戏在同一个泳池里循环三次，规则不变，空间越来越异常。
- **核心循环**：每关把 4 件器材归位：2 块浮板放回柜子槽位，游泳圈和金属浮球放进蓝色浮绳围成的归还区。每归还一件，出口上方亮一盏灯；4 盏全亮后，员工通道才通往下一关，否则走过通道会回到本关，已完成的进度保留。
- **失物线**：每关有一件属于同一个孩子的失物（第一关泳镜、第二关 1999 年的游泳证、第三关拖鞋）。失物不计入亮灯，它的去向决定结局。
- **隐藏真相**：玩家就是当年开馆那天学会游泳的孩子陈小满（游泳证上写 Xiaoman Chen，值班表上写 X. Chen）。泳池里的“折射”现象（借自《湮灭》）在努力保存这个地方，但只能保存形状，保存不了人。核心问题是：保存一个地方的样子，是否就保存了曾经在那里生活的人？
- **广播**：距离闭馆还有十分钟 → 九天 → 一百年。只是叙事线索，不是真正的倒计时。
- **三关**：
  1. 正常泳池，黄昏（21:50）。
  2. 空泳池：游泳圈和浮球悬在原来的水面高度，有“记忆水面”（头低于它时声音变闷）；配延时天空。
  3. 泳池倒悬在天花板上：游泳圈和浮球受向上的重力，要在归还区下方松手让它们浮上去；玩家本身的重力不变，视角不翻转。
- **结局**：闭馆（失物都交到失物招领箱，空地已拆完）、带走（拿着失物离开，空地长满花）、留馆（复用第一关，视角固定在 2 号椅上）。

## 美术方向（用户已确认的选择）
- 池核（Poolcore）加《湮灭》：安静、冷清、空旷，生长物“美而不脏”。
- **第二、三关正式采用彩色版**（“比较梦幻”）。`*_Muted` 素色版只作为备选保留。
- 第三关彩色版的配色参考《湮灭》里的地衣墙：灰青、芥末黄、铁锈红、灰粉、石板蓝，点缀深红和奶油白，**不用荧光色**。墙面是一块块地衣斑块，边缘镶一圈小花。
- 白色版（第三关素色版）是一套独立设计，主题是“封存”：盐滩、晶体树、晶格网、盐柱、白色丝线帘。不是彩色版换个颜色。
- 第三关 2 号椅（彩色版）上没有人物：椅子被一整块实体苔藓吞没，由 `build_pool_hall.py` 的 `chair_bloom()` 生成（metaball 做体块，约 2.6k 面，上面只放少量花卡和垂挂苔藓卡）。之前试过的骨架（`tools/build_skeleton_bloom_v2.py`）和石像（`tools/build_statue_bloom.py`）都已弃用，脚本和输出保留。白色版仍用 OpenGameArt 的 CC0 骨架（`third_party/skeleton_a/CREDITS.md`）。
- 第三关墙面地衣和苔藓用 Poly Haven 的 CC0 照片纹理（Mossy Rock、Lichen Rock，见 `third_party/polyhaven/CREDITS.md`），在 `make_03_textures.py` 里调色并生成法线贴图。
- **Quest 2 预算**：每个场景控制在约 10 万面以内。大面积靠低面数鼓包加贴图、Alpha 卡片（花、苔藓帘）来填充，少用细碎几何。

## 场景和输出（`output/`）
| 文件夹 | 内容 | 面数 |
|---|---|---|
| `01_Pool_Normal` | 第一关。已完成细节轮：扶梯、溢水沟、深度标识、出发台、墙面设施、磨损贴花，以及 ambientCG 的 CC0 PBR 材质；道具（椅子、柜子、门、浮板、游泳圈、毛巾等）也有塑料/涂漆钢板/织物材质 | 约 2.45 万 |
| `02_Pool_Empty` | 第二关（彩色版），已用第一关的 PBR 材质和细节重建 | 约 6.1 万 |
| `03_Pool_Inverted` | 第三关（彩色版）：倒悬泳池（水面半透明）、地衣斑块、花海、苔藓帘、被苔藓吞没的 2 号椅 | 约 10.4 万（2 号椅被苔藓吞没，照片地衣） |
| `02_Pool_Empty_Muted` / `03_Pool_Inverted_Muted` | 素色版和白色版，仅作备选 | |
| `04_Corridor` | 员工通道四个版本：`Corridor_00_Intro`（游戏开场：培训录像电视和打卡钟）、`01_Clean`、`02_Damp`、`03_Overgrown`，已用 PBR 材质重建 | 约 0.2–1.0 万 |
| `05_Ending_Outside` | `Ending_Closed` 和 `Ending_Bloom`：黎明时拆除后的空地 | 约 0.9 / 3.7 万 |
| `_palette_preview` | 生长物配色对比图 | |

每个场景文件夹里有 `.fbx`（Unity 主文件，贴图已内嵌）、`.glb`（备用）、`.blend`（可编辑源文件）、`manifest*.json`、预览图，以及 **`导入说明.md`**，写明了在 Unity 里每个物件该怎么设置。
其他文件夹（`pool_room_*`、`seven_rooms*`、`sketch_*`、`concept_art`、`Skeleton_Bloom_v1` 等）是更早的原型或其他工作，不属于上面的流程。

**游戏流程**：开场走廊 → 第一关 → 走廊 01 → 第二关 → 走廊 02 → 第三关 → 走廊 03 → 结局。

## 如何重新生成（需要 Blender 5.2；贴图脚本需要 Python、Pillow、numpy）
所有模型都由脚本程序化生成，**改模型就改脚本，然后重新运行**，不要手动修改导出文件。
```
python tools/make_01_textures.py      # 共用和第一关贴图（之后依次运行 02 / 03 / 04 / 05）
python tools/make_pbr_detail.py       # 道具用的灰度细节贴图（塑料、涂漆钢板、织物），来自 third_party/ambientcg
python tools/make_skies.py            # 三关的天空和窗外剪影
blender -b --factory-startup --disable-autoexec --python tools/build_pool_hall.py -- normal|empty|inverted [muted]
blender -b --factory-startup --disable-autoexec --python tools/build_pool_hall.py -- corridor intro|normal|empty|inverted
blender -b --factory-startup --disable-autoexec --python tools/build_pool_hall.py -- ending closed|bloom
blender -b --factory-startup --disable-autoexec --python tools/build_pool_hall.py -- swatch   # 配色对比图
```
- `tools/build_pool_hall.py` 是唯一的建筑脚本，三关共用同一套建筑，用参数切换关卡。走廊（`tools/corridor.py`）和结局（`tools/ending.py`）由它通过 `exec()` 运行，共享它的材质和工具函数。
- 生长物颜色由 `GROWTH` 调色板控制，以顶点色加自发光尖端实现。
- 填充工具：`mound_into`（鼓包）、`flowers_into`（交叉卡片花丛）、`card_into`（悬挂卡片）、`lichen_patch_into`（地衣斑块）、`crystal_*`、`net_into`、`skeleton_figure`。
- `tools/texlib.py` 放共用的贴图函数（天空、可平铺噪声）。

## 约定
- Blender 中 Z 轴向上，单位是米。室内范围 X[-7,7]、Y[0,24]、Z[0,6]；泳池 X[-3,4]、Y[4,20]，深 1.3 米，水面高度 -0.15。
- 每个物件都带自定义属性 `tmuc_role`（例如 `grab_kickboard`、`trigger_return_zone`、`xr_socket_kickboard`、`growth_cards`、`teleport_area`），会随 FBX 导出。Unity 那边的自动配置脚本应该读取这个属性。
- **不同关卡的材质和贴图名称必须不同**（例如加 `_L2`、`_L3`、`L3M` 后缀），否则 Unity 会把同名材质合并。只有完全相同的材质才共用一个名字。
- 外部下载：下载前先向用户列出资源名称、来源和文件大小，等确认后再下载；下载的文件放在 `third_party/<来源>/`，并写 `CREDITS.md`。下载来的 `.blend` 文件只用 `bpy.data.libraries.load` 读取数据，并始终用 `--disable-autoexec` 运行 Blender。
- 用户的电脑上用 PowerShell 或 Git Bash。

## Unity 项目（2026-11-01 已搭好第一关）
- 位置：`D:\Code_Project\D20261029_Unity599_Final\My project (1)`，Unity 6000.3.11f1、URP 17.3、XRI 3.7.0、OpenXR 1.19.0（原 manifest 备份为 `manifest.json.bak_before_tmuc`）。资源在 `Assets/TMUC/`，说明见 `Assets/TMUC/README_TMUC.md`。`unity/` 是这些脚本的副本。
- 场景 `Assets/TMUC/Scenes/PoolHall_L1.unity` 由 `TMUC.SceneBuilder.Build`（编辑器菜单 TMUC）根据 `tmuc_role` 一键生成，批处理命令：`Unity.exe -batchmode -quit -projectPath "<项目>" -executeMethod TMUC.SceneBuilder.BuildAll -logFile <log>`（运行前要关闭 Unity）。
- **FBX 进 Unity 是躺倒的**：构建脚本把根物体绕 X 轴转 -90°。转完后 Unity 坐标 = Blender 的 (-x, z, -y)。
- 材质表由 `python tools/export_unity_materials.py <Assets/TMUC/Editor/TMUC_Materials.json>` 导出；占位音效由 `python tools/make_unity_audio.py <Assets/TMUC/Audio>` 生成。
- 尚未在头显里测试：抓取、浮力、门的开启方向、时钟指针转向。

## 当前任务：作业 2「Environment」（交约 2 分钟的视频）
要求：建 Unity 项目；场景里要有背景景物、环境几何、基础几何、可交互物件；平行光和点光源；至少两个让物体移动的脚本；空间音效；至少一个课上没讲的特性；视频里要说明外部资源和 AI 的使用。
- 计划**只用第一关**交这次作业。
- 已有：几何体、天空、窗外剪影、PBR 材质。
- 还要做（之前讨论过的方案，用户说“先问问”，还没开始）：
  - 水面着色器和一张生成的法线贴图；
  - 在 FBX 里加入简化的碰撞盒；
  - FloatBob（漂浮）、时钟指针、指示灯呼吸、水花这几个脚本；
  - 一个读取 `tmuc_role`、一键配置组件、灯光和音源的编辑器脚本；
  - 尘埃粒子；
  - 搭配音效素材（下载前要征得用户同意）。
- 视频建议结构：概念 → 制作流程（Python 程序化生成 → FBX → Unity）→ 在场景里走一圈并依次说明各类几何体 → 灯光、脚本、音效 → 额外特性 → 外部资源（Claude、ambientCG、OpenGameArt、音效来源）。

## 待确认或待做
- 在 Unity 里检查 FBX 的坐标轴方向和 1:1 尺度。如果模型躺倒了，改用 GLB（需要装 glTFast）。
- 在 Quest 2 上实测帧率，尤其是第三关。
- 2026-11-01：第二关、第三关和四条走廊都已用当前脚本重建，带有第一关的 PBR 材质和细节。结局场景（`05_Ending_Outside`）还是 10-30 的旧版本。
