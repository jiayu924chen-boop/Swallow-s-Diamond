# Diamond 开发约定

本项目使用 Unity 2022.3.62f2、uGUI。先读 `README_UNITY.md` 与 `DEVELOPMENT_HANDOFF.md`，以当前代码和资源为准。

## 职责与依赖

- 玩法规则放 `Assets/Scripts/Gameplay/Domain`，不引用 Unity、UI、场景、音频或存档 API。
- JSON/关卡加载与状态转换放 `Gameplay/Data`；输入与流程由 `CarpetGridGame` 协调。
- 视图放 `Gameplay/Presentation`。现有 partial 按职责维护，不把新规则塞进视图或创建另一个巨型控制器。
- Menu、Intro、Ending、Flow、Audio、Guide 使用对应目录。Editor API 与批处理检查放 Editor 目录。
- 每个可挂载的 MonoBehaviour / ScriptableObject 使用独立同名文件。保留现有入口类名、脚本 GUID 和动画事件函数契约。

## 资源与美术协作

- 固定布局、图片、动效优先编辑 Prefab、Sprite、AnimationClip、Animator 和配置资产；不要新增运行时逐像素绘图或固定时间的正弦动画来替代可编辑资产。
- 移动到运行时计算出的棋盘坐标仍由代码处理，时间和缓动通过 `BoardVisualConfig` 配置。
- 绑定优先使用序列化引用。节点改名、调整层级时仍应保持引用；名称查找仅作旧资源兼容。
- 动态加载资源在 `Assets/Resources` 下分类；其他美术在 `Assets/Art`，音频在 `Assets/Audio`，源参考在项目根 `Reference`。
- 移动资源必须连同 `.meta`，保留 GUID；同步 JSON/代码中的 Resources 路径。声音只由 `AudioConfig` 注册，不依赖文件名兜底。
- 原生资源生成工具只补缺失资产。不要为重新生成而删除或覆盖美术已经修改的资源。

## 兼容与验证

- 正式关卡源为 `Assets/Resources/Data/Levels`。保留现有 JSON 字段与 PlayerPrefs key；数据迁移须明确兼容路径。
- 保留五章节、章节内连续关卡、菜单常驻并叠加加载 Main 的流程。
- 修改规则运行 `GameplayRegressionChecks.RunAll`；修改资源运行 `Tools/verify_project.py` 与 Unity 的 `DiamondProjectValidation` 检查。
- 完整流程检查使用 `DiamondPlayModeSmoke.Run`，不可加 `-quit`；正常结束会恢复其触及的存档键。
- 禁止把 Library、Temp、Logs、UserSettings、临时验证文件或自动生成的工程文件提交进版本库。
- 交付时区分静态检查、Unity 编译和实际 Play Mode 验证，不能以其中一项代替另一项。
