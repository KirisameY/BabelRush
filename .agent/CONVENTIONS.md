# 代码约定

这个项目的风格统一度很高，遵循既有模式比另起一套更省事、也更不容易破坏约束。下面列出的均是当前代码库稳定使用的约定。

---

## 语言与语法

文件头部的 `using` 与命名空间固定按以下顺序分组：

```csharp
using System.Collections.Immutable;          // 1. System 命名空间在前
                                              //    空行
using BabelRushR.Core.Card;                   // 2. 本项目命名空间
                                              //    空行
using KirisameY.EventBus;                     // 3. 第三方 / 外部库在后
                                              //    空行
namespace BabelRushR.Core.Card;               // 4. 文件作用域命名空间，不加大括号
```

常用 C# 14 特性：

| 特性 | 用法 | 示例 |
| --- | --- | --- |
| 文件作用域 namespace | `namespace X;` | 全部源码文件 |
| 主构造函数 | `public class Foo(IBar bar) : Base` | `RecordTypedCard`、`CommonCardDeck`、`EntityViewModel` |
| `field` 上下文关键字 | `public int X => field ??= ...;` | 惰性属性、带校验 setter 的后备字段 |
| 集合表达式 | `[]`、`[.. items]`、`[.. a, .. b]` | 统一替代 `new List<T>()` |
| `extension` 成员块 | `extension(IGamePlay gamePlay) { ... }` | `BattleAttachment`、`CardDirectorAttachment`、`NotificationExtensions` |
| record | `public sealed record XEvent(...) : GamePlayEvent;` | 全部事件、`RecordCardType`、`RecordEntityType`、`RecordRoomDefinition` |
| `required` | `public required IScene Scene { get; set; }` | `CommonGamePlay` |

### 可空性与主构造器

- 项目全量启用 `<Nullable>enable</Nullable>`：**不要写冗余的 null 检查**。非可空参数/成员上的 `ArgumentNullException.ThrowIfNull`、`x is not null`、`x ?? throw` 在无必要时属于冗余；可空性由类型系统表达，仅在真正的运行期未初始化状态（如 `CommonLevel.GamePlay`、`CommonPlayerState.GamePlay`）做守卫检查。
- **能用主构造器就用主构造器**，不要手写只做字段赋值的构造函数。
- **规避 `CS9124`**：主构造参数如果同时被**属性/字段初始化器**和**成员体**引用，编译器会报 `CS9124`。遇到这种情况像 `CommonEntityHealth` 那样先在字段中转存一份：

```csharp
public class CommonEntityHealth(int maxHP) : ObservableObject, IEntityHealth
{
    private readonly int _maxHP = maxHP; // avoid CS9124
```

---

## 命名

- **类型 / 成员**：PascalCase，接口以 `I` 开头，私有字段 `_camelCase`。
- **接口实现命名**：习惯上，抽象实现的基类以 `XxxBase` 命名（如 `EntityBase`、`SceneObjectBase`）；而直接可用的默认实现以 `CommonXxx` 命名（如 `CommonScene`、`CommonGamePlay`、`CommonLevel`）。
- **测试方法名**：`PascalCase_用下划线断句_描述断言的行为`，如 `AddEntity_Rejects_A_Duplicate_Without_Publishing_Again`。
- **VM 命名**：`XxxViewModel`；分发表容器用复数静态类 `Xxxs`（如 `SceneObjectViewModels`）。
- **Godot 节点脚本**：`XxxUI`（少数组件按实体含义命名如 `HealthBar`），分发表容器用 `SceneObjectViews`。

---

## 代码组织方式（按功能模块分组）

- 类成员按**功能模块**分组并用 `#region` / `#endregion` 包裹，不要按「全部字段 → 全部属性 → 全部方法」机械拆分，也不要把 `#region` 切得过碎。
- 每个 `#region` 内：**字段与属性写在上方，方法写在下方**；属性的后备字段紧邻该属性上方；仅被单个属性或方法用到的字段紧邻该属性/方法上方。
- 当类无法使用主构造函数时，将**构造函数、工厂方法与 `IDisposable` 实现（如有）放在类最顶部**。

---

## 注释与文档

> **原型阶段少注释原则**：**除非某个信息无法从代码本身读出来，否则不要写注释（包括 XML 文档注释）**。不要给方法或属性补「它是什么 / 它做了什么」的 `<summary>`；只写「为什么必须这样、外部约束、时序顺序、踩过的坑」。

- 项目内注释统一使用**中文**（简体或繁体均可，同一文件内保持一致）。
- 需要写 XML 文档时，`<summary>` 放核心契约，`<remarks>` 放**设计动机与注意事项**。
- ReSharper 抑制使用 `// ReSharper disable once Xxx` 或成对的 `disable / restore`，并说明原因。
- 待办标记统一用小写 `// todo: <说明>` 风格。

---

## 生命周期纪律

### 1. Mvvm 层

> **每一个建立的订阅或子 VM 生命周期都必须交给 `Track()`。**

`ViewModelBase.Dispose()` 依赖 `_subscriptions` 统一撤销订阅并调用 `DisposeCore()`：

- 属性监听通过 `ViewModelBase<TSelf>` 构造或 `Track(source.Subscribe(...))` 追踪；
- 集合翻译统一使用 `CollectionWrapper.List` 或 `CollectionWrapper.Collection(..., Track)`，不要在各个 VM 里手写事件转换；
- `Dispose()` 幂等且可重入，已释放后调用 `Track()` 会立即释放传入对象；若派生类在 `DisposeCore()` 中释放非 `Track` 管理的自有资源，需自行保证可重入性。

### 2. GamePlay 附加逻辑（`[GamePlayAttachedLogic]`）

- 自动注册的附加逻辑必须同时标注 `[GamePlayAttachedLogic]` 并实现 `IGamePlayAttachedLogic`。
- `Register(IGamePlay)` 中只做装配；按局保存的状态放在处理器实例或闭包中，不要使用 `static` 字段跨局共享状态。
- 返回的 `IDisposable?` 挂载到 `IGamePlay.Disposing`，随 `CommonGamePlay.Dispose()` 释放；无资源时返回 `null`。
- 不要依赖多个附加逻辑之间的注册顺序；`CommonGamePlay.Create` 在 `SetLevel`、`PCEntity` 入场/入阵与初始卡组装填之前调用 `RegisterDiscovered`，以便附加逻辑完整接收开局事件。

### 3. 多态分发表（`[DispatchContainer]`）

- 需要按运行时类型多态构建 VM 或 View 时，在静态容器类上标注 `[DispatchContainer]` 并通过 `DispatchManager.Create<TSource, TResult>` 声明 `TypeDispatch`。
- 所有注册必须在 `DispatchManager.Initialize()` 之前完成，初始化后会统一冻结；首次查询前未初始化会直接抛异常。

### 4. 代码数据注册（`[CodeDataRegistrar]`）

- 内容包或宿主通过代码向注册表写入条目的入口必须同时标注 `[CodeDataRegistrar]` 并实现 `ICodeDataRegistrar`（`static abstract void Register(CodeRegistrationContext)`），且只接受显式 `RegKey`（不隐式依赖包 ID）。
- 可供代码注册的注册表统一使用 `RegistryBuilder<T>.BuildWithCodeRegistration()` 构建；不要为了暴露写入口给注册表类型额外新增第二套公开静态属性。
- 不要缓存 `CodeRegistrationContext` 或 `context.Target(...)` 返回的 `IRegisterTarget<T>` 到注册阶段之外；阶段结束后两者都会立即失效并抛 `InvalidOperationException`。
- 测试中**禁止**把 `[CodeDataRegistrar]` 直接标在 `BabelRushR.Core.Test` 顶层类型上（会被后续 `LoadPacks` 扫描到）；统一通过 `TestAssemblyBuilder` 生成独立程序集并隔离在 `PackAssemblyLoadContext` 中。

### 5. TOML 多态标注

- 无论主项目（`BabelRushR.Core`）还是外部内容包，多态标注统一遵循同一规范：
  - 在基类型/接口上标注 `[TomlPolymorphicType]`（可指定 `TypeDiscriminatorPropertyName`，未设或空白时默认 `"$type"`），可通过 `DefaultDerivedType` 属性或泛型 `[TomlPolymorphicType<TDefault>]` 指定可选默认派生类型；
  - 在具体派生类自身上标注 `[TomlDerivedType<TBase>("ns", "key")]`（强类型双字符串构造显式 `RegKey`）。
- 派生类鉴别器属性类型为非可空 `RegKey`；反序列化时默认包名严格跟随当前包（`SerializingOptions.WithDefaultNamespace(ns)`），序列化同样经当前 `Options` 的 `RegKey` 转换器写出。
- 允许同一类型既作为 `DefaultDerivedType` 又带有显式 `[TomlDerivedType<TBase>("ns", "key")]`，也允许具体基类自身参与多态；同一个基类型下不允许重复 `RegKey`、也不允许同一派生类注册多个带键鉴别器。

### 6. Godot 节点层

- 依赖 `.tscn` 实例化的节点脚本构造函数一律 `private`，对外只暴露 `static New()`。
- `ViewModel` setter 固定走 `if (IsInsideTree()) Rebind(); else Unbind();`。
- `_EnterTree()` → `Rebind()`，`_ExitTree()` → `Unbind()`；`Rebind()` 第一行永远先调 `Unbind()` 保证幂等。
- 摘除并销毁子节点使用 `RemoveChild(node)` + `node.QueueFree()`，让节点自身 `_ExitTree()` 负责解绑。
- **统一走 `DataBinding.Binder`**：所有属性、集合与事件绑定（包括 Godot 信号与视图 C# 事件）统一通过 `DataBinding.Binder` 建立并交由 `_binds` 在 `Unbind()` 中释放；禁止在节点脚本里手写 `+=` 订阅或手动遍历同步容器子节点。
- **集合绑定到 `Container`**：依赖已注册的 `ContainerCollectionTargetEndpointResolver` 与 `CollectionBindingExtensions.BindCollection(..., converter)`，只提供 VM → 节点转换器，不手写节点映射字典或 `Clear`/`AddChild` 同步代码。
- **本地化不写冗余回退**：除内容包加载完成前就显示的启动加载界面（`LoadingUI`）外，GUI 场景不写翻译回退逻辑；静态文案直接把翻译键写在 `.tscn` 控件上交由 Godot 自动翻译，带格式参数的动态文案直接调用 `TranslationServer.Translate(...)`。

---

## 分层红线

1. **`BabelRushR.Core` 严禁引用 Godot。**
2. **`BabelRushR.Mvvm` 严禁引用 Godot。** VM 只认识 `INotifyPropertyChanged`、可通知集合与 `TypeDispatch`。
3. **Core 不允许为适应视图增加派生显示属性。** 例如 `HPRatio`、`ShieldRatio` 属于 `HealthBarViewModel`，不属于 `IEntityHealth`。
4. **严格单向依赖**：`BabelRush → BabelRushR.Mvvm → BabelRushR.Core`（`BabelRush` 仅在入口装配与类型引用时直接触碰 Core）。

---

## 多态与抽象边界

- **禁止在接口/基类调用方对具体实现做特判**：除非是在编写测试代码，否则永远不要在任何只知道接口或基类的业务逻辑中，通过对具体实现类型做特判（如 `is ConcreteType` / `switch` 具体实现）来实现需求。
- 需要延迟初始化、缓存或差异化行为时，应由具体实现自身在其内部通过属性懒初始化（如 `=> field ??= ...`）或多态接口契约完成，而不是把具体类型泄漏给调用方做分支判断。

---

## 框架克制原则（YAGNI）

- 搭建框架与扩展点时，**只实现当前明确需要、确定会用到的具体变体与配置项**。
- 不要顺手堆砌大量尚未确认需求的具体实现、预留开关、上下文参数或冗余状态字段；扩展空间留给多态接口与注册表，而不是提前塞满猜测性代码。

---

## 包内路径（`UPath`）

内容包内路径一律使用 Zio 的 **`UPath`**，且必须是**从包根 `UPath.Root` 算起的绝对路径**（如 `/cards`、`/data`、`/$assemblies`），不使用裸 `string`：

- 路径归一化由 `UPath` 构造函数统一处理；
- `ContentsLoaderManager.Register` 遇到非绝对路径直接抛 `ArgumentException`，不会静默补 `/`；
- `[AutoContentsLoader("/data")]` 因特性实参限制接收 `string`，并在内部立即转为 `UPath`；
- 遍历父目录时留意：`UPath.Root.GetDirectory()` 返回的是 **null 路径**（`IsNull == true`），向上遍历需先判断 `== UPath.Root`。

---

## 测试写法

### 结构与测试专用辅助

- 每个被测类型对应一个测试类（如 `SceneTests`、`BattleTests`、`LevelTests`、`TypeDispatchTests`）。
- **绝不为了测试放宽生产代码的可见性**。需要测试私有装配或重置全局一次性状态时，在测试项目中集中放置辅助类：
  - [`Core.Test/TestGamePlay.cs`](../BabelRushR.Core.Test/TestGamePlay.cs)：通过反射调用 `CommonGamePlay` 的私有构造函数并写入 init 属性，用于构造最小非标准装配；
  - [`Core.Test/GamePlayAttachedLogicManagerAccessor.cs`](../BabelRushR.Core.Test/GamePlayAttachedLogicManagerAccessor.cs) / [`Core.Test/SerializingOptionsTestAccessor.cs`](../BabelRushR.Core.Test/SerializingOptionsTestAccessor.cs) / [`Core.Test/PackTestEnvironment.cs`](../BabelRushR.Core.Test/PackTestEnvironment.cs)：分别封装了反射测试入口与全局状态复位；
  - [`Mvvm.Test/PresenterBootstrap.cs`](../BabelRushR.Mvvm.Test/PresenterBootstrap.cs)：通过 `[ModuleInitializer]` 在测试执行前调用 `DispatchManager.Initialize()`；
  - 需要伪造 `PropertyChanged` 通知时，在测试内通过派生类或反射 `ObservableObject.OnPropertyChanged` 触发。

### 断言风格

- **钉行为与状态时序，不钉无关实现细节**（例如不锁定无序集合或跨属性通知的顺序）。
- 浮点数断言使用带精度重载：`Assert.Equal(0.7, viewModel.HPRatio, 10)`。
- 涉及集合或事件时序的变更（加入前/后、移除前/后、先状态落定再发事件）必须运行对应测试集验证。
