# Swallow's Diamond · Unity 项目

本项目由网页解谜原型迁移而来，使用 **Unity 2022.3.62f2、2D 与 uGUI**。玩法规则、关卡读写和界面表现已分开；常用画面通过 Prefab、Sprite、Animator 和 ScriptableObject 调整。

## 打开与运行

1. 用 Unity Hub 打开本目录，等待包解析与资源导入。
2. 首次准备原生资源时，在编辑器调用 `DiamondProjectValidation.PrepareAndValidate`；批处理方法见下方。已有 Prefab、贴图和动画不会被重新覆盖，缺失资源及空引用会被补齐。
3. 打开 `Assets/Scenes/Intro.unity`，进入 Play。

从 Intro 进入章节菜单，再进入关卡。直接运行 Main 且没有关卡请求时，会返回菜单。

当前共五章，配置在 `Assets/StreamingAssets/Menu/menu_config.json`：

| 章节 | 关卡 |
| --- | --- |
| 一 | 1–3 |
| 二 | 4–6 |
| 三 | 7–9 |
| 四 | 10–12 |
| 五 | 13 |

Main 以 Additive 方式加载，菜单暂时隐藏并留在内存中。章内胜利后继续下一关；章末返回菜单。第四章后有雕像和对话解锁流程，第五章后有燕子演出并进入 `ENDING`。玩法界面“重开”只重置当前关；菜单“重置游戏”和结尾重置才会清除章节进度。

## 常用修改入口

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
