namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

public enum InterruptTriggerMode
{
    Once,
    Edge,
    Cooldown
}

public sealed record GlobalInterruptRule(
    IActionCondition When,
    string Target,
    InterruptTriggerMode TriggerMode = InterruptTriggerMode.Once,
    double Cooldown = 0,
    bool AllowSelfRetrigger = false);

public sealed record NodeInterruptRule(
    IActionCondition When,
    string Target,
    InterruptTriggerMode TriggerMode = InterruptTriggerMode.Once,
    double Cooldown = 0,
    bool AllowSelfRetrigger = false,
    bool AfterGlobal = false);
