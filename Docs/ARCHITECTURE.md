# 面试对决：架构与发布缺口

## 当前目标

这个项目不是一次性演示，而是准备上架 Steam 的桌面策略游戏。架构优先级依次是：

1. 一局游戏的结果可复现，内容错误不会悄悄进入规则层。
2. 玩家进度和设置升级、断电或单文件损坏后仍能恢复。
3. 新关卡、题目、角色、音频和语言可以增量加入，不必反复修改主流程。
4. UI 可以继续拆分，但在拆分前先固定边界，避免一次大改引入视觉和流程回归。

## 岗位题库与简历分工

每个岗位在 `Assets/InterviewContent/drills.json` 中有一个独立数组，键名必须和 `JobCatalog` 的岗位名一致。每组至少三道题。主问题和实务追问在全库分别去重。新增岗位时同步更新目录和校验脚本中的岗位总数。

每题填写情境 `Situation`、合适方案 `Action`、备选方案 `Alternative`、追问 `Probe`、核查方法 `Check` 和容易混淆的判断依据 `Proxy`。需要额外情报时成对填写 `Twist` 和 `Reserve`。改完运行 `Tools/verify_project.ps1`。构建时还会检查每局三题是否都来自当前岗位，并逐个检查回答分支是否出现重复选项。

`JobDrill.Insert` 只接收目标岗位的题目，按本局种子无放回抽三题。其余五轮保留两段经历。扩展简历在 `ResumeCases.AddBackground` 中追问本人工作，在 `ResumeCases.Credit` 中核实协作项目的署名权限。两处都要保持问题、简历原件和可得分回答一致。

## 依赖方向

```text
Assets/Editor（构建设置、场景、构建前内容校验）
        |
        v
Assets/Scripts/UI（页面、交互、演出、运行时会话）
        |
        +-------------------+
        v                   v
InterviewSimulator.Core   InterviewSimulator.Persistence
（纯 C# 规则与模型）       （文件、旧设置迁移、备份）
        ^                   |
        +-------------------+
```

- `InterviewSimulator.Core.asmdef` 设置 `noEngineReferences: true`。规则、结局、战役、档案规则和内容校验不能调用 Unity API，因此能用普通 C# 进程快速测试。
- `InterviewSimulator.Persistence.asmdef` 只引用 `InterviewSimulator.Core`。它可以使用 Unity 的 `JsonUtility`、`Application.persistentDataPath`、`PlayerPrefs`，但不引用任何 UI 类型。
- UI 负责把 `PlayerSettingsData` 映射到运行时 `UiSettings`，并把当前关卡、结局和录用值交给档案规则。规则层不知道按钮、动画或场景。
- `Tools/test_core.ps1` 直接编译纯 C# 文件，不启动 Unity；`Tools/verify_project.ps1` 检查程序集边界和资产；Unity 的 Windows 构建还会再次执行真实 JSON 反序列化后的内容校验。

## 模块职责

### Core

- `Models.cs`：简历、问题、结局、回合结果和快照。
- `GameRules.cs`、`InterviewGameCore.cs`、`EndingEvaluator.cs`：单局规则、数值、事件、证据、临场牌、公开交锋目标和结局。每轮目标只在 Core 中生成与结算；UI 只展示当前目标、暂缓按钮和结算回执，不自行推断成败。
- `CampaignRules.cs`：144 关定义、难度浮动、抽题和威胁规则。
- `ContentValidator.cs`：检查简历/问题结构、枚举绑定、目标落点、重复标识和文本完整性。
- `PlayerProfile.cs`：档案数据、版本号、严格校验、结局/战役记录、重置、旧格式数据净化。

### Persistence

- `PlayerProfileStore.cs`：当前唯一的新存档入口。写入 `[Application.persistentDataPath]/player-profile.json`。
- `LegacyProfileReader.cs`：只负责读取和清理旧 `InterviewSimulator.*` PlayerPrefs 键，不参与正常游戏记录。
- 新档案使用 `SchemaVersion = 2`。读到 v1 档案时会通过核心迁移规则补齐默认分辨率并自动升级写回；读到未来版本、越界数值、重复结局、缺失设置、非法分辨率或错误关卡表时会拒绝该文件，而不是把它继续写坏。
- 保存顺序是：校验内存对象 -> 序列化后再次反序列化校验 -> 写 `.tmp` 并刷新到磁盘 -> 替换主文件。健康的主文件会保留为 `.bak`。
- 如果在替换前崩溃，旧主文件和备份仍可读取；如果主文件损坏，会先从 `.bak` 恢复，同时把损坏内容留到 `.corrupt` 供排查。
- 首次启动新版本时，旧 PlayerPrefs 进度和设置会被迁移到档案；只有新档案成功写入后才会清理旧键。
- “重置档案”只在二次确认后执行，只清除长期进度，保留音量、画面、分辨率与动画设置。

## 主要数据流

### 启动

1. `InterviewApp.Initialize()` 先创建 `PlayerProfileStore`。
2. 依次尝试主档案、备份档案、旧 PlayerPrefs、默认档案。
3. UI 把档案中的设置复制到 `UiSettings`，再应用帧率、垂直同步、全屏和音量。
4. 标题页只读取档案内已经校验过的统计，不直接访问持久化介质。

### 设置保存

1. `InterviewApp.Settings.cs` 负责设置面板、重置确认与显示策略，只修改运行时 `UiSettings`。
2. 窗口模式使用 `Screen.SetResolution` 应用四档分辨率预设（1280×720、1280×800、1440×900、1920×1080）；全屏使用 `FullScreenWindow` 对齐桌面尺寸。
3. `InterviewApp.Profile.cs` 将它复制成 `PlayerSettingsData`。
4. `PlayerProfileStore.Save()` 校验并做带备份的原子替换。

### 一局结束

1. `InterviewGameCore` 产生结局和录用值。
2. UI 传入结局 ID、录用值、战役关卡 ID 和是否通关。
3. `PlayerProfileRules.RecordEnding()` 负责去重、取最大值和推进战役进度。
4. Store 写入新档案。核心规则不会自己碰文件或 PlayerPrefs。

### 内容进入游戏

1. `ResumeLibrary` 从 `InterviewContent/resumes.json` 反序列化。
2. `ContentValidator.ValidateProductionContent()` 要求 5 份简历、每份 12 题，并核对字段、枚举、目标落点、重复 ID/Topic 和资源名格式。
3. 校验失败时抛出包含字段路径的完整错误，不把半坏数据交给规则层。
4. Windows 构建开始前，`ProjectBuilder.ValidateRuntimeContent()` 会真实执行这一条加载路径。

## 扩展约定

### 新题目或简历

1. 保持 `Honest / Polish / Stretch` 三个槽位和对应的 `AnswerKind`，不要只交换 JSON 里的对象位置。
2. `Target` 只能是空字符串或 `edu / exp1 / exp2 / skill`，非空时对应纸面经历必须存在。
3. 同一份简历内 `Id`、Original 条目 `Id` 和题目 `Topic` 不可重复。
4. 展示用简历只写做过、会做和已完成的事实，不写“不会/没做过”一类自我否定说明。
5. 运行 `Tools/test_core.ps1`、`Tools/verify_project.ps1`，再做 Unity 构建；构建本身也会校验真实加载结果。

### 新角色或视觉资源

1. Seedream 出图登记到 `Tools/seedream-assets.json`，文件放在 `Assets/Resources/Art/Seedream`。
2. 简历的 `CandidatePortrait`、`InterviewerPortrait` 只保存纯资源名，不写路径或扩展名。
3. 人物设定先写进 `Docs/面试官角色设定.md`，再制作正面、坐姿、桌面遮挡关系和表情状态。
4. 新资源加入后核对 1440×900 舞台、手牌区和左侧档案区，避免只在单一分辨率下成立。

### 新音频

1. 文件放 `Assets/Resources/Audio`，来源、许可证、原始 URL 和哈希写入对应清单。
2. 当前音乐为 OpenGameArt 上明确标注 CC0 1.0 的曲目，界面音效为 Kenney CC0 资源；准确表述是 CC0 1.0 公共领域贡献，可商用、修改和再分发。
3. 新音频不要覆盖已有资源名，除非同时复核所有调用点、音量设置和许可证记录。

### 新的一轮目标

1. 目标定义放在 `GameRules.GetInterviewAgenda()`，生成优先级放在 `GetRoundAgenda()`；UI 不复制条件或数值。
2. 目标必须能由至少两种现有行为兑现，并在 `InterviewGameCore` 结算完主回答、追问、临场牌、牌势和事件后再统一判定。
3. 失守代价、暂缓代价、成功/失败/暂缓回执都要有纯 C# 用例，并验证结果派面试官的固定议题不会吞掉对玩家上一轮打法的轮换响应。
4. 同时覆盖提问页、追问页与结算页；目标条加高时重新检查问题、事件和护盘按钮是否发生遮挡。

## 这次已经补上的基础

- 进度和设置从散落的 PlayerPrefs 访问收拢为版本化档案。
- 增加 `.tmp`、`.bak`、损坏副本和恢复流程。
- 旧存档自动迁移，不要求玩家重打。
- 设置界面、重置确认和显示映射从 `InterviewApp.cs` 拆到 `InterviewApp.Settings.cs`。
- 增加四档分辨率预设与全屏/窗口切换，窗口与全屏布局已实机核对。
- “重置档案”加入二次确认，明确清除范围并保留设置。
- 档案规则、迁移净化和内容校验进入纯 C# 回归。
- Core 无 Unity 依赖、Persistence 只依赖 Core，变成可由 asmdef 和验证脚本检查的约束。
- Unity 构建前会验证真实反序列化后的游戏内容。

## 仍然缺少的能力

以下不是本轮“架构整理”能替代的产品工作，按上架风险排序。

### P0：决定能否稳定上架

- **Steamworks 尚未接入**：没有 Steam 初始化、Overlay、成就、云存档或 Steam Deck 路径。云存档需要冲突合并策略，不能只是把本地 JSON 丢进云目录。
- **局中断点没有保存**：当前只保存长期进度，中途退出只能重开本关。要做断点续玩，需要持久化完整局状态、随机种子、手牌/弃牌/牌势、事件和当前阶段，不能只存一个题号。
- **没有 Unity 层自动化测试**：纯 C# 规则覆盖很强，但 `JsonUtility` 文件替换、备份恢复、迁移清理和真实 UGUI 流程仍需 PlayMode/构建后测试。
- **显示设备覆盖仍不完整**：已有四档分辨率预设与全屏/窗口切换，但还缺超宽屏、最小窗口尺寸和 DPI 策略，也没有覆盖常见桌面以外的显示设备。
- **没有崩溃与质量诊断**：需要本地错误日志、启动诊断摘要和明确的隐私策略。任何远程遥测都必须先征得玩家同意。

### P1：上架体验与可访问性

- 手柄/键盘完整导航、按键重绑定和 Steam Deck 的 1280×800 专项布局。
- 文字大小、高对比、色弱辅助、减少动态效果、字幕/语速等辅助选项。现在已有动画强度和速度，但还不算完整辅助功能。
- 新手引导与规则手册。当前大量规则靠界面文案和结算回执解释，首次玩家仍可能不知道“护盘、兑现、牌势、熟练”之间的关系。
- 简体中文之外的本地化框架。当前中文硬编码在 C# UI 拼接中，后续应把界面文本、简历和结局拆为可切换数据表，避免复制整套 UI 代码。
- 更完整的设置：语言、音频设备/总音量、键位重绑定和设置分组导航；分辨率与窗口模式已覆盖四档桌面预设。

### P1：内容与数值验证

- 16 小时是内容量和静态估算目标，还没有真人首次通关、流失点、重试率和耐力测试。需要在不泄露正确答案的前提下记录匿名、玩家自愿开启的关卡时长和失败分布。
- 144 关复用 60 道主问题和五类角色，长期重复感是最大内容风险。应优先加入题目变体、角色专属追问、章节新规则和周期性事件池，而不是单纯继续拉高数值。
- `resumes.json` 用 JSON 整数保存 C# 枚举。当前校验器能发现错误绑定，但格式仍脆弱；建议下一版数据协议改用稳定字符串 ID，并提供 schema 升级器。
- 资源引用当前在真实运行时检查纯资源名，完整性还依赖 PowerShell 校验。后续可增加统一 `GameContentCatalog`，在启动时一次性验证图片、音频和题目引用。

### P2：代码可维护性

- `InterviewApp.cs` 仍包含页面、输入、动效编排和流程，约 6000 行；设置界面与显示映射已拆到 `InterviewApp.Settings.cs`（约 560 行）。下一步按低风险顺序拆：
  1. 一局会话状态和操作入口；
  2. 出牌、面试官和结算演出；
  3. 标题/战役/面试/结果页面路由。
- `UiFactory.cs` 仍混合基础控件、动画、音频和设置状态。先把跨页面状态移出，再拆基础控件库与演出组件。
- 增加 Unity Test Framework 的程序集、临时目录文件测试和几份固定的“旧版本/损坏/未来版本”存档样本。
- 增加发布流水线：版本号、变更记录、可重复的干净构建、安装包、Steam Depot、截图/预告片/商店页面素材和许可证再分发包。

## 推荐迭代顺序

1. 先补“局中断点数据模型、Unity 层存档测试”，再完善超宽屏、最小窗口和 DPI 策略，并用多分辨率截图回归验证。
2. 再接 Steamworks：成就清单、云存档冲突策略、Overlay 与 Steam Deck 输入验收。
3. 同时做一次真人试玩，收集每关耗时、失败和退出位置，再决定扩充内容还是调整数值。
4. 最后再做 `InterviewApp` 的大规模拆类。每一步都保持现有截图回归与构建验证，避免为了代码形状牺牲已经完成的美术和交互。
