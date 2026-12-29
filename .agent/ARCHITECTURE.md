# 架构

三层结构，边界严格：**Core 不知道视图，Mvvm 不知道 Godot，Godot 尽量只认 VM**（除启动装配与内容包加载外不绕过 VM 操作业务状态）。

```
┌──────────────────────────────────────────────────────────────────────┐
│  BabelRush (Godot)                                                   │
│  启动引导：BabelRushSceneTree（自定义 MainLoop）+ LoadingUI           │
│  主干入口：Main（绑 AppViewModel.CurrentScreen，经 ScreenViews 分发） │
│  多态页面：ScreenViews.Dispatch（MainMenuUI / CharacterSelectUI /    │
│           GamePlayUI / GamePlaySettlementUI）                        │
│  节点脚本：GamePlayUI / SceneUI / SceneObjectUI / EntityUI / CardUI  │
│           HandCardsUI（含 Presentation 分部）                        │
│  多态视图：SceneObjectViews.Dispatch（TypeDispatch）                 │
│           GamePlayOverlayViews.Dispatch（BattleSettlementOverlayUI） │
│           BattleRewardViews（EntryDispatch / DetailDispatch）        │
│  资产加载：AssetLoader / PckDataLoader / I18nDataLoader              │
│  绑定：DataBinding.Binder，VM ──► 节点属性 / 集合 / 事件             │
└──────────────────────────────────┬───────────────────────────────────┘
                                   │ 只读 VM、通过事件/命令调用 VM
┌──────────────────────────────────▼───────────────────────────────────┐
│  BabelRushR.Mvvm                                                     │
│  VM 树：AppViewModel ▸ CurrentScreen (IScreenViewModel)                │
│        （由 AppStateViewModels.Dispatch 按 IAppState 运行时类型创建）  │
│        ├─ MainMenuViewModel                                          │
│        ├─ GameStartSelectionViewModel ▸ GameStartOptionViewModel     │
│        ├─ GamePlayViewModel ▸ SceneViewModel ▸ SceneObjectViewModel  │
│        │  （EntityViewModel ▸ HealthBarViewModel / PlainSceneObjVM） │
│        │  ▸ CardDeckViewModel ▸ CardViewModel ▸ EntityActionVM       │
│        │  ▸ CurrentOverlay (IGamePlayOverlayViewModel?)              │
│        │    （由 GamePlayOverlayViewModels.Dispatch 多态创建）       │
│        │    └─ BattleSettlementViewModel ▸ BattleRewardViewModel     │
│        │       └─ CardChoiceRewardViewModel ▸ CardViewModel          │
│        └─ GamePlaySettlementViewModel                                │
│  多态分发：DispatchManager / TypeDispatch<TSource, TResult>          │
│  基础设施：ViewModelBase / PropertyChangeReactor / CollectionWrapper │
└──────────────────────────────────┬───────────────────────────────────┘
                                   │ 订阅 INotifyPropertyChanged / 可通知集合
┌──────────────────────────────────▼───────────────────────────────────┐
│  BabelRushR.Core                                                     │
│  主干：App ─ GamePlay ─ Scene ─ Level ─ PlayerState                  │
│  弱表扩展：Overlays / Battle / BattleSettlement / CardDirector / DmgMgr │
│  领域对象：Entity(Health/Damage) / Card / EntityAction / Numeric     │
│  内容与数据：Contents / Data / Serializing / AttributedTypeScanner   │
└──────────────────────────────────────────────────────────────────────┘
```

---

## 一、Core：领域模型

命名空间与子系统一一对应：

| 命名空间 | 职责 | 关键类型 |
| --- | --- | --- |
| `App` | 通用应用状态宿主与各具体页面状态 | `IApp` / `CommonApp`、`IAppState`、`AppEvent` / `AppStateChangedEvent`、`MainMenuAppState`、`GameStartSelectionAppState`、`GamePlayAppState`、`GamePlaySettlementAppState` |
| `Common` | 基础设施、扫描器、日志、序列化 | `ObservableObject`、`IUpdatable`、`AttributedTypeScanner`、`Logging`、`SerializingOptions` |
| `GamePlay` / `GamePlay.Overlays` | 一局游戏的根、玩家状态、移动控制、局内叠加层、开局信息、单局结束、随机器、附加逻辑 | `IGamePlay` / `CommonGamePlay`、`IGamePlayOverlay`、`GamePlayOverlayManager` / `GamePlayOverlayAttachment`、`GamePlayOverlayMovementBlockLogic`、`GamePlayOutcome` / `GamePlayResult`、`PlayerDefeatLogic`、`IPlayerState` / `CommonPlayerState`、`PlayerMovement`、`GameStartInfo` / `GameStartInfos`、`GameRandoms`、`GamePlayAttachedLogicManager` |
| `Battle` | 战斗状态、双方阵营、遇敌触发、战斗移动阻挡与战斗结算 | `Battle`、`BattleAttachment`、`BattleSide`、`BattleEndReason`、`BattleEvent` 分支、`BattleSettlement`、`BattleMovementBlockLogic`、`EnemyEncounterTriggerObject`、`EnemyGroupExpression` |
| `Loot` | 掉落表与奖励定义 | `ILootTable` / `LootTable`、`ILootTableExpression` / `RecordLootTableExpression` / `DelayedRecordLootTableExpression`、`CardChoiceLootTable`、`CompositeLootTable`、`IReward` / `CardChoiceReward` |
| `Scenery` / `Scenery.Objects` | 场景与多态场景物件 | `IScene` / `CommonScene`、`ISceneObject` / `SceneObjectBase`、`PlayerTriggerObject`、`ISceneObjectExpression`、`SceneObjectPlacement` |
| `Level` | 不可变关卡图、房间与关卡定义 | `ILevel` / `CommonLevel`、`LevelMap`、`LevelNode`、`LevelMapBuilder`、`IRoomDefinition`、`ILevelDefinition` |
| `Entity` / `Actions` / `Health` / `Damage` / `Types` / `Behaviors` | 场上单位、待执行行动、血盾格挡、伤害管道、实体与行为注册表 | `IEntity`、`EntityBase`、`EntityPendingAction`、`PendingActionState`、`IEntityHealth` / `CommonEntityHealth`、`DamageManager`、`EntityType`、`IEntityBehavior`、`IEntityBehaviorType`、`EntityBehaviorType`、`ActionGraphBehaviorType` |
| `Card` / `Features` / `Operations` / `Types` / `Pools` | 卡牌、特性、牌堆、打牌调度、卡牌与卡池注册表 | `ICard`、`ICardFeature` / `IValuedCardFeature` / `CommonCardFeature` / `ValuedCommonCardFeature`、`ICardFeatureType` / `CardFeatureType` / `PlaceHolderCardFeatureType`、`ICardFeatureExpression` / `TypedCardFeatureExpression`、`ICardDeck` / `CommonCardDeck`、`CardDirector`、`CardType`、`ConstantCardTypes`、`ICardPool` / `CardPool`、`BakedCardPool`、`ExplicitCardPool`、`FilterCardPool`、`MergedCardPool` |
| `EntityAction` / `Types` | 动作效果、多态表达式与模板注册表 | `IEntityAction`、`DelegateEntityAction`、`EntityActionContext`、`EntitySelfActionContext`、`IEntityActionExpression`、`TypedEntityActionExpression`、`RecordTypedEntityActionExpression`、`DelayedRecordTypedEntityActionExpression`、`EntityActionType`、`ConstantEntityActionTypes` |
| `Numeric` | 可修饰数值顺序与常用修饰器 | `CommonNumericModifyOrder`、`CommonBaseAdditionModifier`、`CommonLimitModifier` |
| `Contents` | 内容包发现、依赖校验、DLL 加载与加载器派发 | `ContentsLoaderManager`、`IContentsLoader`、`PackMetaData`、`PackAssemblyLoadContext` |
| `Data` | 数据注册表引导、代码数据注册与 TOML 数据注册器 | `DataRegistrationManager`、`RegistryCreateUtils`、`CodeDataRegistrarAttribute`、`ICodeDataRegistrar`、`CodeRegistrationContext`、`TomlDataRegistrant` |

### 1. 更新循环（固定顺序）

`CommonGamePlay.Update(delta)` 按固定顺序推进（[CommonGamePlay.cs](../BabelRushR.Core/GamePlay/CommonGamePlay.cs)）：

```
校验 delta（已 Dispose、非有限值或 ≤ 0 直接忽略，不更新 Time / DeltaTime）
  ↓
DeltaTime = delta；Time += delta
  ↓
PlayerState.Update(delta)     ← 先回费
  ↓
Scene.Update(delta)           ← 再推进场景物件
  ↓
DrainDeferredActions()        ← FIFO 排干帧末延迟队列（含执行期新入队任务，上限 1024 步）
  ↓
RaisePendingFinish()          ← 若有待处理的 RequestFinish，在当帧真正最末触发 Finishing(GamePlayResult)
```

**先玩家状态、后场景、再排干延迟队列、最后触发单局结束事件**是固定契约：实体在 `DoUpdate` 中必须看到本帧已经回过费的 AP；通过 `IGamePlay.Defer(Action)` 登记的跨系统后续动作（如离场退战、战后开结算）统一在帧末执行，避免嵌套进上一条事件的回调中；`RequestFinish(GamePlayOutcome)` 只锁存首次请求并在 `DrainDeferredActions()` 之后触发一次 `Finishing`（`IGamePlay` 本身不暴露 `IsEnded`，由上层 `GamePlayAppState` 接管状态切换与释放）。`PlayerDefeatLogic` 作为 `[GamePlayAttachedLogic]` 在 `PCEntity` 死亡时自动调用 `RequestFinish(GamePlayOutcome.Defeat)`。`Dispose()` 会清空并忽略后续入队的延迟任务与结束请求。

`CommonScene.Update(delta)` 分三段（[CommonScene.cs](../BabelRushR.Core/Scenery/CommonScene.cs)）：

1. 将 `_objects` 快照到复用 buffer，对其中的 `IUpdatable` 逐个调用 `Update(delta)` —— 遍历过程中增删物件不会破坏当前循环，且**本帧新加入的物件不参与本帧更新**；
2. 帧末收集所有 `ShouldBeRemoved && _objects.Contains(obj)` 的物件（对 `IEntity` 即 `!IsAlive`）；
3. **先通过骨架钩子 `GamePlay.Level.NotifyBeforeSceneObjectsRemoved` 通知关卡离房（此时物件仍在场景中），再统一移除并 `UnattachFrom`，最后统一发布 `SceneObjectRemovedFromSceneEvent`** —— 避免同步事件处理器在遍历中途看到不一致的中间状态。

### 2. GamePlay 装配、随机器与附加逻辑

- **私有构造与工厂创建**：`CommonGamePlay` 构造函数为 `private`，提供两个标准入口：
  - `CommonGamePlay.Create(seed, pcEntity, level?, maxAP, apRegeneration)`；
  - `CommonGamePlay.Create(seed, GameStartInfo)`（从 `GameStartInfos.Registry` / TOML `/game_start` 根键 `"game_start"` 配置读取 `PlayerEntity`、`InitialLevel` 与按顺序不洗牌装填的 `StartingDeck`；含 `GameStartInfos.Fallback` 回退）。
  装配顺序统一为：
  1. 构造 `GameRandoms(seed)`、`CommonScene()`、`CommonPlayerState(pcEntity, ...)`（`PlayerState` 在 `init` 时注入 `IGamePlay`）；
  2. 先调用 `GamePlayAttachedLogicManager.RegisterDiscovered(this)` 装配附加逻辑，确保附加逻辑能完整收到开局阶段事件；
  3. 调用 `SetLevel(...)` 生成并挂载关卡；
  4. 将 `pcEntity` 加入 `Scene`，并加入 `BattleSide.Ally`；
  5. 若经 `GameStartInfo` 开局，按配置顺序将 `StartingDeck` 逐张加入 `CardPile.Draw`（不洗牌）。
- **Scene / Level 依附与骨架耦合语义**：`CommonGamePlay` 持有显式 `_level` 后备字段（避免钩子触发惰性建关）。`Scene` setter 先调用 `_level?.NotifyBeforeSceneReplaced(old)`，再 `old?.Unattach()`、`value.Attach(this)`、发出属性变更通知，随后发布 `GamePlaySceneReplacedEvent`，最后调用 `_level?.NotifyAfterSceneReplaced(value)`。`CommonScene.AddObject` 先发布 `SceneObjectAddedToSceneEvent`，再调用 `gamePlay.Level.NotifySceneObjectAdded(obj)` 触发进房，保证全程无事件嵌套。`Attach` / `Unattach` / `Initialize` 及 `ILevel.Notify*` 均为 `protected internal`。
- **弱表扩展子系统**：状态仅与某局 `IGamePlay` 绑定、无需多态替换的子系统（`Overlays`、`Battle`、`BattleSettlement`、`CardDirector`、`DamageManager`）不再挂在接口属性上，而是用 `ConditionalWeakTable<IGamePlay, T>` 包装成 C# 14 `extension(IGamePlay)` 属性，按需懒创建。
- **局内叠加层（`gamePlay.Overlays`）**（[GamePlayOverlayManager.cs](../BabelRushR.Core/GamePlay/Overlays/GamePlayOverlayManager.cs)、[IGamePlayOverlay.cs](../BabelRushR.Core/GamePlay/Overlays/IGamePlayOverlay.cs)）：以栈维护活跃 `IGamePlayOverlay`（`Stack`、`CurrentOverlay`、`HasOverlay`、`TryOpen`、`TryClose`），打开时先压栈再调 `OnOpened`、通知并发布 `GamePlayOverlayOpenedEvent`；关闭时先调 `OnClosed`、重查索引移出、按需通知并发布 `GamePlayOverlayClosedEvent`；局 `Disposing` 时从栈顶逆序调用 `OnClosed` 并清空。
- **`GameRandoms`**：按 `RegKey` scope 懒创建/重置 `XorShiftStarGenerator`（[GameRandoms.cs](../BabelRushR.Core/GamePlay/GameRandoms.cs)）。作用域种子使用大端序 `seed` + UTF-16 `scope.FullName` 经 `XxHash64` 哈希得出，保证跨进程确定性（不使用 `HashCode.Combine`）。
- **附加逻辑自动注册（`[GamePlayAttachedLogic]`）**：
  - 类型必须同时标注 `[GamePlayAttachedLogic]` 并实现 `IGamePlayAttachedLogic`（`static abstract IDisposable? Register(IGamePlay)`）。仅实现接口不标特性会被忽略；标了特性但不符合具体类/非开放泛型/实现接口约束会直接抛 `InvalidOperationException`。
  - `GamePlayAttachedLogicManager.RegisterDiscovered` 通过 `StackFrame(1)` 强制限制只能由 `IGamePlay` 实现类调用，且每局实例仅允许初始化一次。
  - `Register` 返回的 `IDisposable?` 会挂到 `IGamePlay.Disposing` 上；`CommonGamePlay.Dispose()` 幂等触发 `Disposing`。**`GamePlayViewModel` 不接管 `IGamePlay` 所有权**，由创建方（如 `TestGamePlay._ExitTree`）在释放 VM 后释放 GamePlay。

### 3. 事件总线分层

所有领域事件均派生自 `KirisameY.EventBus.BaseEvent`，借类型系统隔离不同域，防止业务事件与生命周期/UI 事件串线：

```
KirisameY.EventBus.BaseEvent
 ├── AppEvent
 │     └── AppStateChangedEvent(IAppState? OldState, IAppState? NewState)
 └── GamePlayEvent
       ├── GamePlaySceneReplacedEvent(OldScene, NewScene)
       ├── GamePlayOverlayEvent(IGamePlayOverlay Overlay)
       │     ├── GamePlayOverlayOpenedEvent
       │     └── GamePlayOverlayClosedEvent
       ├── PlayerStateEvent
       │     └── PlayerAPChangedEvent(OldAP, NewAP)
       ├── SceneObjectEvent(ISceneObject Object)
       │     ├── SceneObjectAddedToSceneEvent
       │     ├── SceneObjectRemovedFromSceneEvent
       │     └── EntityEvent(IEntity Entity)
       │           ├── EntityDiedEvent
       │           ├── EntityPendingActionEvent(IEntity Entity, EntityPendingAction PendingAction)
       │           │     ├── EntityPendingActionAdvancingEvent (ICancelableEvent, 含可修饰 Delta)
       │           │     ├── EntityActionExecutingEvent        (ICancelableEvent)
       │           │     ├── EntityActionPreparedEvent
       │           │     ├── EntityActionExecutedEvent
       │           │     └── EntityActionCancelledEvent
       │           ├── EntityRoomEvent(IEntity Entity, LevelNode Room)
       │           │     ├── EntityEnteredRoomEvent
       │           │     └── EntityLeftRoomEvent
       │           └── EntityDamageEvent(EntityDamage Damage, IEntity Entity)
       │                 ├── EntityDamageRequestEvent (ICancelableEvent)
       │                 ├── EntityDamageBeforeEvent  (含可修饰 Value)
       │                 └── EntityDamageAfterEvent   (含实扣 Value 与前后快照)
       ├── BattleEvent
       │     ├── BattleStartedEvent / BattleEndedEvent(Reason)
       │     └── BattleUnitJoinedEvent / BattleUnitLeftEvent
       ├── BattleSettlementEvent
       │     ├── BattleSettlementStartedEvent(Rewards)
       │     └── BattleSettlementCompletedEvent
       ├── CardEvent(ICard Card)
       │     └── CardOperationEvent
       │           ├── CardPlayRequestEvent (ICancelableEvent)
       │           ├── CardCostCalculatingEvent
       │           ├── CardPlayingEvent
       │           └── CardPlayedEvent
       └── CardDeckEvent
             ├── CardDeckAddedCardEvent
             ├── CardDeckMovedCardEvent
             └── CardDeckRemovedCardEvent
```

注意两条常见事件的区别：
- `EntityDiedEvent` 在 `EntityBase.IsAlive` 翻为 `false` 时立即发布；
- `SceneObjectRemovedFromSceneEvent` 在物件从场景移除时（含 `CommonScene.Update` 帧末清扫）发布，且 `EntityDiedEvent` **不再**派生自移除事件。

### 4. Scenery 与多态场景物件

- `IScene.Objects` 是 `IReadOnlyNotifiableSet<ISceneObject>`（底层实现为 `NotifiableInsertOrderedSet<ISceneObject>`，兼顾去重与稳定插入顺序）。
- `SceneObjectBase` 用 `Interlocked.CompareExchange` 保证一个物件同一时刻只能依附一个 `IScene`，重复加入或从错误场景移除都会抛 `InvalidOperationException`。
- `ISceneObjectExpression`（[ISceneObjectExpression.cs](../BabelRushR.Core/Scenery/Objects/ISceneObjectExpression.cs)）标注 `[TomlPolymorphicType(TypeDiscriminatorPropertyName = "type")]`，派生类型各自标注 `[TomlDerivedType<ISceneObjectExpression>(...)]`（`core:entity.id` → `DelayedRecordTypedEntityExpression`、`core:enemy_group` → `EnemyGroupExpression`），`CreateObjects()` 返回带相对偏移的 `IEnumerable<SceneObjectPlacement>`，由 [RecordRoomDefinition.cs](../BabelRushR.Core/Level/RecordRoomDefinition.cs) 展开并累加偏移。
- `IEntityExpression` 继承 `ISceneObjectExpression` 并返回 `IEnumerable<EntityPlacement>`（派生自 `SceneObjectPlacement`），以 `core:id` 注册 `DelayedRecordTypedEntityExpression`（与 `ISceneObjectExpression` 的 `core:entity.id` 区分）；`TypedEntityExpression` 衍生出 `RecordTypedEntityExpression`（直接持有 `IEntityType`）与 `DelayedRecordTypedEntityExpression`（仅保存 `RegKey`，在创建实体时再延迟查找 `EntityType.Registry`）。
- `PlayerTriggerObject(double range)`（[PlayerTriggerObject.cs](../BabelRushR.Core/Scenery/Objects/PlayerTriggerObject.cs)）校验非负有限范围，挂入场景后在 `Update` 中检测与同场景 `PCEntity` 的距离并触发 `Triggered(pc)`；内部通过 `_unattached` 与嵌套 `[GamePlayAttachedLogic]` 补齐先入场景后挂宿主或切场景后的 PC 引用，从场景移除时同步清理。

### 5. Entity、PendingAction、Health 与 Damage

- `IEntity` 继承 `ISceneObject` 与 `IUpdatable`，默认 `ShouldBeRemoved => !IsAlive`，并暴露可空读写属性 `PendingAction`（`EntityPendingAction?`）。
- **实体待执行行动（`EntityPendingAction`）**（[EntityPendingAction.cs](../BabelRushR.Core/Entity/Actions/EntityPendingAction.cs)、[EntityPendingActionEvents.cs](../BabelRushR.Core/Entity/Actions/EntityPendingActionEvents.cs)）：
  - 每个实例固定持有单个 `IEntityAction` 与非负有限 `Duration`、`Remaining`（钳制在 `[0, Duration]`）和状态 `PendingActionState`（`Pending` / `Executing` / `Executed` / `Cancelled`），不依赖任何决策图/节点信息；提供静态 `Create(...)` 与 `IEntityActionExpression.CreatePendingAction(duration)` 扩展方法便捷构造。
  - `EntityBase.PendingAction` 的 setter 拒绝挂载已绑定或已结束的实例，对已死实体赋值会被忽略；替换时先摘除旧实例、标记 `Cancelled`、绑定新实例并通知 `PropertyChanged`，再按 `Cancelled → Prepared` 顺序发布事件。死亡时先清空 `PendingAction` 再发 `EntityDiedEvent`；离场时在 `Unattached` 中经 `from.GamePlay` 清空并发布取消事件。
  - **`EntityBase.Update(delta)` 固定顺序**：先推进/结算 `PendingAction`，存活后再调用 `DoUpdate(delta)`（确保动作反伤自死时短路后续行为，且新设行动满条出现、下一帧起扣）。
  - **两个内容侧扩展钩子**：推进前发布 `EntityPendingActionAdvancingEvent`（可取消以冻结，或修饰 `Delta` 实现加减速）；倒数归零先摘除槽位防重入并标记 `Executing`，再发布 `EntityActionExecutingEvent`（可取消以打断并转为 `Cancelled`），通过后以 `EntitySelfActionContext` 执行 `Action.Act(ctx)`，最终标记 `Executed` 并发布 `EntityActionExecutedEvent`。
- **血量与护甲拆分为 `IEntityHealth`（`CommonEntityHealth`）**：
  - `MaxHP`（最小 1）、`MaxShield`（通过 `MutableLimitModifier` 动态限制为 `[0, MaxHP * 2]`）、`HP`、`Shield`、`Block`；
  - `MaxHP` 变更时先重新赋值 `HP` 借 setter 钳制、再同步 `MaxShieldLimit.MaxValue`、并发出通知；
  - `HP` / `Shield` / `Block` 变更时触发 `Updated` 事件，`EntityBase` 订阅该事件调用 `DetermineAlive()`。
- **伤害管道（`gamePlay.DamageManager`）**：
  `TryApplyTo(EntityDamage, target)` 依次走：`EntityDamageRequestEvent`（可取消）→ `EntityDamageBeforeEvent`（数值可挂修饰器）→ 记录快照并延迟 `EntityBase` 存活判定后按 **`Block → Shield → HP`** 顺序扣除 → 发布 `EntityDamageAfterEvent` → 解除延迟并执行 `DetermineAlive()`（保证 `EntityDamageAfterEvent` 严格先于 `EntityDiedEvent`，且若在 `After` 中回血可阻止死亡）。
- **实体模板与行为**：
  - 实体模板：`IEntityType` / `RecordEntityType` / `DelayedRecordEntityType` / `EntityType.Registry`（注册路径 `/entities`，根键 `"entity"`，fallback 为 `PlaceHolderEntityType`）；`IEntityType` 默认多态派生类型为 `DelayedRecordEntityType`，其 `Behaviors` 标注 `[TomlSingleOrArray]`（支持单字符串或数组，省略时为空列表），在 `CreateEntity()` 时通过 `EntityBehaviorType.Registry` 解析为 `RecordEntityType`。
  - 实体行为：`IEntityBehavior`（`Update(IEntity entity, double delta)`）与模板 `IEntityBehaviorType`（`[TomlPolymorphicType]` + `CreateBehavior()`），注册表 `EntityBehaviorType.Registry`（注册路径 `/behaviors`，根键 `"behavior"`，含 `ConstantEntityBehaviorTypes` 代码注册与 `PlaceHolderEntityBehaviorType` 回退）。附带占位实现 `PlaceHolderEntityBehavior`、委托实现 `DelegateEntityBehavior` / `DelegateEntityBehaviorType` 与内置玩家前进常驻行为 `ConstantEntityBehaviorTypes.PlayerAdvance`（`core:player_advance`，仅在存活、`PCEntity`、`!Movement.IsBlocked` 且 `Movement.Speed.Value > 0` 时沿正方向推进）。
  - **玩家移动与阻挡凭据（`IPlayerState.Movement` / `PlayerMovement`）**（[PlayerMovement.cs](../BabelRushR.Core/GamePlay/PlayerMovement.cs)）：持有可修饰速度 `Speed`（下限 0，默认 `DefaultSpeed = 120.0`）与活跃阻挡集合 `ActiveBlocks`；调用 `Block(RegKey reason)` 返回标注 `[MustDisposeResource]` 的引用类型 `BlockHandle`（`Interlocked.Exchange` 保证重复 `Dispose()` 幂等且释放后断开引用），`IsBlocked` 仅在 `0 ↔ 1` 翻转时发通知、`BlockCount` 在每次增减时通知。
  - **战斗与叠加层移动阻挡**：`BattleMovementBlockLogic`（`core:battle`，[BattleMovementBlockLogic.cs](../BabelRushR.Core/Battle/BattleMovementBlockLogic.cs)）与 `GamePlayOverlayMovementBlockLogic`（[GamePlayOverlayMovementBlockLogic.cs](../BabelRushR.Core/GamePlay/Overlays/GamePlayOverlayMovementBlockLogic.cs)）均以 `[GamePlayAttachedLogic]` 注册，仅订阅 `EventBus` 事件而不触碰弱表属性以保持懒创建；前者复用单一 `_block` 凭据，后者按叠加层实例在字典中独立维护阻挡凭据（仅对 `MovementBlockReason != null` 的叠加层生效），`Dispose()` 统一释放并置位惰性。
  - **决策图行为（`ActionGraphBehaviorType`）**（[ActionGraphBehavior.cs](../BabelRushR.Core/Entity/Behaviors/ActionGraph/ActionGraphBehavior.cs)、[BakedActionGraph.cs](../BabelRushR.Core/Entity/Behaviors/ActionGraph/BakedActionGraph.cs)）：作为 `IEntityBehaviorType` 的 `core:action_graph` 派生类型注册，负责纯自动决策（仅在战时挂载行动，脱战时清空并重置运行状态，下次进战从 `Entry` 重新开始）。首次 `CreateBehavior()` 时将节点定义校验烘焙为 `BakedActionGraph` record（节点 `IEntityActionExpression` 原样保留，延迟查表由具体实现自身负责；缓存校验 `ReferenceEquals(_baked.Source, this)` 以防 `record with` 浅拷贝复用旧图）：
    - 条件与转移接收精简的 `ActionGraphContext(IEntity Entity, ActionGraphBehavior Behavior, IRandomizer Randomizer)` 值类型，每个实体的运行状态保存在各自的 `ActionGraphBehavior` 实例上。
    - 每个节点携带单个 `IEntityActionExpression`、时长、`IActionTransition`（`core:fixed` / `core:weighted_random` / `core:conditional` / `core:stop`）及可选局部跳转规则；`ActionTransitionTomlTypeInfo` 支持 `next = "node_id"` 字符串简写为 `FixedActionTransition`，表格写法经 `TomlTypeInfoHelper.ResolveFallbackTypeInfo` 跳过显式层后回退到 `RegKeyPolymorphicTypeInfo<IActionTransition>` 直接读取原 `TomlReader` 并保留原始行列号。随机权重抽取统一使用 `GameRandoms` 的 `"core:entity.action_graph"` scope。
    - 特殊跳转不使用数字优先级，严格按三段顺序（段内按定义先后，先命中者胜出）求值：**一般局部规则（`after_global = false`）→ 全局规则（仅当当前节点 `interruptible = true`）→ 后置局部规则（`after_global = true`）**；支持 `once` / `edge` / `cooldown` 三种触发模式（Tomlyn 原生枚举反序列化不区分大小写），并在每帧同步评估未命中段以准确追踪 `edge` 上升沿。
    - 内置条件 `IActionCondition`（`core:hp_below` / `core:all` / `core:any` / `core:not`）各自在派生类型上标注 `[TomlDerivedType<IActionCondition>(...)]`。
  - `RecordTypedEntity` 在构造时为每个实体独立实例化 `_behaviors`，并在 `DoUpdate` 中按顺序分发 `behavior.Update(this, delta)`（前序行为致死时通过 `!IsAlive` 立即短路后续行为）。

### 6. Battle：双方阵营、战斗状态与战后结算

`gamePlay.Battle`（`sealed class Battle`）维护 `Allies` / `Enemies` 两个只读可通知列表、`LootTables` 掉落表列表及派生属性 `IsInBattle => _enemies.Count > 0`（[Battle.cs](../BabelRushR.Core/Battle/Battle.cs)）：

- **阵营不写在实体上**：`IEntity` 没有阵营字段，归属由 `TryJoinBattle(unit, side)`（或批量重载 `TryJoinBattle(units, side)`）指定；同一单位只能属一方，换边必须先退出再加入；要求单位已在当前 `Scene.Objects` 中。
- **延迟自动退出与结束原因**：订阅 `SceneObjectRemovedFromSceneEvent` 与 `GamePlaySceneReplacedEvent`，经 `gamePlay.Defer(...)` 在帧末退出战斗（离场/死亡前若被重新加回当前场景则取消退战；死亡清扫算 `Victory`，活着离场、手动 `TryLeaveBattle` 默认值与切场景驱逐均算 `Aborted`）。`BattleEndedEvent(BattleEndReason Reason)` 不携带掉落表，发出前先快照并清空 `LootTables`。
- **事件顺序**：先落定状态与 `IsInBattle` 属性通知，再按因果顺序发布成员事件与战斗起止事件（`Joined → Started`、`Left → Ended`）。批量入战会先写入全部合法单位并更新 `IsInBattle`，再逐个发 `BattleUnitJoinedEvent`，最后发一次 `BattleStartedEvent`。我方成员在战斗外进出只发成员事件，不影响 `IsInBattle`。
- **敌群遇敌与掉落挂载**：`EnemyGroupExpression`（[EnemyGroupExpression.cs](../BabelRushR.Core/Battle/EnemyGroupExpression.cs)）在主构造参数中持有可选 `ILootTableExpression? LootTable`（`ILootTableExpression` 以默认 `"$type"` 鉴别器注册 `core:id` → `DelayedRecordLootTableExpression`，持有 `[TomlSingleOrArray] ImmutableList<RegKey> Tables`；另有直接持有 `params ImmutableList<ILootTable> Tables` 的 `RecordLootTableExpression`）；实例化一组 `IEntityExpression` 后展开掉落表表达式并创建同组 `EnemyEncounterTriggerObject`（默认范围 `DefaultRange = 48.0`、默认偏移 `DefaultOffset = -480.0`）。玩家走入范围触发时将同场景存活敌人批量拉入 `BattleSide.Enemy`，并把解析后的掉落表追加进 `Battle.LootTables`。
- **战斗结算（`gamePlay.BattleSettlement`）**（[BattleSettlement.cs](../BabelRushR.Core/Battle/BattleSettlement.cs)）：实现 `IGamePlayOverlay`（`MovementBlockReason = core:battle_settlement`），由 `Battle` 在 `BattleEndReason.Victory` 且存在掉落表时直接调用内部 `Schedule(...)` 经 `Defer` 在帧末开启（无需附加逻辑初始化器；若 `Disposed` 或玩家已死亡则跳过，避免同归于尽弹奖励）。开启时向 `gamePlay.Overlays.TryOpen(this)` 压栈并发布 `BattleSettlementStartedEvent`；完结（`Complete()` 或最后一项移除）或外部直接 `Overlays.TryClose(this)` 时统一通过防重入的 `FinalizeSettlement` 清空奖励、通知 `IsActive`、关闭叠加层并发布 `BattleSettlementCompletedEvent`。

### 7. Card、CardPool、LootTable、CardDeck、CardDirector 与 EntityAction

- **模板、标签与实例分离**：`ICardType`（如 `RecordCardType` / `DelayedRecordCardType`）暴露 `Tags`（`IReadOnlySet<RegKey>`；`DelayedRecordCardType.Tags` 直接为 `ImmutableHashSet<RegKey>` 独立 `init` 属性 + `[TomlSingleOrArray]`），在 `CardType.Registry` 中共享一份不可变模板；`RecordCardType` 与 `DelayedRecordCardType` 的 `Actions`、`Features`、`Tags` 均为可选参数（顺序为 `Actions` → `Features` → `Tags`）。`CreateCard()` 生成的 `RecordTypedCard` 各自独立持有可修饰的 `Cost`（min 0）、`Actions` 与 `Features` 实例。
- **卡牌特性（`Features`）**：与 `EntityAction` 对称，仅作为实例挂在 `ICard.Features` 上（暂不提供运行期 API）：`ICardFeature` 暴露不可变 `TypeID`，`IValuedCardFeature` 追加 `IModifierEditableNumeric<int, CommonNumericModifyOrder> Value`；默认实现为 `CommonCardFeature` 与 `ValuedCommonCardFeature`（`Value` 挂 `CommonLimitModifier(min: 0)` 与 `PropertyChangedHandler()`）。类型层仅提供 `ICardFeatureType` 接口、`PlaceHolderCardFeatureType` 回退与纯代码注册表 `CardFeatureType.Registry`（无内置常量实现，也无 TOML 数据加载器）。表达式 `ICardFeatureExpression` 以 `"type"` 为鉴别器，`TypedCardFeatureExpression` 提供 `RecordTypedCardFeatureExpression` 与 `DelayedRecordTypedCardFeatureExpression`（`core:id`，自身 `FeatureType` 属性经 `field ??=` 懒初始化查表缓存）。
- **卡池（`CardPool.Registry`，`/card_pools`，根键 `"card_pool"`）**：只支持注册定义后通过 ID 引用，不支持内联。`ICardPool` 仅定义 `ID` 与 `GetBaked()`，返回不可变的 `BakedCardPool`（内部 `ImmutableArray<Entry>` 保存 `(Card, Weight, CumulativeWeight)`，创建时过滤无效权重、按 `Card.ID` 累加去重并计算前缀和）。`RollOne` 与放回抽样走二分查找；不放回抽样（`unique: true`）在 `count < N` 时采用稀疏树状数组（Hash-backed BIT）+ 倍增搜索并借 `[ThreadStatic]` 缓冲复用字典与集合，在 `count >= N` 时直接 Fisher-Yates 洗牌返回。内置派生类型：`ExplicitCardPool`（`core:explicit`）、`FilterCardPool`（`core:filter`，按 `IncludeTags` / `ExcludeTags` 筛查 `CardType.Registry.Values` 并按 ID 稳定排序）、`MergedCardPool`（`core:merged`，按 `entry.Weight / sub.TotalWeight` 缩放子池权重合并，实例守卫检测到循环引用时抛 `InvalidOperationException`），三者均对 `GetBaked()` 结果做实例缓存并校验 `ReferenceEquals(_cachedSource, this)` 以防 `record with` 浅拷贝复用旧缓存；占位回退为 `PlaceHolderCardPool`。
- **掉落表（`LootTable.Registry`，`/loot_tables`，根键 `"loot_table"`）**：`ILootTable` 内置 `CardChoiceLootTable`（`core:card_choice`，随机域 `core:loot.card_pool`，调用 `GetBaked().Roll(...)` 后即场实例化为 `ICard` 并封装为 `CardChoiceReward`）与 `CompositeLootTable`（`core:composite`，实例守卫检测到循环引用时抛 `InvalidOperationException`），以及占位回退 `PlaceHolderLootTable`。
- **牌堆管理（`CommonCardDeck`）**：
  - 维护 `HandPile`、`DrawPile`、`DiscardPile`（`IReadOnlyNotifiableList<ICard>`），`ICardDeck.HandLimit` 为上限；
  - 手牌满时，新加进手牌的牌自动分流到 `DrawPile`，从其他牌堆移入手牌则会分流到 `DiscardPile` 或 `DrawPile`；
  - 每次增删移动后通过 `CheckHandAndDrawPile()` 检查 `HandPile.Count < DrawThreshold.Value` 时自动从 `DrawPile` 补牌；若 `HandPile` 与 `DrawPile` 均为空则调用 `ShuffleDiscardPileToDrawPile()`（使用 `GameRandoms` 的 `"core:card.shuffle"` scope）洗牌再补。
- **打牌调度（`gamePlay.CardDirector`）**：
  `TryPlayCard(card)` 依次执行：`CardPlayRequestEvent`（可取消）→ `CardCostCalculatingEvent` → 检查并扣除 `PlayerState.AP` → `PlayCard(card)`（发布 `CardPlayingEvent` → 创建 `CardEntityActionContext` 逐个执行 `action.Act(ctx)` → 发布 `CardPlayedEvent` → 将牌移入 `CardPile.Discard`）。
- **动作执行、表达式与标识**：`IEntityAction` 暴露不可变 `TypeID`（与 `EntityActionViewModel.TypeID` 同步）；`IEntityActionExpression`（[IEntityActionExpression.cs](../BabelRushR.Core/EntityAction/IEntityActionExpression.cs)，默认鉴别器 `"$type"`）由卡牌（`RecordCardType` / `DelayedRecordCardType`）与决策图节点共用，并暴露 `CreatePendingAction(duration)` 扩展方法；[TypedEntityActionExpression.cs](../BabelRushR.Core/EntityAction/TypedEntityActionExpression.cs) 提供直接持有的 `RecordTypedEntityActionExpression` 与延迟查表的 `DelayedRecordTypedEntityActionExpression(RegKey Id, int Value = 0)`（注册为 `core:id`，并在自身 `ActionType` 属性中通过 `field ??=` 懒初始化查表缓存，不对调用方暴露特判）。`EntityActionContext` 区分 `CardEntityActionContext` 与 `EntitySelfActionContext`。`ConstantEntityActionTypes.Idle`（`core:idle`）提供无效果占位动作；`ConstantEntityActionTypes.Attack` 通过 `Battle.GetSideOf(actor).Opponent` 查找对手阵营中距离最近的实体，经 `gamePlay.DamageManager.TryApplyTo` 造成伤害。

### 8. Level：不可变节点图与房间内容注入

- **两段式建图**：`LevelMapBuilder` + `LevelNodeBuilder` 搭建可变图后调用 `Build(start)` 校验（`MapPosition` 在 `[0, 1]²`、长度有效、全可达、无环、无重复边）并反向烘焙成不可变的 `LevelMap` / `LevelNode`。
- **职责边界**：`IRoomDefinition`（注册表 `RoomDefinition.Registry`，路径 `/rooms`）持有 `ID`、`Length` 与 `CreateContents()`；`ILevelDefinition`（注册表 `LevelDefinition.Registry`）负责 `GenerateLevel(IGamePlay)`。
- **推进语义（`CommonLevel`）**：
  - `Attach(gamePlay)` 时立即挂载 `EntityRoomTracker` 并放置 `CurrentRoom`（即 `StartNode`）；
  - `SelectableNodes`（`IReadOnlyNotifiableSet<LevelNode>`）始终同步为 `CurrentFork.NextNodes`；
  - `TrySelectNext(node)` 验证 `node` 可选后，从 `node` 沿唯一后继链一直走到下一个多出口岔路或终点，先全量校验所有 `ISceneObject` 既不重复也不在当前场景中且房间长度有效（有限非负），再写入 `PlacedNodes` 与房间区间表（[RoomRange.cs](../BabelRushR.Core/Level/RoomRange.cs)），随后将物体按 `Length` 累加偏移放入 `Scene` 并重算未进房实体的所在房间，最后推进 `CurrentFork` 到链尾。
  - **房间进出判定与进度推进**（[EntityRoomTracker.cs](../BabelRushR.Core/Level/EntityRoomTracker.cs)、[RoomEvents.cs](../BabelRushR.Core/Level/RoomEvents.cs)）：每个已放置房间占据半开区间 `[Start, End)`（`Length == 0` 房间不可进入），`ILevel` 提供 `GetRoomAt`、`TryGetRoomRange`、`GetRoomOf` 查询；入场/离场与场景替换由 `GamePlay` / `CommonScene` 经骨架钩子直接驱动 `EntityRoomTracker`（保证「先入场后进房」「先离房后离场」「先旧房全离 → 换场景 → 新房全进」），并带 `RoomLeaveReason` 区分自然越界（`Moved`）与移除/切场景；`Position` 变更仍通过订阅属性通知判定。玩家实体进入房间时同步推进 `CurrentRoom` 并将之前节点补齐到 `PassedNodes`；仅在 `RoomLeaveReason.Moved` 且从右边界离开（`Position >= End`）时将该房计入 `PassedNodes`，之后才发布对应房间事件。

### 9. Numeric：统一修饰顺序与钳制通知顺序

所有可变数值通过 `INumeric.CreateReadonly<T, CommonNumericModifyOrder>(initial)` 创建（顺序：`BaseAdd → Multiple → FinalAdd → Limit`）。

贯串 `MaxHP`、`MaxShield`、`MaxAP` 的约定：**修饰器更新回调必须先通过重新赋值借 setter 钳制当前值，再触发自身或关联属性的变更通知**，确保外部收到通知时永远不会读到越界值。

### 10. 内容包加载、数据注册表与 TOML 序列化

- **`ContentsLoaderManager.LoadPacks` 管线**（[ContentsLoaderManager.cs](../BabelRushR.Core/Contents/ContentsLoaderManager.cs)）：
  1. 枚举目录包（`SubFileSystem(..., disposeFileSystem: false)`）与 `.zip` 包（`ZipArchiveFileSystem`，扩展名不区分大小写）；
  2. 用 `SerializingOptions.DefaultBeforeInitialize` 读取 `/pack.toml`（缺失或 TOML 错误时记日志并跳过）；
  3. 校验依赖与版本并按依赖拓扑排序；
  4. 按依赖顺序把包内 `/$assemblies/*.dll` 加载进各自隔离的 `PackAssemblyLoadContext`（暴露只读 `PackId`）并记录 `packId → context` 映射；
  5. 解析 `LoadAfter` / `LoadBefore` 确定包加载顺序，将本轮 `PackAssemblyLoadContext → 序号` 写入 `AttributedTypeScanner.SetPackLoadOrder(...)`（**不在 `finally` 清空**，以便加载结束后执行的 `DispatchManager.Initialize()` 与 `GamePlayAttachedLogicManager` 沿用同一包序）；
  6. 扫描 `[AutoContentsLoader]` 自动实例化并注册加载器，调用 `SerializingOptions.CollectOptions()`，再调用 `DataRegistrationManager.RunCodeRegistrars()` 执行独立的代码数据注册阶段；
  7. 按顺序对每个包匹配已注册路径执行 `loader.Load(packId, entry)`（纯文件加载阶段，如 `/data` 下的 TOML）；
  8. `finally` 统一释放所有包文件系统并按引用去重释放 `IDisposable` 加载器（`DataLoader.Dispose()` 触发 `RegisterDone` 冻结注册表）。
- **统一特性扫描与三层包序（`AttributedTypeScanner`）**（[AttributedTypeScanner.cs](../BabelRushR.Core/Common/AttributedTypeScanner.cs)）：
  - 只扫描 Core 及直接引用 Core 的非动态程序集；仅扫描本轮 `_packLoadOrder` 顺序表中的 `PackAssemblyLoadContext`，未处于包加载会话（`_packLoadOrder is null`）或不在表中的旧包 ALC 一律跳过，防止同进程重复加载时残留上下文串扰。
  - 统一按三层排序：**Core 本体（第 0 层）→ 其他非内容包程序集（第 1 层）→ 本轮内容包程序集（第 2 层，按 `ResolveOrder` 包序）**，同层按「程序集名 → 类型全名」稳定排序。
- **数据注册表与代码数据注册（`DataRegistrationManager`）**（[DataRegistrationManager.cs](../BabelRushR.Core/Data/DataRegistrationManager.cs)、[CodeDataRegistrar.cs](../BabelRushR.Core/Data/CodeDataRegistrar.cs)、[CodeRegistrationContext.cs](../BabelRushR.Core/Data/CodeRegistrationContext.cs)、[RegistryCreateUtils.cs](../BabelRushR.Core/Data/RegistryCreateUtils.cs)）：
  - 内置 `[AutoContentsLoader("/data")]` 的 `DataLoader` 保持只负责 `/data` 文件加载；其 `Create()` 触发 `[DataRegisterInitialize]` 静态构造初始化全部注册表（当前含 `CardType`、`CardFeatureType`、`CardPool`、`LootTable`、`GameStartInfos`、`EntityType`、`EntityBehaviorType`、`EntityActionType`、`RoomDefinition`、`LevelDefinition`），`Dispose()` 触发 `RegisterDone` 冻结。
  - 所有支持代码注册的注册表通过 `RegistryBuilder<T>.BuildWithCodeRegistration()` 挂接内部 `CodeRegistrant<T>`，并在 `DataRegistrationManager` 的 `ConditionalWeakTable` 中以 `IEnumerableRegistry<T>` 实例本身作为强类型键。上述 10 个内置注册表均已接入。
  - `RunCodeRegistrars()` 在所有 `/data` 加载之前执行：按 `AttributedTypeScanner` 三层顺序扫描 `[CodeDataRegistrar]`（必须实现 `ICodeDataRegistrar`），传入单一作用域限定的 `CodeRegistrationContext`（仅接受 `RegKey`，提供 `Target`、`Register`、`Add`、`AddOrOverwrite`）。回调结束后上下文与缓存的 `ScopedRegisterTarget<T>` 立即失效，防止越界写入。
  - 分层契约：**全部代码注册 → 全部 `/data` TOML 加载**。后加载包的代码可覆写前加载包的代码默认值，TOML 数据层可覆写代码默认值。
- **TOML 反序列化配置收集与 `RegKey` 多态管线（`SerializingOptions.CollectOptions()`）**：一次性扫描 `[TomlPolymorphicType]` / `[TomlPolymorphicType<TDefault>]`、`[TomlDerivedType<TBase>(ns, key)]`、`[TomlConverterFor]` / `ICollectableConverter<TSelf>`（后者优先）、`[TomlTypeInfo]` + `ICollectableTypeInfo<TSelf>`，排序复用 `AttributedTypeScanner.OrderTypes`。`TypeInfoResolver` 采用两层组合（显式 `[TomlTypeInfo]` → `RegKeyPolymorphicTypeInfo<TBase>` → Tomlyn 反射默认），不再填充 `PolymorphismOptions.DerivedTypeMappings`；[RegKeyPolymorphicTypeInfo.cs](../BabelRushR.Core/Common/Serializing/RegKeyPolymorphicTypeInfo.cs) 借助 [TomlTypeInfoHelper.cs](../BabelRushR.Core/Common/Serializing/TomlTypeInfoHelper.cs) 封装的 `TomlReader` 缓冲回放保留原始行列号，并通过当前 `Options` 自身的 `TomlTypeInfo`（`RegKeyConverter`）直接完成鉴别器的解析与格式化，不向外部暴露默认命名空间；当目标类型为具体基类自身时走 `TomlTypeInfoHelper.ResolveUnderlyingTypeInfo` 避免自递归；当同一派生类型兼任默认派生与带键派生时，读入同时支持省略与显式鉴别器，写出优先按默认派生类型省略鉴别器（以避开 Tomlyn 对重复注册同一派生类型的限制）。

### 11. App：通用状态宿主与页面状态机

`IApp` / `CommonApp`（[IApp.cs](../BabelRushR.Core/App/IApp.cs)、[CommonApp.cs](../BabelRushR.Core/App/CommonApp.cs)、[IAppState.cs](../BabelRushR.Core/App/IAppState.cs)、[AppEvents.cs](../BabelRushR.Core/App/AppEvents.cs)）不直接依赖任何具体游戏内容类型，仅托管 `CurrentState`（`IAppState?`）、`EventBus<AppEvent>` 与 `QuitRequested` 事件：

- **`TransitionTo(next)`**：按「`old.OnExit` → 更新 `_currentState` → `next.OnEnter` → 发出 `CurrentState` 属性通知 → 发布 `AppStateChangedEvent(old, next)` → 释放 `(old as IDisposable)`」顺序执行，确保视图层与订阅者在卸载解绑时读取到的旧资源仍未释放。
- **`Update(delta)`**：忽略已释放、非有限值或 `<= 0` 的 `delta`，当前状态实现 `IUpdatable` 时转发。
- **`Dispose()`**：幂等，退出并通知/发布置空后的 `CurrentState`，释放旧状态后再触发 `Disposing`；释放后调用 `TransitionTo` 抛 `ObjectDisposedException`。
- **具体状态（`BabelRushR.Core/App/States/`）**：直接访问全局注册表、`CommonGamePlay.Create` 与 `Random.Shared`：
  - `MainMenuAppState`：`OpenCharacterSelect()`、`Quit()`；
  - `GameStartSelectionAppState`：`AvailableStartInfos`、`Back()`、`StartGame(seed, startInfo)`（先调用 `CommonGamePlay.Create` 创建新局再切换状态，避免异常破坏选角状态）；
  - `GamePlayAppState`：实现 `IUpdatable` 与 `IDisposable`，在 `OnEnter`/`OnExit` 订阅/退订 `IGamePlay.Finishing` 并在触发时切向 `GamePlaySettlementAppState`；`Dispose()` 负责释放 `IGamePlay`；
  - `GamePlaySettlementAppState`：持有不可变的 `StartInfo` 与 `GamePlayResult(Outcome, Seed, ElapsedTime)`，提供 `Restart()`、`RestartSameSeed()`、`ReturnToMenu()`（重开同样先创建新局再切换）。

---

## 二、Mvvm：视图模型与多态分发

### 1. 响应式转发与生命周期

- **`PropertyChangeReactor<T>`**：显式映射 `Core 属性名 → (Updates, Notifications)`。未映射的源属性静默忽略；空属性名 `""` / `null` 触发全量去重刷新；永远先执行完所有 `Updates`，再发 `Notifications`。
- **`ViewModelBase` / `ViewModelBase<TSelf>`**：所有订阅必须交给 `Track()` 管理。`Dispose()` 幂等且可重入，先将 `IsDisposed` 置位，再撤销所有被追踪的订阅，最后执行 `DisposeCore()`。若在已释放后仍调用 `Track()`（如惰性属性在 `Dispose()` 之后才被访问），传入对象会被**立即释放**而不登记，保证释放后不再产生活树。
- **`CollectionWrapper`**：统一承担集合翻译——`CollectionWrapper.List` 保持 1:1 索引与顺序（支持增删插移替清），`CollectionWrapper.Collection` 基于 `NotifiableDictionary` 的 `Values` 视图维护无序映射。元素移出或替换时**先发集合变更通知，再释放被摘除的 VM**。

### 2. 多态类型分发（`DispatchManager` & `TypeDispatch<TSource, TResult>`）

当集合需要按运行时类型把不同的 Core 对象翻译成不同的 VM（或把不同 VM 翻译成不同 View）时，使用 `DispatchManager`（[DispatchManager.cs](../BabelRushR.Mvvm/Infrastructure/DispatchManager.cs)）：

- 静态容器类标注 `[DispatchContainer]`，内部用 `DispatchManager.Create<TSource, TResult>(...)` 声明静态 `TypeDispatch`。
- `DispatchManager.Initialize()` 扫描容器类、触发静态构造并冻结所有分发表；必须在首次查询前调用一次（游戏运行时由 `BabelRushSceneTree` 在内容包加载完成后于主线程调用，测试期在 `Mvvm.Test/PresenterBootstrap.cs` 的 `[ModuleInitializer]`）。
- `TypeDispatch` 冻结时按 `Type.IsAssignableFrom` 偏序做拓扑排序（同层按程序集名与类型全名稳定排序）；查询时反向找最具体的匹配项并按运行时类型缓存，遇到不可比的多重匹配时记 ZLogger 警告并取后者。

### 3. VM 树归属关系

```
AppViewModel（不拥有 IApp）
 └── CurrentScreen: IScreenViewModel?（由 AppStateViewModels.Dispatch 按 IAppState 创建）
      ├── MainMenuViewModel
      ├── GameStartSelectionViewModel                ← 按 ID 稳定排序，Track 所有 Option
      │    └── Options: IReadOnlyNotifiableList<GameStartOptionViewModel>
      ├── GamePlayViewModel（不拥有 IGamePlay）
      │    ├── Scene (SceneViewModel)                ← Track，切换场景时旧树整体 Dispose
      │    │    └── Objects: IReadOnlyNotifiableCollection<SceneObjectViewModel>
      │    │          │  由 SceneObjectViewModels.Dispatch 按运行时类型创建：
      │    │          ├── IEntity      ──► EntityViewModel ──► HealthBar (HealthBarViewModel)
      │    │          │                                     └─► PendingAction (EntityPendingActionViewModel?) ──► Action (EntityActionViewModel)
      │    │          └── ISceneObject ──► PlainSceneObjectViewModel
      │    ├── CardDeck (CardDeckViewModel)
      │    │    └── HandPile: IReadOnlyNotifiableList<CardViewModel>
      │    │         ├── Actions: IReadOnlyNotifiableList<EntityActionViewModel>
      │    │         └── Features: IReadOnlyNotifiableList<CardFeatureViewModel>
      │    └── CurrentOverlay: IGamePlayOverlayViewModel?（由 GamePlayOverlayViewModels.Dispatch 创建）
      │         └── BattleSettlementViewModel
      │              ├── Rewards: IReadOnlyNotifiableList<BattleRewardViewModel>
      │              │     │  由 BattleRewardViewModels.Dispatch 按运行时类型创建：
      │              │     └── IReward (CardChoiceReward) ──► CardChoiceRewardViewModel
      │              │                                          └── Choices ──► CardChoiceOptionViewModel ──► CardViewModel
      │              └── ActiveReward: BattleRewardViewModel?
      └── GamePlaySettlementViewModel
```

### 4. 应用根 VM、状态分发与各页面 VM

- `IScreenViewModel`（[IScreenViewModel.cs](../BabelRushR.Mvvm/ViewModels/IScreenViewModel.cs)）继承 `INotifyPropertyChanged` 与 `IDisposable`，用作顶层互斥页面的统一接口（兼容 `ViewModelBase` 与 `ViewModelBase<TSelf>` 两条继承链）。
- `AppStateViewModels`（[AppStateViewModels.cs](../BabelRushR.Mvvm/ViewModels/AppStateViewModels.cs)）标注 `[DispatchContainer]`，声明 `TypeDispatch<IAppState, IScreenViewModel>` 将四个具体 Core 状态分别映射为 `MainMenuViewModel`、`GameStartSelectionViewModel`、`GamePlayViewModel` 与 `GamePlaySettlementViewModel`。
- `AppViewModel`（[AppViewModel.cs](../BabelRushR.Mvvm/ViewModels/AppViewModel.cs)）继承 `ViewModelBase<AppViewModel>`，不拥有 `IApp`。仅监听 `IApp.CurrentState`（内部缓存 `_currentAppState` 对通配通知去重），状态变化时经 `AppStateViewModels.Dispatch` 创建新页面 VM，严格按「同步发 `CurrentScreen` 属性通知让视图卸载解绑 → 再释放旧页面 VM → 返回 `CommonApp` 后再发布 `AppStateChangedEvent` 并释放旧状态与旧 `IGamePlay`」顺序执行；同时转发 `IApp.QuitRequested`。
- `MainMenuViewModel`（[MainMenuViewModel.cs](../BabelRushR.Mvvm/ViewModels/MainMenuViewModel.cs)）封装 `MainMenuAppState`，暴露 `StartGame()` 与 `Quit()`（释放后自动忽略）。
- `GamePlayViewModel`（[GamePlayViewModel.cs](../BabelRushR.Mvvm/ViewModels/GamePlayViewModel.cs)）保持「不拥有 `IGamePlay`」契约，暴露 `SourceGamePlay`、`PlayerPosition`（独立订阅 `PCEntity.Position` 并经 `Track` 托管，玩家离场后仍保持最后坐标）、`CurrentOverlay`（经 `GamePlayOverlayViewModels.Dispatch` 与 `IGamePlay.Overlays.CurrentOverlay` 同步，切换时按「先发属性通知再释放旧叠加层 VM」顺序处理）与 `Abandon()`（请求 `GamePlayOutcome.Defeat`，由帧末 `Finishing` 交接给结算状态）。
- `IGamePlayOverlayViewModel`（[IGamePlayOverlayViewModel.cs](../BabelRushR.Mvvm/ViewModels/IGamePlayOverlayViewModel.cs)）继承 `INotifyPropertyChanged` 与 `IDisposable`，用作局内叠加层的统一 VM 接口；`GamePlayOverlayViewModels`（[GamePlayOverlayViewModels.cs](../BabelRushR.Mvvm/ViewModels/GamePlayOverlayViewModels.cs)）标注 `[DispatchContainer]` 并注册 `BattleSettlement → BattleSettlementViewModel`。
- `BattleSettlementViewModel`（[BattleSettlementViewModel.cs](../BabelRushR.Mvvm/ViewModels/BattleSettlementViewModel.cs)）通过 `CollectionWrapper.List` 与 `BattleRewardViewModels`（[BattleRewardViewModels.cs](../BabelRushR.Mvvm/ViewModels/BattleRewardViewModels.cs)）映射 `PendingRewards`，维护总览态/子界面态切换的 `ActiveReward`（`OpenReward` / `CloseActiveReward` / `SkipAll`）；子奖励基类 `BattleRewardViewModel` 的 `Skip()` 仅触发 `CloseRequested` 保留奖励并返回总览，而总览 `SkipAll()` 才调用 `BattleSettlement.Complete()` 放弃全部未选奖励。`BattleSettlementViewModel` 订阅 `Rewards.ListUpdated` 以在多选 `ListItemReplaced` 时无缝将 `ActiveReward` 切往新快照。`CardChoiceRewardViewModel`（[CardChoiceRewardViewModel.cs](../BabelRushR.Mvvm/ViewModels/CardChoiceRewardViewModel.cs)）直接将 `CardChoiceReward.Choices` 中已创建的 `ICard` 包装成 `CardViewModel`。
- `GamePlaySettlementViewModel`（[GamePlaySettlementViewModel.cs](../BabelRushR.Mvvm/ViewModels/GamePlaySettlementViewModel.cs)）封装 `GamePlaySettlementAppState`，暴露 `Outcome`、`IsVictory`、`StartInfoID`、`Seed`、`ElapsedTime` 与 `Restart()` / `RestartSameSeed()` / `ReturnToMenu()`（释放后自动忽略）。
- `GameStartOptionViewModel`（[GameStartOptionViewModel.cs](../BabelRushR.Mvvm/ViewModels/GameStartOptionViewModel.cs)）继承 `ViewModelBase`，封装单个 `GameStartInfo`，暴露 `IsSelected`、`Select()` 与 `IReadOnlyNotifiableList<StartingDeckEntryViewModel>` 类型的 `StartingDeck`；构造时一次性解析 `MaxHP`（优先直接读取 `DelayedRecordEntityType` / `RecordEntityType`，其余类型回退创建临时实体查询）并按首次出现顺序聚合起始牌组（忽略 `Count <= 0` 的条目并计算 `TotalCardCount`）。
- `GameStartSelectionViewModel`（[GameStartSelectionViewModel.cs](../BabelRushR.Mvvm/ViewModels/GameStartSelectionViewModel.cs)）实现 `IScreenViewModel`，封装 `GameStartSelectionAppState`，构造时通过 `Track` 托管所有 `Options`；暴露 `SelectedOption`（有选项时默认选第 1 项并同步维护选项 `IsSelected`）、`CanStart`、`SeedText`、`SetSeedText(...)`、`Back()` 与 `Start()`；`TryResolveStartRequest` 在留空时使用 `Random.Shared`，纯数字按 `ulong` 解析，其余文本经 `XxHash64` 稳定哈希为跨进程确定性种子。

---

## 三、Godot：表现层绑定与交互

### 1. 绑定基础与节点三段式

- **`DataBinding.Binder`**：全局单例，注册了 `NotifiableCollectionSourceEndpointResolver` 以支持可通知集合，并注册了 `ContainerCollectionTargetEndpointResolver`（[ContainerCollectionTargetEndpointResolver.cs](../BabelRush/Binding/ContainerCollectionTargetEndpointResolver.cs)）以支持将 `Node` 集合直接绑定到任意 Godot `Container`（配合 [CollectionBindingExtensions.cs](../BabelRush/Binding/CollectionBindingExtensions.cs) 在源与目标元素类型不同时经转换器同步增删改移并在 `Dispose` 时自动清理节点）。
- **节点生命周期模板**：UI 节点脚本构造函数一律 `private`，对外暴露 `static New()` 从 `PackedScene` 实例化；`ViewModel` setter 中根据 `IsInsideTree()` 决定 `Rebind()` 或 `Unbind()`；`_EnterTree()` 调 `Rebind()`、`_ExitTree()` 调 `Unbind()`；`Rebind()` 第一行必须先 `Unbind()` 保证幂等。
- **两类集合观察者**：无序集合（如 `SceneUI`）实现 `ISimpleCollectionObserver<T>`；保序列表（如 `CardActionsUI`、`HandCardsUI`）实现 `ISimpleListObserver<T>`；新容器组件（如 `CardFeaturesUI`）直接继承 `VBoxContainer` 经 `Binder.BindCollection(..., converter)` 绑定。`BindCollection` 在构造绑定时会先做一次 `Clear` + 全量 `Add`。
- **卡牌左右对称列（`CardUI`）**：左侧 `Actions`（`CardActionsUI` + `CardActionUI`）与右侧 `Features`（`CardFeaturesUI` + `CardFeatureUI`）镜像对称挂在 `CardUI` 上；`CardFeaturesUI` 与 `CardFeatureUI` 均设 `mouse_filter = 2` 不拦截卡面点击拖拽，数值标签靠卡面内侧（图标左侧、右对齐）显示，仅在 `Value.HasValue` 时可见。

### 2. 多态场景视图（`SceneUI` & `SceneObjectViews`）

`SceneUI`（[SceneUI.cs](../BabelRush/GUI/SceneUI.cs)）是单纯的场景物件容器，位于世界原点 `(0, 0)`，仅绑定 `SceneViewModel.Objects`，收到新增项后通过 `SceneObjectViews.Dispatch.TryCreate(vm, out var view)` 创建继承自 `SceneObjectUI` 的节点：
- `EntityViewModel` → `EntityUI`（绑定 `HealthBar.ViewModel`、`PendingActionUI.ViewModel` 与 `PositionX`）；
- `PlainSceneObjectViewModel` → `null`（无视觉表现的纯逻辑物件不创建子节点）。

`GamePlayUI` 直接挂载独立的 `SceneCamera` 场景（[SceneCamera.tscn](../BabelRush/GUI/SceneCamera.tscn) / [SceneCamera.cs](../BabelRush/GUI/SceneCamera.cs)，继承 `Camera2D`，启用位置平滑），并将 `GamePlayViewModel.PlayerPosition` 单向绑定至 `Camera.TargetX`。`SceneCamera` 暴露导出的 `FollowOffset`（默认 `Vector2(200, 0)`，避免遮蔽 `Camera2D.Offset`）、`TargetX` 与 `ResetSnap()`，设置 `TargetX` 或修改 `FollowOffset` 时自动叠加偏移更新节点 `Position`；`GamePlayUI` 在 `Rebind()` / `Unbind()` 时调用 `ResetSnap()`，确保首次绑定或重绑后瞬移对齐而不从原位置滑入。

`EntityPendingActionUI` 挂载在 `EntityUI` 头顶，在 `ViewModel == null` 时自动隐藏；有值时绑定 `Progress`（`ProgressBar` 已预设 `[0, 1]`）、`Remaining` 与 `Action.Value` / `TypeID`。

注意 `HealthBar.cs` 中的绑定顺序：**必须先绑定 `MaxHP` 再绑定 `HP`**，因为 Godot `Range` 节点改 `MaxValue` 时不会重新推一次 `Value`，而设 `Value` 时会被当前 `MaxValue` 钳制。

### 3. 手牌区与打牌链路（`HandCardsUI`）

`HandCardsUI` 将集合绑定/生命周期留在 `HandCardsUI.cs`，将布局/Tween/指针交互拆在 `HandCardsUI.Presentation.cs`：

- **圆弧几何**：使用 `CardCenter` 零尺寸节点作为所有 `CardUI` 的父节点，利用 `Control.Rotation` 表示圆弧角度，`OffsetTransformPosition.y = -radius` 沿 `-y` 推到圆弧上，同时关闭 `OffsetTransformVisualOnly` 让 Godot 命中与视觉同步。悬停缩放使用 `OffsetTransformScale` 而非节点 `Scale`（否则会连带放大半径）。
- **动态悬停补偿**：`ComputeHoverLiftCorrection` 根据当前扇面与饱和扇面的高度差动态补足悬停牌抬升量，使不同手牌数量下被悬停牌的屏幕高度一致。
- **层序**：不使用 `ZIndex`，通过 `CardCenter.MoveChild` 按「前段正序、后段倒序、焦点牌最后」重排子节点顺序。
- **拖动、打出与回位**：
  - 拖过场景里的 `PlayThreshold`（`Marker2D`）后松手（且非焦点丢失/数据替换触发的取消），触发 `CardPlayRequested` 事件，经 `DataBinding.Binder.BindEvent` 转发给 `CardDeckViewModel.TryPlayCard(card)`；
  - 若打出未成功（如 AP 不足）或未过线松手，牌进入 `_returning` 状态飞回 `HandBasePosition`（飞行期间指针事件不改悬停），落位后由 `CardUnderPointer()` 按绘制从后往前命中并调用 `GetViewport().UpdateMouseCursorState()` 同步悬停。

### 4. 启动引导、主界面与内容包资产

- **自定义主循环启动引导（`BabelRushSceneTree`）**（[BabelRushSceneTree.cs](../BabelRush/Bootstrap/BabelRushSceneTree.cs)、[ContentsInfo.cs](../BabelRush/Bootstrap/ContentsInfo.cs)）：
  - `project.godot` 设置 `run/main_loop_type="BabelRushSceneTree"`，标注 `[GlobalClass]`，使主场景和任意单独启动的测试场景（如 `TestGamePlay.tscn` / `TestCard.tscn`）无需各自重复初始化。
  - Godot 在 `SceneTree._Initialize()` 之前已完成启动场景实例化并挂到 `Root`，但尚未触发 `_EnterTree()` / `_Ready()`。`_Initialize()` 会先将 `CurrentScene` 摘下暂存（若加载途中关窗则在 `_Finalize()` 手动 `Free()`），挂上 `LoadingUI`（[LoadingUI.cs](../BabelRush/GUI/Bootstrap/LoadingUI.cs)）并在后台线程执行 `ContentsLoaderManager.LoadPacksAsync(...)`（通过 `DirectProgress` + `Volatile` 写入最新进度快照供主线程 `_Process` 轮询）。
  - 后台加载完成后，在主线程调用 `DispatchManager.Initialize()`（确保内容包 DLL 内的 `[DispatchContainer]` 已加载），卸载 `LoadingUI` 并将暂存的启动场景挂回 `Root` 并设回 `CurrentScene`。
- **内置 `core` 内容包**：`Contents/core/` 纳入主仓库版控，承载 UI 通用本地化文本（`core:ui.*`）；其它内容包（如 `babelrush`）通过 `load_after = ["core"]` 保证在 `core` 之后加载。
- **主入口场景与页面分发（`Main` & `ScreenViews`）**（[Main.cs](../BabelRush/Main.cs)、[ScreenViews.cs](../BabelRush/GUI/ScreenViews.cs)）：
  - `project.godot` 设 `run/main_scene="res://Main.tscn"`。`Main` 仅持有 `CommonApp(new MainMenuAppState())`、`AppViewModel`、单向属性绑定 `_appViewModel.CurrentScreen → CurrentScreen` 与 `QuitRequested` 事件绑定，并在 `_Process(double delta)` 中统一驱动 `_appViewModel.Update(delta)`。
  - `ScreenViews` 标注 `[DispatchContainer]`，声明 `TypeDispatch<IScreenViewModel, Node>` 将 `MainMenuViewModel`、`GameStartSelectionViewModel`、`GamePlayViewModel`、`GamePlaySettlementViewModel` 分别映射到 `MainMenuUI`（[MainMenuUI.cs](../BabelRush/GUI/Menu/MainMenuUI.cs)）、`CharacterSelectUI`（[CharacterSelectUI.cs](../BabelRush/GUI/Menu/CharacterSelectUI.cs)，子组件为 [CharacterOptionButtonUI.cs](../BabelRush/GUI/Menu/Components/CharacterOptionButtonUI.cs) 与 [CharacterDetailUI.cs](../BabelRush/GUI/Menu/Components/CharacterDetailUI.cs)）、`GamePlayUI`（[GamePlayUI.cs](../BabelRush/GUI/GamePlayUI.cs)）与 `GamePlaySettlementUI`（[GamePlaySettlementUI.cs](../BabelRush/GUI/Menu/GamePlaySettlementUI.cs)）；全部页面按钮信号均经 `DataBinding.Binder.BindEvent` 直接绑定到各自 VM 的命令方法。
  - `GamePlayUI` 不再自行驱动 `_Process`，右上角 `AbandonButton` 点击直接绑定 `GamePlayViewModel.Abandon()`（绑定时显示、解绑时隐藏），并挂载独立 `Overlay`（`CanvasLayer`，`layer = 10`）与 `OverlayHost`，将 `GamePlayViewModel.CurrentOverlay` 经 `GamePlayOverlayViews.Dispatch`（[GamePlayOverlayViews.cs](../BabelRush/GUI/GamePlayOverlayViews.cs)）动态挂载/卸载（切空或 `Unbind()` 时 `RemoveChild` + `QueueFree`）。
  - `BattleSettlementOverlayUI`（[BattleSettlementOverlayUI.cs](../BabelRush/GUI/BattleSettlement/BattleSettlementOverlayUI.cs)）以全屏半透明遮罩阻断下方手牌与场景点击，并通过 `BattleRewardViews`（[BattleRewardViews.cs](../BabelRush/GUI/BattleSettlement/BattleRewardViews.cs)）的 `EntryDispatch` / `DetailDispatch` 在总览列表与多态奖励子界面间切换：子视图（如 `CardChoiceRewardUI` + `CardChoiceOptionUI`）的「跳过」保留奖励并返回总览，总览底部的「跳过」调用 `SkipAll()` 放弃全部未选奖励并关闭叠加层。`CardUI.tscn` 的 `Cost` 节点保持 `mouse_filter = 2` 以免拦截卡面点击。
  - `Main._ExitTree()` 严格按 **解除 `_binds` → `CurrentScreen = null`（触发旧视图 `RemoveChild`/`QueueFree` 与 `_ExitTree` 解绑）→ `_appViewModel.Dispose()` → `_app.Dispose()`** 顺序回收。
- `PckDataLoader`（`[AutoContentsLoader("/assets.pck")]`）：因 Godot `ProjectSettings.LoadResourcePack` 不支持直接从内存流加载，会先将流写入 Godot 临时文件再挂载。
- `I18nDataLoader`（`[AutoContentsLoader("/local")]`）：按 locale 子目录扫描 `translations/*.toml`（经 `TranslationLoader` 拍平后以 `<pack>:<key>` 注入 `TranslationServer`）与 `redirections/*.toml`（经 `L10nAssetRedirectionLoader` 写入 `AssetLoader` 重定向表）。
- `AssetLoader.Load<T>(path, key, extension, fallback)`：统一查找 `res://@assets/{NameSpace}/{path}/{Key}.{extension}`，并在查找前应用当前 `TranslationServer.GetLocale()` 的重定向。

### 5. 开发期测试场景

- `BabelRush/Test/TestGamePlay.tscn`：依赖 `BabelRushSceneTree` 前置完成内容包加载与 `DispatchManager.Initialize()`；在 `_Ready()` 中创建挂载 `ConstantEntityBehaviorTypes.PlayerAdvance` 的玩家实体、前方演示 `ActionGraphBehaviorType` 敌人及 `EnemyEncounterTriggerObject` 并绑定 `GamePlayUI`（展示「前进 + 镜头跟随 → 遇敌停步 → 击杀弹出战后结算叠加层 → 选牌/跳过/续行」），通过测试专用 `DemoCardChoiceLootTable` 在 `BattleStartedEvent` 挂入 3 选 1 与 3 选 2 两份卡牌奖励，提供按 `RegKey` 加牌与清空手牌测试按钮；在自身 `_Process` 中驱动 `_viewModel.Update(delta)`，并在 `_ExitTree()` 中先置空 `GamePlayUI.ViewModel` 再依次释放 VM 与 GamePlay。
- `BabelRush/Test/TestCard.tscn`：独立调参验证 `CardUI`、`CardActionUI` 与 `CardFeatureUI` 的试验场。

---

## 四、典型数据流

1. **属性变化（血量变化）**：
   改 `entity.Health.HP` → `CommonEntityHealth` 钳制并触发 `PropertyChanged("HP")`（以及 `Updated` → `EntityBase.DetermineAlive()`）→ `HealthBarViewModel` 经 `PropertyChangeReactor` 通知 `HP` 与 `HPRatio` → `BindingBridge` 更新 `HealthBar` 的 `ProgressBar.Value`。
2. **集合变化（物件加入场景）**：
   `scene.AddObject(obj)` → `_objects.Add` 发通知 → `SceneViewModel.Objects` 经 `SceneObjectViewModels.Dispatch` 创建对应 VM → `SceneUI.Add` 经 `SceneObjectViews.Dispatch` 实例化并挂载节点 → `GamePlay.EventBus.Publish(SceneObjectAddedToSceneEvent)`。
3. **打牌与伤害结算**：
   `HandCardsUI` 拖过 `PlayThreshold` 松手 → `CardPlayRequested` → `CardDeckViewModel.TryPlayCard` → `CardDirector.TryPlayCard` 校验并扣除 AP → `PlayCard` 执行 `ConstantEntityActionTypes.Attack` → `Battle` 查最近对手 → `DamageManager.TryApplyTo` 按 `Block → Shield → HP` 扣减 → 牌移入 `DiscardPile`（触发 `HandCardsUI.RemoveAt` 与补牌检查）。
4. **战斗进出**：
   敌人首次加入 `BattleSide.Enemy` → 落定列表与 `IsInBattle = true` → 发布 `BattleUnitJoinedEvent` → 发布 `BattleStartedEvent`。最后一个敌人离场或死亡移除时反向触发 `BattleUnitLeftEvent` → `BattleEndedEvent`。
5. **页面切换与单局结束结算**：
   `MainMenuUI` / `CharacterSelectUI` / `GamePlayUI` / `GamePlaySettlementUI` 按钮点击 → 经 `BindingBridge` 调用各自 VM 命令 → 驱动对应 `IAppState` 调用 `IApp.TransitionTo(...)`（单局结束则经 `RequestFinish` 在 `Update` 帧末触发 `IGamePlay.Finishing`，再由 `GamePlayAppState` 切向 `GamePlaySettlementAppState`）→ `AppViewModel.CurrentScreen` 经 `AppStateViewModels.Dispatch` 通知 `Main` 卸载旧视图并经 `ScreenViews.Dispatch` 挂载新视图 → `AppViewModel` 释放旧页面 VM → `CommonApp` 发布 `AppStateChangedEvent` 并释放旧状态（含旧 `IGamePlay`）。
6. **战斗结算与局内叠加层**：
   战斗以 `Victory` 结束且有掉落表时，`Battle` 经 `Defer` 在帧末触发 `BattleSettlement.OpenSettlement`（`CardChoiceLootTable` 即场创建 `ICard` 实例封装为 `CardChoiceReward`）→ `gamePlay.Overlays.TryOpen(BattleSettlement)` 压栈并发布 `GamePlayOverlayOpenedEvent`（由 `GamePlayOverlayMovementBlockLogic` 阻挡玩家移动）→ `GamePlayViewModel.CurrentOverlay` 经 `GamePlayOverlayViewModels.Dispatch` 创建 `BattleSettlementViewModel` → `GamePlayUI` 经 `GamePlayOverlayViews.Dispatch` 挂载 `BattleSettlementOverlayUI` → 玩家在总览与 `BattleRewardViews.DetailDispatch` 子界面间领取（多选替换保持在子界面）、子视图跳过回总览或总览 `SkipAll()` 清空 → `Overlays.TryClose` 解除移动阻挡、卸载 UI 并释放 VM。

---

## 五、当前未接线与已知边界

| 位置 | 当前现状 |
| --- | --- |
| `Battle` 的 Mvvm / UI | Core 已有 `Battle` 与全部战斗事件，尚未建立对应阵营/战斗状态 ViewModel 及 UI 节点（`BattleSettlement` 已通过局内叠加层接入） |
| `ILevel` 的 Mvvm / UI | Core 已有 `ILevel` / `LevelMap` / `IRoomDefinition` / `ILevelDefinition` 及房间进出与进度推进；尚无 `LevelViewModel` 与地图节点 UI |
| 关卡与房间内容数据 | `LevelDefinition.Registry` 只有 `PlaceHolderLevelDefinition`，关卡生成器与实装房间定义尚未实现 |
| `HealthBar` 护盾/格挡显示 | `HealthBarViewModel` 已暴露 `Shield`、`ShieldRatio`、`Block`，`HealthBar.cs` 目前仅绑定 `MaxHP` 与 `HP` |
| 牌堆、AP 与目标高亮 UI | 抽牌堆/弃牌堆视图、AP 视图、卡牌选中目标高亮 UI 尚未实现；`TestGamePlay` 手牌由测试按钮加入 |
| 自动化测试盲区 | Godot 侧的 `PckDataLoader` / `I18nDataLoader` / `TranslationLoader` / `AssetLoader` 及 `HandCardsUI` 交互均无自动化测试 |
| `CollectionWrapper.Collection` 约束 | 底层以源元素为 `NotifiableDictionary` 键，要求源集合无重复元素（`IScene.Objects` 为 set，当前天然满足） |
| 内容包加载约束 | `ContentsLoaderManager.LoadPacks` 为进程级一次性加载，失败后不复位状态；`.zip` 包需包含显式目录项以便 `ZipArchiveFileSystem` 识别 `/data`、`/local`、`/$assemblies` |
