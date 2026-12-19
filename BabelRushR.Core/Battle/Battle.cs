using System.Collections.Immutable;
using System.Runtime.CompilerServices;

using BabelRushR.Core.Common;
using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Battle;

public sealed class Battle : ObservableObject
{
    private readonly IGamePlay _gamePlay;
    private readonly NotifiableList<IEntity> _allies = [];
    private readonly NotifiableList<IEntity> _enemies = [];
    private readonly NotifiableList<ILootTable> _lootTables = [];
    private readonly Dictionary<IEntity, BattleSide> _sides = [];

    public Battle(IGamePlay gamePlay)
    {
        _gamePlay = gamePlay;
        gamePlay.EventBus.Subscribe<SceneObjectRemovedFromSceneEvent>(OnSceneObjectRemovedFromScene);
        gamePlay.EventBus.Subscribe<GamePlaySceneReplacedEvent>(OnSceneReplaced);
    }

    public IReadOnlyNotifiableList<IEntity> Allies => field ??= _allies.AsReadOnlyNotifiableList();

    public IReadOnlyNotifiableList<IEntity> Enemies => field ??= _enemies.AsReadOnlyNotifiableList();

    public IReadOnlyNotifiableList<ILootTable> LootTables => field ??= _lootTables.AsReadOnlyNotifiableList();

    public void AddLootTable(ILootTable lootTable) => _lootTables.Add(lootTable);

    public void AddLootTables(IEnumerable<ILootTable> lootTables)
    {
        foreach (var lootTable in lootTables)
            _lootTables.Add(lootTable);
    }

    // 与 EntityBase.IsAlive 同样的写法：派生值，只在真正翻转时补一次属性通知。
    public bool IsInBattle => _enemies.Count > 0;

    public BattleSide GetSideOf(IEntity unit) => _sides.GetValueOrDefault(unit, BattleSide.None);

    public IReadOnlyList<IEntity>? GetSideEntities(BattleSide side) => side switch
    {
        BattleSide.Ally  => Allies,
        BattleSide.Enemy => Enemies,
        _                => null,
    };

    public bool TryJoinBattle(IEntity unit, BattleSide side)
    {
        if (side is BattleSide.None) return false;
        // 同一个实体同时只能属于一方；换边要先离开再加入。
        if (_sides.ContainsKey(unit)) return false;
        // 参战单位必须在当前的场景里，否则「离开场景自动退出」会留下对不上的状态。
        if (!_gamePlay.Scene.Objects.Contains(unit)) return false;

        UnitsOf(side).Add(unit);
        _sides.Add(unit, side);

        var started = side is BattleSide.Enemy && _enemies.Count == 1;
        if (started) OnPropertyChanged(nameof(IsInBattle));

        // 先报成员变化，再报状态翻转；两者都已落定，这里只是因果顺序。
        _gamePlay.EventBus.Publish(new BattleUnitJoinedEvent(unit, side));
        if (started) _gamePlay.EventBus.Publish(new BattleStartedEvent());
        return true;
    }

    public bool TryJoinBattle(IEnumerable<IEntity> units, BattleSide side)
    {
        if (side is BattleSide.None) return false;

        List<IEntity> joined = [];
        foreach (var unit in units)
        {
            if (_sides.ContainsKey(unit) || !_gamePlay.Scene.Objects.Contains(unit)) continue;
            _sides.Add(unit, side);
            joined.Add(unit);
        }

        if (joined.Count == 0) return false;

        var wasEmpty = _enemies.Count == 0;
        var list = UnitsOf(side);
        foreach (var unit in joined) list.Add(unit);

        var started = side is BattleSide.Enemy && wasEmpty;
        if (started) OnPropertyChanged(nameof(IsInBattle));

        foreach (var unit in joined)
            _gamePlay.EventBus.Publish(new BattleUnitJoinedEvent(unit, side));
        if (started) _gamePlay.EventBus.Publish(new BattleStartedEvent());
        return true;
    }

    public bool TryLeaveBattle(IEntity unit, BattleEndReason endReason = BattleEndReason.Aborted) =>
        TryLeaveBattleCore(unit, endReason);

    private bool TryLeaveBattleCore(IEntity unit, BattleEndReason endReason)
    {
        if (!_sides.Remove(unit, out var side)) return false;

        UnitsOf(side).Remove(unit);

        var ended = side is BattleSide.Enemy && _enemies.Count == 0;
        ImmutableArray<ILootTable> endedLootTables = [];
        if (ended)
        {
            endedLootTables = [.. _lootTables];
            _lootTables.Clear();
            OnPropertyChanged(nameof(IsInBattle));
        }

        _gamePlay.EventBus.Publish(new BattleUnitLeftEvent(unit, side));
        if (ended)
        {
            _gamePlay.EventBus.Publish(new BattleEndedEvent(endReason));
            if (endReason is BattleEndReason.Victory && endedLootTables.Length > 0)
                _gamePlay.BattleSettlement.Schedule(endedLootTables);
        }
        return true;
    }


    private NotifiableList<IEntity> UnitsOf(BattleSide side) => side switch
    {
        BattleSide.Ally  => _allies,
        BattleSide.Enemy => _enemies,
        _                => throw new ArgumentOutOfRangeException(nameof(side), side, null),
    };


    #region Event Handlers

    private void OnSceneObjectRemovedFromScene(SceneObjectRemovedFromSceneEvent e)
    {
        if (e.Object is not IEntity entity) return;
        var reason = !entity.IsAlive ? BattleEndReason.Victory : BattleEndReason.Aborted;
        _gamePlay.Defer(() =>
        {
            if (!_gamePlay.Scene.Objects.Contains(entity))
                TryLeaveBattleCore(entity, reason);
        });
    }

    private void OnSceneReplaced(GamePlaySceneReplacedEvent e)
    {
        _gamePlay.Defer(() =>
        {
            // 先我方后敌方：最后一个敌人离开时两边都已清空，BattleEndedEvent 的终态才一致；
            // 只驱逐当前已不在活动场景中的旧成员，避免误伤新场景已加入的单位。
            IEntity[] units =
            [
                .. _allies.Where(u => u.Scene != _gamePlay.Scene),
                .. _enemies.Where(u => u.Scene != _gamePlay.Scene),
            ];
            foreach (var unit in units) TryLeaveBattleCore(unit, BattleEndReason.Aborted);
        });
    }

    #endregion
}

public static class BattleAttachment
{
    private static readonly ConditionalWeakTable<IGamePlay, Battle> _cache = [];

    extension(IGamePlay gamePlay)
    {
        public Battle Battle => _cache.GetOrAdd(gamePlay, play => new(play));
    }
}