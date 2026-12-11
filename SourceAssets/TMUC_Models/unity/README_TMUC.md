# TMUC 第一关 Unity 场景（2026-11-01）

## 打开就能看
- 场景：`Assets/TMUC/Scenes/PoolHall_L1.unity`（已加到 Build Settings 第一位）。
- 检查截图：项目根目录 `TMUC_Screenshots/`（由批处理模式渲染）。
- 重新生成整个场景：菜单 **TMUC > Build Level 1 Scene**。每次运行都会重建场景，在场景里手动改的东西会被覆盖，所以要改就改 `Editor/SceneBuilder.cs`，或者另存一份场景再改。
- OpenXR：菜单 **TMUC > Configure OpenXR for Quest** 已经运行过（PC 和 Android 都启用了 OpenXR、Oculus Touch 手柄；Android 上启用了 Meta Quest 功能，并设置为 IL2CPP、ARM64、最低 API 32）。

## 测试方法
- **用 Quest 2 + Link**：打开 Quest Link，然后在 Unity 里点 Play。
- **不用头显**：在场景里启用 `XR Interaction Simulator`（默认是关闭的），点 Play，按屏幕左下角的提示用键盘和鼠标模拟手柄。用 Link 时要把它关掉。
- **打包到头显**：File > Build Profiles 切换到 Android（要等一阵重新导入），然后 Build And Run。

## 自动配置了什么（依据每个物件的 `tmuc_role`）
| 内容 | 实现 |
|---|---|
| 模型方向 | Blender 导出的 FBX 进 Unity 时是躺倒的，构建脚本会把根物体绕 X 轴转 -90°，让它立起来。Unity 坐标 = Blender 的 (-x, z, -y)，和 `manifest.json` 一致 |
| 材质 | `Materials/Level1/` 下 63 个 URP 材质。颜色、粗糙度、自发光、透明度从 `Editor/TMUC_Materials.json` 读取（由 `tools/export_unity_materials.py` 从 Blender 脚本导出）。ambientCG 材质接上了法线贴图 |
| 水面 | `Shaders/TMUC_Water.shader`：两层滚动法线、菲涅尔反射、高光，以及手和物品入水时的涟漪 |
| 碰撞 | 建筑、柜子、椅子用 Mesh Collider；归还区、失物招领箱、出口用触发器（不渲染）；岸边用 Teleportation Area |
| 可抓取物 | 浮板、游泳圈、浮球、泳镜：Rigidbody + 凸包碰撞体 + XR Grab Interactable。漂浮物加了 `WaterBuoyancy` |
| 任务逻辑 | `ShiftTasks`：浮板放进柜子槽位、游泳圈和浮球放进浮绳归还区静止 0.5 秒，每完成一件亮一盏灯。4 盏全亮后广播响一声，员工门打开。物品掉出世界会回到 `Home_` 标记点 |
| 灯光 | 1 盏暮色平行光（窗户一侧）、6 盏天花板点光源（2 盏投射阴影）、4 盏绿色任务灯（亮起时才打开）、天空盒环境光、已烘焙的反射探针 |
| 音效 | 全部是 3D 空间音效：池水环境声（在泳池中央）、两个广播喇叭的提示音、一盏天花板灯的电流嗡嗡声。音频由 `tools/make_unity_audio.py` 程序生成，不是下载的素材 |
| 其他 | 窗边光线里的尘埃粒子、橡皮鸭漂浮、时钟从 21:50 实时走到 22:00 |

## 和作业 2 要求的对应关系
- 背景景物：天空盒（`T_Sky_L1_Dusk`）、窗外三层剪影。环境几何：墙、天花板、泳池、通风管、设施。基础几何：地面、岸边、池体。可交互：4 件归还物和泳镜。
- 平行光 + 点光源：见上表。
- 移动脚本（多于 2 个）：`FloatBob`（橡皮鸭）、`ClockHands`（时钟指针）、`DoorSwing`（员工门）、`WaterBuoyancy`（物理漂浮）、`DesktopRig`（没有头显时的 WASD 移动）。
- 空间音效：3 种音源，`spatialBlend = 1`，对数衰减。
- 课上没讲的特性（可以任选来讲）：自己写的 HLSL 水面着色器和交互涟漪；读取 FBX 自定义属性、一键搭建场景的编辑器脚本；程序生成的音效。

## 还没验证 / 需要你确认
- **还没在头显里实测过**。批处理只验证了编译通过、场景能生成、截图能渲染。需要在 Play 模式下确认：抓取手感、浮力（物体会不会弹飞）、柜子槽位判定半径（`ShiftTasks.socketRadius = 0.3`）、门的开启方向（如果门往墙里开，把 `DoorSwing.openAngle` 改成 +100）、时钟指针转动方向（如果反了，勾选 `ClockHands.invert`）。
- 浮板槽位只做了距离判定，没有加 XR Socket Interactor 吸附。
- Quest 上要追求帧率时：Window > Rendering > Lighting 烘焙光照贴图（所有灯光都是 Mixed，FBX 已开启 Generate Lightmap UVs）。
- 音频只是占位。想换成真实录音的话，先列出来源，确认后再下载。
