# 项目总览

## 这是什么

**BabelRushRecast** —— 卡牌 roguelike《BabelRush》的重制项目（仓库目录名为 `BabelRushRecast`，解决方案与程序集名沿用 `BabelRushR`，两者并存属于正常现状）。

游戏本身的路线图与功能进度维护在根目录 [WorkPlan.md](../WorkPlan.md)，本目录不重复抄写开发计划。

---

## 技术栈

| 层 | 选型 | 备注 |
| --- | --- | --- |
| 引擎 | **Godot 4.7.2**（`Godot.NET.Sdk/4.7.2`） | `mobile` 渲染器，Windows 上走 `d3d12`，窗口 `1280×720`，默认测试语言 `zh_Hans` |
| 运行时 | **.NET 10**（`global.json` 钉住 `10.0.100`） | 逻辑与适配层 `net10.0`；Godot 工程在 Android 目标下回落到 `net9.0` |
| 语言 | **C# 14** | 大量使用 `field`、主构造器、`extension` 成员块、集合表达式、record |
| MVVM | `CommunityToolkit.Mvvm` `8.4.2` | 仅用作 `ObservableObject` 基类，未使用 `[ObservableProperty]` 等源生成器 |
| 数据绑定 | `KirisameY.BindingBridge` | 自研库，负责 VM → Godot 节点的属性/集合/事件绑定 |
| 序列化 | `Tomlyn` `2.10.1` | TOML 配置与多态反序列化 |
| 虚拟文件系统 | `Zio` `0.25.0` | 内容包与子目录/zip 抽象，统一使用 `UPath` |
| 日志 | `ZLogger` `2.6.0` + `Microsoft.Extensions.Logging` `10.0.14` | 控制台结构化日志输出（`Logging.Logger<T>()`） |
| 哈希与注解 | `System.IO.Hashing` `11.0.0`、`JetBrains.Annotations` `2026.2.0` | `XxHash64` 派生随机种子；隐式使用标记 |

### 自研依赖包（`KirisameY.*`）

| 包 | 版本 | 引入项目 | 用途 |
| --- | --- | --- | --- |
| `KirisameY.EventBus` | `0.3.1` | Core | 泛型事件总线，事件基类由使用侧决定 |
| `KirisameY.NotifiableCollections` | `0.2.3` | Core | 可通知列表/集合/字典与只读视图（传递至全层） |
| `KirisameY.CollectionViews` | `0.1.1` | Core | 集合只读视图与转换支撑 |
| `KirisameY.Numeric` | `0.1.5` | Core | 可挂修饰器的数值（`IModifierEditableNumeric`） |
| `KirisameY.Randomizer` | `0.0.1` | Core | `IRandomizer` 与 `XorShiftStarGenerator` |
| `KirisameY.Registration` | `0.1.1` | Core | 注册表（`RegKey` / `IRegistrant` / `RegistryBuilder`） |
| `KirisameY.Relinq` | `0.1.8` | Core | `SelectExist`、`ForEach`、`Join` 等扩展（传递至全层） |
| `KirisameY.BindingBridge` | `0.1.10` | Godot | 属性、集合与事件绑定 |
| `KirisameY.BindingBridge.NotifiableCollections` | `0.0.2` | Godot | `BindingBridge` 的可通知集合解析支持 |

> 这几个库是**外部 NuGet 包**，不在本仓库内；遇到库层限制时通常在 `BabelRushR.Core` 或 `BabelRushR.Mvvm` 包装一层解决。必要时可在作者本机 `D:\Documents\project\Games\KirisameLib` 下查阅源码。

---

## 目录与解决方案结构

```
BabelRushRecast/
├── BabelRushR.sln                  # 5 个项目（两个测试项目归在 Tests 解决方案文件夹下）
├── global.json                     # 钉住 .NET SDK 10.0.100（latestFeature）
├── WorkPlan.md                     # 作者手写的路线图与勾选清单
├── Contents/                       # 游戏内置内容包目录
│   ├── core/                       # 纳入主仓库版控的内置核心包（UI 本地化文本）
│   └── babelrush/                  # 外部内容包目录（pack.toml、data/、local/，主仓库忽略）
├── BabelRushR.Core/                # 【纯逻辑】无引擎依赖，全部可单测（InternalsVisibleTo -> Core.Test）
├── BabelRushR.Mvvm/                # 【适配层】Core -> ViewModel 翻译与多态分发，无引擎依赖
├── BabelRush/                      # 【表现层】Godot 工程（csproj 名为 BabelRushR.csproj）
│   ├── project.godot
│   ├── Main.tscn / Main.cs         # 顶层入口场景，绑定 AppViewModel.CurrentScreen、经 ScreenViews 挂载页面并驱动 Update
│   ├── @assets/                    # Godot 资产目录
│   ├── Assets/                     # 内容包资产与本地化加载器（Pck / I18n / Translation / Redirect）
│   ├── Binding/                    # 全局 DataBinding.Binder、Container 目标解析器与集合转换绑定扩展
│   ├── Bootstrap/                  # 自定义主循环 BabelRushSceneTree 与内容包路径配置 ContentsInfo
│   ├── GUI/                        # 场景节点脚本 + .tscn（Bootstrap / Menu / ScreenViews / GamePlayUI / SceneUI / SceneCamera / EntityUI / CardUI / HandCardsUI）
│   └── Test/                       # 开发期测试场景与脚本（Release / ExportRelease 导出时被排除）
├── BabelRushR.Core.Test/           # Core 单元测试（xunit.v3 4.0.2）
└── BabelRushR.Mvvm.Test/           # Mvvm 单元测试（xunit.v3 4.0.2）
```

### 依赖方向（单向硬约束）

```
BabelRush (Godot)  ──►  BabelRushR.Mvvm  ──►  BabelRushR.Core
       │                                            ▲
       └────────────────────────────────────────────┘
```

- `BabelRush` 同时引用 `BabelRushR.Mvvm` 和 `BabelRushR.Core`（如启动内容包加载、创建 `CommonGamePlay` 与测试实体）。
- `BabelRushR.Core` 与 `BabelRushR.Mvvm` **严禁引用 Godot**，两个测试项目能脱离引擎独立运行全靠这一约束。
- `BabelRushR.Core` 通过 `InternalsVisibleTo` 向 `BabelRushR.Core.Test` 开放 `internal` 成员。

---

## 测试项目概览

| 项目 | 框架与运行方式 | 当前用例数 | 断言重点 |
| --- | --- | --- | --- |
| `BabelRushR.Core.Test` | `xunit.v3` `4.0.2`（MTP exe，直接运行） | 374 | 领域行为、数值边界、事件发布时机、玩家移动阻挡、单局结束与 `IAppState` 状态机、内容包加载、按包序特性扫描与代码数据注册、`RegKey` 多态序列化、随机确定性 |
| `BabelRushR.Mvvm.Test` | `xunit.v3` `4.0.2`（MTP exe，直接运行） | 100 | 属性转发、集合翻译、`AppStateViewModels` 与页面导航/结算/释放顺序、`PlayerPosition` 追踪、开局角色选择、`TypeDispatch` / `DispatchManager`、释放与生命周期 |

具体构建与运行方式见 [WORKFLOW.md](WORKFLOW.md)。

---

## 构建产物

- 常规构建输出落在各项目 `bin/`、`obj/`，以及 Godot 项目的 `BabelRush/.godot/mono/temp/bin/`。
- `.gitignore` 已覆盖 `bin/`、`obj/` 及 IDE 配置；`.godot/` 由 Godot 自行管理。
