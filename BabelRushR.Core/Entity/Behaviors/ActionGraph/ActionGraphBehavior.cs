using System.Collections.Immutable;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Entity.Actions;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

internal sealed class ActionGraphBehavior(BakedActionGraph graph) : IEntityBehavior
{
    private static readonly RegKey RandomScope = RegKey.From("core", "entity.action_graph");

    private readonly Dictionary<string, int> _sequenceCursors = new(StringComparer.Ordinal);
    private readonly bool[] _hasTriggered = new bool[graph.RuleCount];
    private readonly bool[] _lastConditionResult = new bool[graph.RuleCount];
    private readonly double[] _cooldownRemaining = new double[graph.RuleCount];

    private bool _inBattle;
    private bool _started;
    private bool _stopped;
    private BakedActionGraphNode? _currentNode;
    private EntityPendingAction? _activePending;
    private int _actionCount;
    private double _battleElapsed;
    private string? _consecutiveNodeId;
    private int _consecutiveCount;

    public void Update(IEntity entity, double delta)
    {
        if (entity.Scene?.GamePlay is not { } gamePlay) return;

        if (graph.OnlyInBattle)
        {
            var inBattle = gamePlay.Battle.GetSideOf(entity) is not BattleSide.None;
            if (!inBattle)
            {
                if (_inBattle)
                {
                    if (_activePending is not null && ReferenceEquals(entity.PendingAction, _activePending))
                        entity.PendingAction = null;
                    _activePending = null;
                    _inBattle = false;
                    if (graph.ResetOnLeaveBattle) ResetState();
                }
                return;
            }
            _inBattle = true;
        }

        if (double.IsFinite(delta) && delta > 0)
        {
            _battleElapsed += delta;
            for (var i = 0; i < _cooldownRemaining.Length; i++)
            {
                if (_cooldownRemaining[i] > 0)
                    _cooldownRemaining[i] = Math.Max(0, _cooldownRemaining[i] - delta);
            }
        }

        if (_stopped) return;

        if (!_started)
        {
            _started = true;
            EnterNode(entity, graph.EntryNode);
            TryEvaluateInterrupts(gamePlay, entity, allowTrigger: true);
            return;
        }

        var current = _currentNode!;
        var active = _activePending;

        if (active is { State: PendingActionState.Pending } && ReferenceEquals(entity.PendingAction, active))
        {
            TryEvaluateInterrupts(gamePlay, entity, allowTrigger: true);
            return;
        }

        if (active is { State: PendingActionState.Executed })
        {
            _actionCount++;
            RecordNodeExecuted(current.Id);
            AdvanceFromCurrent(gamePlay, entity, current);
            return;
        }

        // 外部取消：若外力同时塞入了新行动则礼让不覆盖，否则沿 Next 恢复且不计入正常完成次数。
        if (entity.PendingAction is not null)
        {
            TryEvaluateInterrupts(gamePlay, entity, allowTrigger: false);
            return;
        }

        AdvanceFromCurrent(gamePlay, entity, current);
    }

    private void AdvanceFromCurrent(IGamePlay gamePlay, IEntity entity, BakedActionGraphNode current)
    {
        var ctx = CreateEvalContext(gamePlay, entity, current.Id);
        var nextId = current.Next.SelectNext(ctx);
        if (nextId is null)
        {
            _stopped = true;
            _activePending = null;
            return;
        }

        EnterNode(entity, graph.Nodes[nextId]);
        TryEvaluateInterrupts(gamePlay, entity, allowTrigger: true);
    }

    private void EnterNode(IEntity entity, BakedActionGraphNode node)
    {
        _currentNode = node;
        var pending = EntityPendingAction.Create(node.ActionType, node.Duration, node.ActionValue);
        _activePending = pending;
        entity.PendingAction = pending;
    }

    private void RecordNodeExecuted(string nodeId)
    {
        if (string.Equals(_consecutiveNodeId, nodeId, StringComparison.Ordinal))
        {
            _consecutiveCount++;
        }
        else
        {
            _consecutiveNodeId = nodeId;
            _consecutiveCount = 1;
        }
    }

    private void TryEvaluateInterrupts(IGamePlay gamePlay, IEntity entity, bool allowTrigger)
    {
        if (_currentNode is not { } node) return;

        var ctx = CreateEvalContext(gamePlay, entity, node.Id);
        BakedInterruptRule? winner = null;

        // 三段式无数字优先级：一般局部 -> 全局（仅当 Interruptible）-> 后置局部。
        // 即使已有 winner 仍继续评估后续规则，确保 Edge 规则不会漏记上升沿状态。
        EvaluateSegment(node.BeforeGlobalInterrupts, node.Id, ctx, allowTrigger, ref winner);
        if (node.Interruptible)
            EvaluateSegment(graph.GlobalInterrupts, node.Id, ctx, allowTrigger, ref winner);
        EvaluateSegment(node.AfterGlobalInterrupts, node.Id, ctx, allowTrigger, ref winner);

        if (winner is null) return;

        _hasTriggered[winner.Index] = true;
        if (winner.TriggerMode is InterruptTriggerMode.Cooldown)
            _cooldownRemaining[winner.Index] = winner.Cooldown;

        EnterNode(entity, graph.Nodes[winner.Target]);
    }

    private void EvaluateSegment(
        ImmutableArray<BakedInterruptRule> rules,
        string currentNodeId,
        ActionGraphEvalContext ctx,
        bool allowTrigger,
        ref BakedInterruptRule? winner)
    {
        foreach (var rule in rules)
        {
            var matched = rule.When.Evaluate(ctx);
            var wasMatched = _lastConditionResult[rule.Index];
            _lastConditionResult[rule.Index] = matched;

            if (!allowTrigger || winner is not null || !matched) continue;
            if (!rule.AllowSelfRetrigger && string.Equals(rule.Target, currentNodeId, StringComparison.Ordinal)) continue;

            var canTrigger = rule.TriggerMode switch
            {
                InterruptTriggerMode.Once     => !_hasTriggered[rule.Index],
                InterruptTriggerMode.Edge     => !wasMatched,
                InterruptTriggerMode.Cooldown => _cooldownRemaining[rule.Index] <= 0,
                _                             => false
            };

            if (canTrigger) winner = rule;
        }
    }

    private ActionGraphEvalContext CreateEvalContext(IGamePlay gamePlay, IEntity entity, string nodeId) => new(
        gamePlay,
        entity,
        nodeId,
        _actionCount,
        _battleElapsed,
        _consecutiveNodeId,
        _consecutiveCount,
        () => _sequenceCursors.GetValueOrDefault(nodeId, 0),
        value => _sequenceCursors[nodeId] = value,
        gamePlay.Randoms.GetRandomizer(RandomScope));

    private void ResetState()
    {
        _started = false;
        _stopped = false;
        _currentNode = null;
        _activePending = null;
        _actionCount = 0;
        _battleElapsed = 0;
        _consecutiveNodeId = null;
        _consecutiveCount = 0;
        _sequenceCursors.Clear();
        Array.Clear(_hasTriggered);
        Array.Clear(_lastConditionResult);
        Array.Clear(_cooldownRemaining);
    }
}
