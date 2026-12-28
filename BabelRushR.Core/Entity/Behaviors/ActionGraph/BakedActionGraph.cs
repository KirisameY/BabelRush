using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.EntityAction;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

public sealed record BakedInterruptRule(
    int Index,
    IActionCondition When,
    string Target,
    InterruptTriggerMode TriggerMode,
    double Cooldown,
    bool AllowSelfRetrigger);

public sealed record BakedActionGraphNode(
    string Id,
    double Duration,
    IEntityActionExpression Action,
    IActionTransition Next,
    ImmutableArray<BakedInterruptRule> BeforeGlobalInterrupts,
    ImmutableArray<BakedInterruptRule> AfterGlobalInterrupts,
    bool Interruptible);

public sealed record BakedActionGraph(
    ActionGraphBehaviorType Source,
    RegKey ID,
    string Entry,
    FrozenDictionary<string, BakedActionGraphNode> Nodes,
    ImmutableArray<BakedInterruptRule> GlobalInterrupts,
    int RuleCount)
{
    public BakedActionGraphNode EntryNode => Nodes[Entry];

    public static BakedActionGraph Bake(ActionGraphBehaviorType definition)
    {
        if (definition.Nodes.Count == 0)
            throw new InvalidOperationException($"ActionGraph '{definition.ID}' must define at least one node.");

        var nodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in definition.Nodes)
        {
            if (string.IsNullOrWhiteSpace(node.Id))
                throw new InvalidOperationException($"ActionGraph '{definition.ID}' contains a node with an empty id.");
            if (!nodeIds.Add(node.Id))
                throw new InvalidOperationException($"ActionGraph '{definition.ID}' contains duplicate node id '{node.Id}'.");
            if (!double.IsFinite(node.Duration) || node.Duration < 0)
                throw new InvalidOperationException($"ActionGraph '{definition.ID}' node '{node.Id}' has invalid duration {node.Duration}.");
        }

        if (!nodeIds.Contains(definition.Entry))
            throw new InvalidOperationException($"ActionGraph '{definition.ID}' entry node '{definition.Entry}' does not exist.");

        var nextRuleIndex = 0;

        BakedInterruptRule BakeRule(
            string ownerLabel,
            IActionCondition when,
            string target,
            InterruptTriggerMode triggerMode,
            double cooldown,
            bool allowSelfRetrigger)
        {
            if (!nodeIds.Contains(target))
                throw new InvalidOperationException($"ActionGraph '{definition.ID}' interrupt on {ownerLabel} targets unknown node '{target}'.");
            if (triggerMode is InterruptTriggerMode.Cooldown && (!double.IsFinite(cooldown) || cooldown < 0))
                throw new InvalidOperationException($"ActionGraph '{definition.ID}' interrupt on {ownerLabel} has invalid cooldown {cooldown}.");
            return new BakedInterruptRule(nextRuleIndex++, when, target, triggerMode, cooldown, allowSelfRetrigger);
        }

        var globalRules = definition.Interrupts
                                    .Select(r => BakeRule("graph", r.When, r.Target, r.TriggerMode, r.Cooldown, r.AllowSelfRetrigger))
                                    .ToImmutableArray();

        var bakedNodes = new Dictionary<string, BakedActionGraphNode>(definition.Nodes.Count, StringComparer.Ordinal);
        foreach (var node in definition.Nodes)
        {
            ValidateTransition(definition.ID, node.Id, node.Next, nodeIds);

            var beforeGlobal = node.Interrupts
                                   .Where(r => !r.AfterGlobal)
                                   .Select(r => BakeRule($"node '{node.Id}'", r.When, r.Target, r.TriggerMode, r.Cooldown, r.AllowSelfRetrigger))
                                   .ToImmutableArray();
            var afterGlobal = node.Interrupts
                                  .Where(r => r.AfterGlobal)
                                  .Select(r => BakeRule($"node '{node.Id}'", r.When, r.Target, r.TriggerMode, r.Cooldown, r.AllowSelfRetrigger))
                                  .ToImmutableArray();

            var action = node.Action is DelayedRecordTypedEntityActionExpression delayed
                ? delayed.Resolve()
                : node.Action;
            bakedNodes[node.Id] = new BakedActionGraphNode(
                node.Id,
                node.Duration,
                action,
                node.Next,
                beforeGlobal,
                afterGlobal,
                node.Interruptible);
        }

        return new BakedActionGraph(
            definition,
            definition.ID,
            definition.Entry,
            bakedNodes.ToFrozenDictionary(StringComparer.Ordinal),
            globalRules,
            nextRuleIndex);
    }

    private static void ValidateTransition(RegKey graphId, string nodeId, IActionTransition transition, HashSet<string> nodeIds)
    {
        foreach (var target in transition.ReferencedNodeIds)
        {
            if (!nodeIds.Contains(target))
                throw new InvalidOperationException($"ActionGraph '{graphId}' node '{nodeId}' transitions to unknown node '{target}'.");
        }

        if (transition is WeightedRandomActionTransition weighted)
        {
            if (weighted.Choices.Count == 0)
                throw new InvalidOperationException($"ActionGraph '{graphId}' node '{nodeId}' has an empty weighted_random transition.");
            foreach (var choice in weighted.Choices)
            {
                if (!double.IsFinite(choice.Weight) || choice.Weight <= 0)
                    throw new InvalidOperationException($"ActionGraph '{graphId}' node '{nodeId}' has non-positive weight {choice.Weight} for target '{choice.Target}'.");
            }
            if (weighted.MaxConsecutive is <= 0)
                throw new InvalidOperationException($"ActionGraph '{graphId}' node '{nodeId}' has invalid max_consecutive {weighted.MaxConsecutive}.");
        }
    }
}
