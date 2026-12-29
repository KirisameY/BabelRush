# .agent — 协同工作入口

这个目录是**给 AI 协作者看的项目说明书**，不是游戏的一部分。排版和取舍按「让下一个接手的 agent 快速建立准确心智模型、少走弯路」来组织。

> 路线图与待办进度统一维护在根目录 [WorkPlan.md](../WorkPlan.md)，本目录不重复维护开发计划。

---

## 30 秒速览

**BabelRushRecast** 是卡牌 roguelike《BabelRush》的重制版（Godot 4.7.2 + .NET 10 + C# 14）。当前已完成核心纵向切片与完整启动/开局/结算外环：自定义主循环 `BabelRushSceneTree`（含 `LoadingUI` 进度页与 `Contents/core` 内置核心包）、解耦的通用应用状态宿主（`IApp` / `CommonApp` / `IAppState` 及 `MainMenu` / `GameStartSelection` / `GamePlay` / `GamePlaySettlement` 四态）、单局结束请求与帧末 `IGamePlay.Finishing` 事件（含 `PlayerDefeatLogic`）、Mvvm 多态状态分发（`AppStateViewModels` + `AppViewModel`）与 Godot 页面分发（`ScreenViews` 驱动 `MainMenuUI` / `CharacterSelectUI` / `GamePlayUI` / `GamePlaySettlementUI` 并由 `Main` 统一驱动帧更新）、三层对称的局内叠加层框架（`IGamePlayOverlay` / `gamePlay.Overlays` / `GamePlayOverlayViewModels` / `GamePlayOverlayViews`）与战斗结算叠加层（`BattleSettlementOverlayUI` 总览与多态奖励子界面 `CardChoiceRewardUI`，`CardChoiceReward` 直接持有 `ICard` 实例）、内容包按包序扫描（`AttributedTypeScanner`）、代码数据注册接合点（`[CodeDataRegistrar]` / `BuildWithCodeRegistration()`）与 TOML 数据加载、灰盒卡牌与手牌区拖拽打出（`PlayThreshold`）、`CardDirector` 打牌结算、`Battle` 双方阵营管理、`DamageManager` 伤害结算、实体 `PendingAction` 与决策图行为（`ActionGraphBehaviorType`）均已打通并接入意图 UI；Scene 已支持多态 `ISceneObject` 及其 Mvvm / Godot 视图分发框架（`DispatchManager` + `TypeDispatch`），关卡骨架（`ILevel`、`LevelMap`、`IRoomDefinition`、`ILevelDefinition`）、`GameRandoms` 与 `[GamePlayAttachedLogic]` 自动装配也已就位。

### 当前基线

| 项 | 值 |
| --- | --- |
| 分支 | `master` |
| 构建 | `dotnet build .\BabelRushR.sln` 通过（0 错误、10 个既有 `CS8604` 警告）；产出 `BabelRush/.godot/mono/temp/bin/Debug/BabelRushR.dll` |
| SDK 版本 | `.NET 10.0.100`（仓库根 `global.json` 钉住） |
| 测试 | Core **374 / 374**、Mvvm **100 / 100**（均为 xunit.v3 / MTP 可执行文件，直接跑 exe，勿用 `dotnet test`） |

---

## 文档索引

| 文件 | 内容 | 什么时候读 |
| --- | --- | --- |
| [PROJECT.md](PROJECT.md) | 项目定位、技术栈与依赖版本、目录布局、依赖方向、测试与构建产物 | 初次接手或查看技术选型与项目结构 |
| [ARCHITECTURE.md](ARCHITECTURE.md) | 三层架构、Core 各子系统、事件树、Mvvm 多态分发、Godot 绑定与手牌区、数据流、当前未接线边界 | 动代码或设计接口之前 |
| [CONVENTIONS.md](CONVENTIONS.md) | C# 14 语法、可空性与主构造器、命名与少注释原则、生命周期纪律、分层红线、`UPath`、测试写法 | 写新代码或写测试之前 |
| [WORKFLOW.md](WORKFLOW.md) | 通用构建、测试执行、Godot 启动命令、常见故障速查与 Git 约定 | 每次构建与验证前 |
| [MAINTENANCE.md](MAINTENANCE.md) | `.agent/` 文档的职责边界、写作铁律、变更触发与维护自检规范 | 更新本目录下任何文档之前 |
| [DSH-ENV.md](DSH-ENV.md) | **DSH 专属环境排障手册**：并行 MSBuild `-m:1`、Windows 沙箱 ACL、SDK 11 具名管道、`DOTNET_CLI_HOME`、离线还原、链接转义 | **仅限当前环境为 DSH 时阅读** |

> 💡 **DSH 环境分流提示**：如果当前运行环境是 **DSH（DeepSeek Harness）**，请额外阅读 [DSH-ENV.md](DSH-ENV.md)。在普通本机环境，或 Antigravity 等支持自动审批绕过沙箱执行构建命令的环境下，**不需要看** `DSH-ENV.md`，直接按 [WORKFLOW.md](WORKFLOW.md) 操作即可。

---

## 建议阅读顺序

1. 读本文件掌握当前基线与文档索引。
2. 读 [ARCHITECTURE.md](ARCHITECTURE.md) 建立分层模型、数据流与未接线边界的完整认知。
3. 动手前读 [WORKFLOW.md](WORKFLOW.md)（若当前环境为 DSH，补充阅读 [DSH-ENV.md](DSH-ENV.md)）。
4. 写代码前读 [CONVENTIONS.md](CONVENTIONS.md)，保持与既有体系一致。

---

## 维护这些文档

更新本目录必须遵循 [MAINTENANCE.md](MAINTENANCE.md)：只写**当前生效的真相**与**从代码里读不出来的约束/原因**，不记录阶段性流水账或下一步规划；事实改变时就地替换旧描述。
