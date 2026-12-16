# 开发交接与维护约定

更新：2026-12-14 · Unity 2022.3.62f2

本文描述当前实现及维护入口。快速启动见 [README_UNITY.md](README_UNITY.md)。保留原玩法和存档兼容是此次拆分的前提；类名中的 `Carpet` 沿用原型命名，画面表现为钻石。

## 1. 运行流程

四个构建场景为 `Assets/Scenes/Intro.unity`、`LevelSelectMenu.unity`、`Main.unity`、`ENDING.unity`。

- Intro 首次启动展示标题和加载条，随后进入主菜单。新游戏经覆盖确认后播放故事，进入第 1 关。继续游戏读取当前主线关卡，已完成的关卡可回玩。
- 菜单配置保留五章映射。Main 叠加加载，主线在结算页选择下一关，返回时恢复常驻菜单。第 13 关结算提供选关或主页。旧版章节演出与 ENDING 场景保留。
- `Journey` 在 persistentDataPath 的 diamond-v1.save 中保存连续进度和引导状态。没有该文件时读取旧版连续章节记录。新游戏重置进度并保留设置。回玩与独立教程不推进主线。
- 主题与维护方式见 [README_UNITY.md](README_UNITY.md)。测试入口为 Tools → Swallow Diamond → Validate Campaign。

场景入口目前仍使用 `RuntimeInitializeOnLoadMethod` 与场景回调兜底创建，不是所有控制器都手工放在 Scene 中。排查重复对象时，先检查入口、持久音频和 EventSystem。

## 2. 代码职责与接口

| 目录 / 文件 | 职责及约束 |
| --- | --- |
| `Assets/Scripts/Gameplay/CarpetGridGame.cs` | 入口、关卡生命周期、移动结果与流程编排，调用规则和数据服务 |
| `Gameplay/CarpetGridGame.Input.cs` | 跟踪发起手势的指针，逐格处理快速划动、松手落点及回拖，失焦或暂停时结束手势 |
| `Gameplay/Domain/BoardState.cs` | 格子、钻石、历史与移动计划数据；不保存 GameObject 或 UI 引用 |
| `Gameplay/Domain/CarpetMoveResolver.cs` | `CanMoveCarpetTo`、`PlanGroupMove`、`ApplyMove`、`IsVictory`；只评估与更新状态，不播放声音或动画 |
| `Gameplay/Data/LevelData.cs` | JSON 数据契约；字段名保持原格式 |
| `Gameplay/Data/LevelRepository.cs` | Resources 关卡加载、旧目录兼容、JSON 解析及旧编辑存储 |
| `Gameplay/Data/LevelStateMapper.cs` | `ApplyTo` 创建干净运行状态；`Capture` 导出关卡定义，保留旧边界裁剪和编号行为 |
| `Gameplay/Presentation/CarpetGridGame.*.cs` | `Art` 资源配置、`BoardView` 棋盘、`DiamondView` 钻石、`Hud` 标题，以及 `UiFactory` / `LegacyLayout` 兼容构建 |
| `Gameplay/Presentation/{GameHudView,CarpetPieceMotion,UiPressScale,...}.cs` | 序列化界面引用、移动插值、Animator 参数驱动及格子输入 |
| `Gameplay/Authoring/CarpetGridGame.Authoring.cs` | 保留旧关卡编辑命令，避免混入玩家输入流程 |
| `Assets/Scripts/Flow` | `CarpetLevelFlow` 提供开始、连续推关、返回与重置接口；`CarpetSceneTransitionRunner` 执行异步场景操作 |
| `Assets/Scripts/Menu` | `CarpetLevelMenu.cs` 编排；`.Progress.cs` 管理进度和解锁；`.View.cs` 绑定菜单；`.LegacyLayout.cs` 保留旧布局构建 |
| `Assets/Scripts/Menu/Presentation` | 章节按钮、动画完成回调及旧装饰帧动画组件 |
| `Assets/Scripts/Intro` | `IntroSceneController` 管理状态、视频和剧情；`.View.cs` 绑定 `IntroView` 或创建兼容 UI |
| `Assets/Scripts/{Ending,Guide,Audio}` | 结尾、对话与跨场景音频；`CarpetBgmPlayer` 保留为兼容调用入口 |

表中 `Gameplay/...` 均相对 `Assets/Scripts`。多个 partial 文件仍属于同一个控制器；物理拆分便于查阅，并不代表已经消除了其内部共享字段。新的玩法规则应放入 Domain，资源读取放入 Data 或表现层，音效与动画由控制器根据移动结果触发。

规则契约：进入空格消耗一步；同色借道、指定 `passColor` 借道免费；异色默认阻挡；撤回恢复原格颜色及 owner / firstOwner，且不能破坏其他钻石的借道历史。同组成员分别尝试移动，阻挡会向依赖其让路的成员传播，其余成员正常移动。胜利要求所有存活钻石步数用尽，并分别占据不同的同色目标格；同色目标可互换，不要求回到各自记录的目标。

## 3. 数据和存档兼容

正式关卡唯一维护目录：**`Assets/Resources/Data/Levels`**，文件名建议 `level-001.json`。加载器从文件名末段数字解析编号。

```json
{
  "rows": 5,
  "cols": 3,
  "carpets": [
    {
      "id": 1, "row": 0, "col": 1,
      "targetRow": 4, "targetCol": 1,
      "length": 4, "color": "#e15d5d",
      "groupId": "", "passColor": ""
    }
  ]
}
```

同时兼容 `{ "level": { ... } }` 包裹格式。坐标为零基；加载时宽高裁剪到 1–99，步数到 0–99，钻石最多 99 个，运行 ID 按列表从 1 重新编号。这是保留的旧行为，JSON `id` 不是跨关卡身份标识。移动历史和输入状态不写回关卡 JSON。

旧读取顺序仍保留：先载入 Resources，再扫描 `Application.dataPath/levels`；该目录不存在时才扫描 `StreamingAssets/Levels`。同编号后载入者覆盖前者。因此不要重新建立这些旧目录，否则会遮盖正式关卡。当前目录迁移不会自动把玩家设置或进度清空。

| PlayerPrefs key / 前缀 | 用途 |
| --- | --- |
| `carpet-grid-unity-levels-v1` | 旧编辑命令写入的关卡银行；当前正常游戏入口仍从打包 JSON 读取 |
| `carpet-menu-progress-0` … `-4` | 每章完成数量 |
| `carpet-menu-chapter-state-0` … `-4` | 章节锁定、开放、完成状态 |
| `carpet-menu-chapter-transition-0` … `-4` | 待播放的章节状态过渡 |
| `carpet-menu-first-chapter-unlocked` | 开场引导后的首章解锁 |
| `carpet-menu-chapter-five-statue-{pending,completed}` | 第五章雕像演出状态 |
| `carpet-menu-swallows-ending-{pending,completed}` | 燕子结尾演出状态 |
| `carpet-setting-{sound,sfx,vibration}` | 设置开关 |
| `swallow-diamond-guild-popup-01` … `-04` | 关内教学弹窗确认状态 |

新增存档字段应先定义默认值和迁移策略，不要改旧 key 或使用 `PlayerPrefs.DeleteAll()`。章节映射改变后，旧完成数量会按新的顺序解释，需要单独制定进度迁移。

## 4. 美术与音频工作流

### 界面和钻石

- 玩法 HUD：`Assets/Resources/Prefabs/Gameplay/GameHud.prefab`，编辑布局、按钮、棋盘容器及图片，保留 `GameHudView` 必填引用。
- 开场：`Assets/Resources/Prefabs/Intro/Intro.prefab`，通过 `IntroView` 引用开始按钮、剧情层、视频和过渡层。开场 JSON 管理剧情与视频；Prefab 管理视觉布局。
- 菜单：`Assets/Resources/Prefabs/Menu/CarpetLevelMenu.prefab`。优先维护 Inspector 中的章节 Button、设置和装饰引用；仍有按节点名查找的兼容分支，改名、换层级后要检查引导、雕像、燕子及按钮动画。
- 钻石：`Assets/Resources/Prefabs/Gameplay/Diamond.prefab`。目前仍按 `10_DiamondNormal`、`20_DiamondSmall`、`30_DirectionGold`、`31_DirectionSilver` 等节点名绑定；调整这些节点时要同步绑定逻辑。
- 教学：`Assets/Resources/Prefabs/Gameplay/Guide/Guild01.prefab` … `Guild04.prefab`；对话在 `Assets/Settings/Dialogue`。

### 视觉和动画配置

`Assets/Resources/Config/BoardVisualConfig.asset` 提供格子图、背景、角标、高光、移动/撤回/落下/胜利时长、选中缩放和移动曲线。加载顺序为该资产 → `StreamingAssets/Art/game_art_config.json` 全局字段 → 章节字段；JSON 的非空图片与有效颜色继续覆盖前面的值，空图片字段不会清空 Unity 引用。希望完全由资产管理某项图片时，先清空对应 JSON 覆盖字段。

章节关卡归属由菜单配置维护。美术配置使用从 1 开始的 `chapterIndex`，在一次 Main 场景中解析一次。修改关卡归属后运行 `Tools/verify_project.py`，它会检查重复关卡、遗漏的章节美术和旧版美术关卡列表的一致性。

运行中的棋盘保留格子、目标角标和钻石节点。第 13 关的 Play Mode 检查覆盖三颗同组钻石连续移动与撤回，并核对 225 个格子及 11 颗钻石的实例保持稳定。菜单角色以 Prefab 的 Animator 为先；兼容配置 `triggerSequences` 中每项 `image` 对应一张图，`ticks` 乘以 `triggerFrameSeconds` 即该图的停留时间。

`Assets/Resources/Config/UiAnimationConfig.asset` 直接引用按钮控制器和解锁指针 Prefab。原生动画分别放在：

| 位置 | 修改内容 |
| --- | --- |
| `Assets/Art/Animation/UI` | `ButtonNormal.anim`、`ButtonPressed.anim`、`ButtonPress.controller`；`UnlockArrowPulse.anim`、`UnlockArrow.controller` |
| `Assets/Resources/Prefabs/UI/UnlockArrowPointer.prefab` | 解锁指针层级及显示；代码只追踪目标，循环位移由 AnimationClip 控制 |
| `Assets/Art/Animation/Gameplay` | 钻石 `down.anim`、保留原名的 `traget.anim`、`VisualRoot.controller` |
| `Assets/Art/Animation/Menu` | 云、鸟、角色、章节按钮、引导、雕像和燕子动画 |
| `Assets/Art/Sprites/Gameplay/Generated` | `BoardMarbleTiles.png`、`TargetCorners.png`、`DiamondHighlight.png`，作为普通美术资产替换 |

Animator 的 `Pressed`、`down`、`target` 等参数/状态和动画完成回调属于代码契约；改名应同步脚本。调整钻石动画长度时，也检查 `BoardVisualConfig` 中的 down / target 时长，避免路径显示或推关早于演出结束。

初次生成命令为 `Swallow Diamond > Presentation > Bake Missing Native Assets` 和 `Tools > Swallow Diamond > Bake Missing Intro View`。它们补建缺失资产并填充空引用，保留已有资源供美术持续编辑；修复一个已有但缺少绑定的 Prefab，需要直接补齐 Inspector 引用。

### 资源分类和声音

- `Assets/Resources/Art/Sprites/{Gameplay,Intro,Menu}` 保留必须由 JSON 字符串加载的图片；路径相对 Resources、不含扩展名参与实际加载。
- `Assets/Art/Sprites` 放直接引用的菜单/玩法图片、变体与源帧；`Assets/Art/TextStyles` 放字体材质与 Shader。
- `Assets/Audio/Music` 放 BGM，`Assets/Audio/Sfx` 放交互音效。
- 唯一运行音频注册表为 `Assets/Resources/Config/AudioConfig.asset`。保留 soundType：`bgm`、`start`、`UI`、`move`、`target`、`win`、`chapter`，直接拖入 AudioClip；没有按音频文件名加载的备用分支。
- `Assets/Settings/Legacy/AudioConfigLegacy.asset` 为旧配置保留件，正常流程不读取它。

通过 Unity 移动资源，连同 `.meta` 提交。JSON 字符串不会随资源移动自动更新，移动这类图片后必须同步 JSON 并运行验证。

## 5. 验证步骤

以下为验证入口和预期检查范围，实际是否通过以执行日志为准。

2026-10-19 本轮实际结果：

- Unity 2022.3.62f2 编译、原生贴图/Prefab/Animator 检查通过；玩法与关卡校验通过 75 条断言。
- 静态检查为 0 错误、0 警告；814 个原有 GUID 保留，13 份关卡内容逐字节一致。
- Play Mode 已验证：开场开始按钮 → 初始引导 → 第一章真实按钮 → 第 1 关移动胜利 → 第 2 关移动和重开 → 返回菜单 → 继续第 2 关 → 返回菜单 → ENDING；正常退出时恢复了测试涉及的进度键。
- 修复章节 Animator 的 AnyState → UnlockToFinish 缺少 Finish 触发条件的问题；补查解锁状态稳定停在 Unlock，图像填充完整。按钮按压和指针 AnimationClip 的属性绑定也已采样验证。
- 重复运行烘焙后，两个界面 Prefab、棋盘图集及两个 UI AnimationClip 的哈希保持一致。
- 已查看开场、菜单和棋盘运行截图。视频完整播放、五章全演出、不同分辨率与独立平台构建仍需对应内容验收。

1. 在工程根目录执行 `python Tools/verify_project.py`。检查资源分类、GUID 与引用、脚本命名、JSON 资源路径及关卡；可用 `--json Logs/Validation/static.json` 输出报告。迁移期间还可传 `--baseline <基线文件>` 验证原 GUID 和关卡字节。
2. 执行 `DiamondProjectValidation.PrepareAndValidate`。补齐缺失的原生资产，然后检查规则、关卡 JSON、Prefab 绑定、音频和构建场景。它会保存新建资产，运行前保持工程处于可保存状态。
3. 只检查玩法数据时执行 `GameplayRegressionChecks.RunAll`，也可用 `Tools > Swallow Diamond > Validate Gameplay Rules and Level Data`。覆盖移动、撤回、借道依赖、同组阻挡、同色目标、运行状态转换、JSON 包裹兼容及正式关卡解析。
4. 执行 `DiamondPlayModeSmoke.Run`，**不要传 `-quit` 或 `-nographics`**。脚本进入 Play、检查 Intro → 菜单 → 第 1 关胜利 → 第 2 关 → 重开 → 菜单 → ENDING，并在正常结束时恢复它触及的 PlayerPrefs 后自行退出编辑器。
5. 查看 `Logs/Validation/play-smoke.json` 及截图；手动补验剧情逐字、视频失败退出、关内教学、五章全流程、雕像/对话/燕子门控、音量和不同窗口比例。Smoke 的直接跳转不代替这些内容验收。

批处理命令见 README。Play Mode 检查备份仅存在当前 Editor SessionState 中；不要强制终止正在运行的检查，异常退出后应先确认存档状态。准备检查可用 `-quit`，Play Mode 检查必须让脚本完成退出。

若命令行启动在编译前报 UPM `path ... undefined`，先检查该启动进程是否继承完整 Windows 环境，特别是 `ALLUSERSPROFILE=C:\ProgramData`、`LOCALAPPDATA`、`USERPROFILE`。可仅补齐子进程环境后重试，无需删除 Library 或改动其他 Unity 工程。

## 6. 当前边界与下一步

2026-10-27 新增 Unity 独立关卡工坊：`Assets/Editor/LevelTools` 中的 `DiamondLevelEditorWindow`（原生 EditorWindow）、`DiamondLevelEditorFiles`（校验与 JSON 文件）、`DiamondLevelEditorSession`（规则沙盒）和 `DiamondLevelEditorChecks`。所有代码只在 Editor 程序集中编译；运行时规则与主流程代码没有改动。

编辑窗口的草稿和测试 BoardState 完全分开。沙盒使用正式 `LevelStateMapper.ApplyTo` 与 `CarpetMoveResolver`，与正式游戏共用 `CarpetMoveResolver.PaintStarts` 处理起点铺色和重叠顺序。整组动作撤销使用完整单步快照（颜色、owner、firstOwner、钻石位置、剩余步数与借道历史）；JSON 导出始终来自草稿。它不加载场景、不调用音频/章节服务、不修改 PlayerPrefs，胜利也不自动推关。编辑布局自动备份在被忽略的 Library 目录，正式保存仍仅维护 Resources/Data/Levels。窗口中的试玩是规则验收，不能代替正式 Game 视图的画面/动画/输入与完整 Play Mode 流程验收。

- 这是渐进拆分。玩法的规则、数据服务已独立；菜单进度仍与 `CarpetLevelMenu` 的静态状态、第五章门控耦合，partial 之间仍共享字段。
- HUD 和 Intro 缺资源/绑定时仍有 runtime 布局兼容分支；`LegacyLayout`、`UiFactory` 和菜单旧帧播放器仍存在。兼容路径不是美术的日常编辑入口，缺失绑定应修复资源，不能把 fallback 当作验收通过。
- 棋盘格、路径和棋子仍按状态动态创建。当前刷新会重建棋盘子对象，未实现池化或差量更新；99×99 只是数据允许上限，不代表该规模已有性能保证。每关最多 99 个钻石。
- 无自定义格子图时使用烘焙的 16×16 变体图集；超过该范围按行列取模平铺，不能保证超大棋盘纹理延续原逐格程序纹理的连续性。需要更大连续纹理时，由美术提供替换图集并更新 BoardVisualConfig。
- 移动位移仍按目标格计算并在脚本中插值，但曲线、时长可在 BoardVisualConfig 调整；菜单部分呼吸、帧切换和 Intro 过渡仍由旧脚本驱动，并未全部改成 AnimationClip。
- 菜单固定五章。增加章节需要同时调整数量、配置、绑定、演出门控和存档迁移；不能只增加 JSON 一项。
- 音乐和音效分别读取 sound 与 sfx 偏好。移动设备通关震动读取 vibration。语言使用 diamond-language。
- 原开场 Logo 素材 RGB 全为黑色，在现有黑背景下不可见；本轮保留了原素材，后续由美术在 Intro Prefab 中调整素材或背景。工程未附带中文字体资产，开场未指定字体时延续系统字体兜底；正式发布应指定项目字体。
- StreamingAssets JSON 当前使用文件系统同步读取；若未来发布到 Android 或 WebGL，需要增加对应的异步读取实现。

扩展时先明确数据契约，再改规则服务，最后接表现。修改借道、同组移动或胜利条件应新增能暴露差异的规则用例；修改 UI/资源则重点检查绑定、动画回调和实际画面。
