using System.Collections.Generic;

namespace FlaskHelper;

public sealed class SafetyView
{
    public bool Armed { get; init; }
    public bool DryRun { get; init; }
    public long AreaEnteredMs { get; init; }
    public long GraceMs { get; init; }
    public bool InPeacefulArea { get; init; }
    public bool IsLoading { get; init; }
}

public sealed class SafetyDecision
{
    public bool Fire { get; init; }
    public RuleAction Action { get; init; }
    public string RuleName { get; init; }
    public string Detail { get; init; }
}

public static class SafetyEngine
{
    public static SafetyDecision Evaluate(PlayerSnapshot snapshot, IReadOnlyList<TriggerInstance> triggers,
        IReadOnlyList<Rule> rules, SafetyView view, long nowMs,
        IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
    {
        var none = new SafetyDecision();
        if (snapshot == null || view == null || rules == null)
            return none;

        if (!view.Armed || view.InPeacefulArea || view.IsLoading)
            return none;

        if (snapshot.Health.IsDead)
            return none;

        if (nowMs - view.AreaEnteredMs < view.GraceMs)
            return none;

        var triggerMap = RuleEngine.BuildTriggerMap(triggers);

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            if (rule == null || !rule.Enabled || !RuleActionMap.IsSafetyAction(rule.Action))
                continue;

            if (!RuleEngine.TriggersHold(rule, triggerMap, snapshot, debuffMaps))
                continue;

            return new SafetyDecision
            {
                Fire = true,
                Action = rule.Action,
                RuleName = rule.Name,
                Detail = "life " + snapshot.Health.LifePercent.ToString("0.0") + "%"
            };
        }

        return none;
    }
}
