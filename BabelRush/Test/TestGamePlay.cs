using System;
using System.Collections.Generic;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Behaviors.ActionGraph;
using BabelRushR.Core.Entity.Behaviors.Types;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;
using BabelRushR.Game.GUI;
using BabelRushR.Mvvm.ViewModels;

using Godot;

using KirisameY.Registration.Data;

namespace BabelRushR.Game.Test;

/// <summary>
///     开发期的启动场景：就地开一局游戏、包成 VM 交给 <see cref="GamePlayUI"/>，并负责它的释放。
/// </summary>
/// <remarks>
///     内容包加载与分发表初始化已由 <see cref="Bootstrap.BabelRushSceneTree"/> 统一前置完成；
///     右上角的控件只在本测试场景里直接操作 Core：按输入的 id 加一张牌、清空手牌。
/// </remarks>
public partial class TestGamePlay : Node
{
    private GamePlayUI? _gamePlayUI;
    private GamePlayViewModel? _viewModel;
    private CommonGamePlay? _gamePlay;

    private LineEdit CardIdInput => field ??= GetNode<LineEdit>("TestControls/Buttons/CardIdInput");
    private Button AddCardButton => field ??= GetNode<Button>("TestControls/Buttons/AddCardButton");
    private Button ClearHandButton => field ??= GetNode<Button>("TestControls/Buttons/ClearHandButton");

    public override void _Ready()
    {
        var player = new RecordEntityType(
            RegKey.From("core", "test_player"),
            30,
            ConstantEntityBehaviorTypes.PlayerAdvance).CreateEntity();
        _gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), player);

        _viewModel            = new GamePlayViewModel(_gamePlay);
        _gamePlayUI           = GetNode<GamePlayUI>("GamePlayUI");
        _gamePlayUI.ViewModel = _viewModel;
        // _gamePlay.EventBus.Subscribe<BattleStartedEvent>(_ => _gamePlay.Battle.AddLootTable(new DemoCardChoiceLootTable()));

        AddCardButton.Pressed   += AddCard;
        ClearHandButton.Pressed += ClearHand;

        // 走在 VM 建好之后：这条走的是集合绑定的增量 Add 分支，而不是绑定时的那次全量同步。
        var demoGraph = new ActionGraphBehaviorType(
            RegKey.From("core", "demo_enemy_ai"),
            "attack",
            Nodes:
            [
                new("attack", 2.5, new RecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack, 4), new FixedActionTransition("idle")),
                new("idle", 1.5, new RecordTypedEntityActionExpression(ConstantEntityActionTypes.Idle), new FixedActionTransition("attack")),
                new("heavy", 1.5, new RecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack, 8), new FixedActionTransition("idle"), Interruptible: false),
            ],
            Interrupts:
            [
                // ReSharper disable once RedundantArgumentDefaultValue
                new(new HpBelowCondition(Ratio: 0.5), "heavy", InterruptTriggerMode.Once),
            ]);

        {
            var enemyType = new RecordEntityType(RegKey.From("core", "demo_enemy"), 20, demoGraph);

            var enemyGroup = new EnemyGroupExpression(
                [new(new RecordTypedEntityExpression(enemyType), 0)],
                new RecordLootTableExpression(
                    new DemoCardChoiceLootTable(ConstantCardTypes.Strike),
                    new DemoCardChoiceLootTable(ConstantCardTypes.Defense)
                )
            );
            var groupObjs = enemyGroup.CreateObjects();
            var pos = 1200;
            foreach (var (obj, offset) in groupObjs)
            {
                obj.Position = pos + offset;
                _gamePlay.Scene.AddObject(obj);
            }
        }
        // enemy.Position = 600;
        // _gamePlay.Scene.AddObject(enemy);
        // var encounter = new EnemyEncounterTriggerObject([enemy], range: 200.0) { Position = enemy.Position };
        // _gamePlay.Scene.AddObject(encounter);
    }

    public override void _Process(double delta) => _viewModel?.Update(delta);

    public override void _ExitTree()
    {
        if (_gamePlayUI is not null) _gamePlayUI.ViewModel = null;
        _viewModel?.Dispose();
        _gamePlay?.Dispose();
    }

    private void AddCard()
    {
        if (_gamePlay is not { } gamePlay) return;

        var text = CardIdInput.Text.Trim();
        if (text.Length == 0) return;

        // 既能输入 "babelrush:strike"，也能只输入 "strike"：裸 key 按本测试包的命名空间补齐。
        var id = text.WithDefaultNameSpace("babelrush");
        if (id is null || !CardType.Registry.TryGetValue(id, out var cardType))
        {
            GD.PushWarning($"Card id not found: {id}");
            cardType = PlaceHolderCardType.Instance;
        }

        gamePlay.PlayerState.CardDeck.AddCard(cardType.CreateCard(), CardPile.Hand);
    }

    private void ClearHand()
    {
        var c = _gamePlay?.PlayerState.CardDeck.HandPile.Count ?? 0;
        for (int i = c - 1; i >= 0; i--)
        {
            _gamePlay?.PlayerState.CardDeck.RemoveCard(CardPile.Hand, i, out _);
        }
    }

    private sealed class DemoCardChoiceLootTable(ICardType cardType) : ILootTable
    {
        public RegKey ID => RegKey.From("core", "demo_battle_rewards");

        public IEnumerable<IReward> GenerateRewards(IGamePlay gamePlay)
        {
            yield return new CardChoiceReward([cardType.CreateCard(), cardType.CreateCard(), PlaceHolderCardType.Instance.CreateCard()], 1);
            yield return new CardChoiceReward([cardType.CreateCard(), PlaceHolderCardType.Instance.CreateCard(), cardType.CreateCard()], 2);
        }
    }
}