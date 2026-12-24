# Swallow's Diamond · Unity 项目

本项目由网页解谜原型迁移而来，使用 **Unity 2022.3.62f2、2D 与 uGUI**。玩法规则、关卡读写和界面表现已分开；常用画面通过 Prefab、Sprite、Animator 和 ScriptableObject 调整。

## 打开与运行

1. 用 Unity Hub 打开本目录，等待包解析与资源导入。
2. 首次准备原生资源时，在编辑器调用 `DiamondProjectValidation.PrepareAndValidate`；批处理方法见下方。已有 Prefab、贴图和动画不会被重新覆盖，缺失资源及空引用会被补齐。
3. 打开 `Assets/Scenes/Intro.unity`，进入 Play。

从 Intro 进入主菜单。开始游戏会播放漫画和视频，继续游戏会从当前关初始局面开始。直接运行 Main 且没有关卡请求时，会返回菜单。

当前共五章，配置在 `Assets/StreamingAssets/Menu/menu_config.json`：

| 章节 | 关卡 |
| --- | --- |
| 一 | 1–3 |
| 二 | 4–6 |
| 三 | 7–9 |
| 四 | 10–12 |
| 五 | 13 |

Main 以 Additive 方式加载，菜单暂时隐藏并留在内存中。主线通关后可前往下一关或返回主页，第 13 关完成后可选关回玩。重开只重置局面，回玩不改变进度。

## OZ 像素主题

- 在 `Assets/Resources/Config/OzTheme.asset` 调整标题、翡翠城背景、按钮、面板、开关、图标、像素缩放和内置字体。源图位于 `Assets/Resources/Art/Sprites/Oz`。界面采用 uGUI 的九宫格拉伸，Sprite 设为 Point，关闭 Mipmap 和压缩。替换按钮时保留四边切片，阴影在底边内。
- 中英文字体位于 `Assets/Art/Fonts`。正文 Trail Body 来自 Noto Sans SC 500，标题 Trail Display 来自 Noto Serif SC 700。两者均为固定字重的 TTF 子集，保留 GB 2312 汉字和现有界面字符。新增生僻字或其他语言时检查字形覆盖，扩充子集时保留原 .meta 和 Include Font Data。随包的 `Assets/StreamingAssets/Noto*-OFL.txt` 包含上游链接、源文件校验值、版权声明及 SIL OFL 1.1 全文。
- `BoardVisualConfig.asset` 单独绑定局内底图和格子，五章色调由 `Assets/StreamingAssets/Art/game_art_config.json` 控制。保留原钻石 Prefab、目标角标及动画。更换全局背景时也检查局内底图引用。
- `FlowPanel` 管理共用控件。主菜单、教程和设置分别在 `CarpetLevelMenu.Journey / Catalog / Settings`。局内控件与聚光提示在 `CarpetGridGame.Journey / Spotlight`。
- 在单个已保存且无未保存修改的场景，选择 **Tools → Swallow Diamond → Validate Campaign**。会执行规则校验、资源检查及 Play Mode，正常结束后恢复原场景和测试触及的偏好。截图及结果在 `Logs/Validation`，不提交版本库。

## 常用修改入口

### Unity 内置关卡编辑与独立试玩

打开菜单 **Tools > Swallow Diamond > 关卡编辑器（独立试玩）**。窗口左侧选择正式关卡，中间左棋盘编辑起始布局，右棋盘立即试玩。无需进入 Play Mode，不依赖网页或本地网页服务。

- 用“添加钻石 / 设置起点 / 设置目标”点选左棋盘；右侧编辑步数、颜色、同组编号、借道颜色。左上角坐标为 `(0,0)`。
- 默认启用“编辑后自动重开试玩”，修改未保存的布局也可立即测试。关闭后可保留右侧进度，对照修改；点击“重开试玩”应用新布局。
- 点击右棋盘的钻石，再用方向键、WASD、方向按钮或拖过相邻格移动。点击重叠钻石循环选择，也可使用右侧“试玩钻石”列表。
- 试玩复用 `LevelStateMapper` 与 `CarpetMoveResolver`。支持真实同组联动、借道、路径撤回、步数消耗和胜利条件；胜利后留在窗口，可继续撤回调试。底部显示阻挡原因和动作日志，“颜色归属调试”显示格子的 `owner / firstOwner`，右侧显示最近移动记录。
- “撤销试玩动作 / 重做试玩动作”恢复整个联动动作的状态，区别于沿路径退回一步。编辑布局使用 Unity 自带 Undo/Redo（Ctrl+Z / Ctrl+Y）；编辑撤销后会重新开始试玩。
- “保存至游戏目录”写入 `Assets/Resources/Data/Levels/level-NNN.json`，覆盖已有文件会确认；“导出 JSON…”可另存兼容文件。只保存左侧起始布局，右侧试玩结果永不写回布局。
- 当前草稿在 `Library/DiamondLevelEditor/draft.json` 自动备份，窗口重开或脚本重载后可恢复；Library 备份不进入版本库。清理 Library 会丢失未保存草稿，重要布局请显式保存。

这是 Editor-only 的规则试玩窗口，呈现简洁的调试棋盘；主游戏的场景、美术动画、音频和教学仍在 Game 视图中验收。工具不会进入主游戏流程、不调用 `CarpetLevelFlow`、不写玩家存档，也不自动修改章节映射。

工具验证入口：`Tools > Swallow Diamond > Validate Independent Level Editor`；批处理方法为 `DiamondLevelEditorChecks.RunAll`。验证包括正式关卡 JSON 回读、真实移动/借道/同组阻挡、胜利后撤回、整组撤销重做、布局与进度隔离，以及已有规则和原生资源检查。

| 要调整什么 | 编辑位置 |
| --- | --- |
| 玩法 HUD、按钮、棋盘显示区域 | `Assets/Resources/Prefabs/Gameplay/GameHud.prefab`，保留 `GameHudView` 的引用 |
| 开场页面、剧情层、过渡层 | `Assets/Resources/Prefabs/Intro/Intro.prefab`，保留 `IntroView` 的引用 |
| 五章菜单、角色、装饰及引导层 | `Assets/Resources/Prefabs/Menu/CarpetLevelMenu.prefab` |
| 钻石层次、方向装饰和数字 | `Assets/Resources/Prefabs/Gameplay/Diamond.prefab` |
| 棋盘贴图、目标角标、高光、移动速度和曲线 | `Assets/Resources/Config/BoardVisualConfig.asset` |
| 按钮按压动画、解锁指针预制体 | `Assets/Resources/Config/UiAnimationConfig.asset` |
| BGM、点击、移动、目标、胜利等声音 | `Assets/Resources/Config/AudioConfig.asset`，直接绑定 AudioClip |
| 关卡布局 | **`Assets/Resources/Data/Levels/level-*.json`** |
| 章节关卡映射、背景及兼容装饰配置 | `Assets/StreamingAssets/Menu/menu_config.json` |
| 各章玩法背景、兼容图片映射 | `Assets/StreamingAssets/Art/game_art_config.json` |
| 开场剧情、视频路径 | `Assets/StreamingAssets/Intro/intro_story_config.json` |

美术 JSON 的非空字段仍可覆盖 `BoardVisualConfig` 的背景、格子等字段；空字段会保留 Unity 配置。修改后若画面未变化，先检查这里的覆盖关系。资源移动请在 Unity 内完成，并保留 `.meta`。

## 目录约定

- `Assets/Scripts/Gameplay/Domain`：无 Unity 对象依赖的棋盘与移动规则。
- `Assets/Scripts/Gameplay/Data`：关卡 JSON、加载存储和运行状态转换。
- `Assets/Scripts/Gameplay/Presentation`：HUD、棋盘、钻石及动画输入组件；`Authoring` 保留旧编辑命令。
- `Assets/Scripts/{Flow,Menu,Intro,Ending,Guide,Audio}`：场景流程及对应功能。
- `Assets/Art/Animation/{Gameplay,Menu,UI}`：Unity 动画与控制器；`Assets/Art/Sprites/Gameplay/Generated`：初次烘焙的棋盘图集、角标及高光。
- `Assets/Resources/Art/Sprites`：目前仍由 JSON 路径加载的 Gameplay、Intro、Menu 图片；`Assets/Art/Sprites`：由资源直接引用的图片、变体和源帧。
- `Assets/Audio/{Music,Sfx}`：音乐与音效原文件；通过 AudioConfig 引用。
- `Assets/Settings/Dialogue`：对话资产；`Assets/Settings/Legacy`：保留的旧配置。
- `Assets/Editor`、`Tools`：烘焙、验证及维护工具。

关卡只维护 `Resources/Data/Levels` 一份。旧 `Assets/levels`、`StreamingAssets/Levels` 读取分支仅用于兼容，不要重新建立第二份关卡目录。

## 验证

在项目根目录运行以下步骤，分别检查静态引用、资源准备和运行流程。

2026-10-19 本轮已通过 Unity 编译、75 条玩法/关卡断言、资源引用检查与 Play Mode 流程检查；原有 814 个 GUID 和 13 份关卡文件内容保持。本轮还修复了章节 Animator 无条件跳转完成动画的问题，并验证重复烘焙不会改写已有原生资源。完整结果与保留边界见交接文档。

```powershell
python Tools/verify_project.py

$unityEditor = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Unity.exe'
& $unityEditor -batchmode -nographics -quit -projectPath $PWD.Path -executeMethod DiamondProjectValidation.PrepareAndValidate -logFile Logs/prepare-validation.log

# Play Mode 检查由脚本控制退出；不要添加 -quit 或 -nographics。
& $unityEditor -batchmode -projectPath $PWD.Path -executeMethod DiamondPlayModeSmoke.Run -logFile Logs/play-smoke.log
```

规则和关卡数据也可单独运行 `GameplayRegressionChecks.RunAll`，或菜单 `Tools > Swallow Diamond > Validate Gameplay Rules and Level Data`。Play Mode 检查会快照并恢复它触及的 PlayerPrefs，结果写入 `Logs/Validation/play-smoke.json`；应让其正常结束，以完成存档恢复。

仍保留部分运行时布局和旧帧动画兼容代码；棋盘格与棋子按关卡数据动态创建。当前并非所有表现都已转为独立 Prefab。更多接口、兼容契约与限制见 [DEVELOPMENT_HANDOFF.md](DEVELOPMENT_HANDOFF.md)。
