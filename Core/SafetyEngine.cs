using System.Collections.Generic;

namespace FlaskHelper;

/// <summary>
/// One logout rule, checked every frame: the same condition list as a flask card, with a quit action.
/// </summary>
public sealed class SafetyRuleState
{
    public bool Enabled { get; init; }
    public bool MatchAny { get; init; }
    public SafetyAction Action { get; init; }
    public IReadOnlyList<TriggerInstance> Conditions { get; init; } = System.Array.Empty<TriggerInstance>();
}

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
    public SafetyAction Action { get; init; }
    public string RuleName { get; init; }
    public string Detail { get; init; }
}

public static class SafetyEngine
{
    public static SafetyDecision Evaluate(PlayerSnapshot snapshot, IReadOnlyList<SafetyRuleState> rules,
        SafetyView view, long nowMs, IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
    {
        var none = new SafetyDecision();
        if (snapshot == null || view == null || rules == null)
            return none;

        if (!view.Armed || view.InPeacefulArea || view.IsLoading)
            return none;

        if (!snapshot.HasReading || snapshot.Health.IsDead)
            return none;

        if (nowMs - view.AreaEnteredMs < view.GraceMs)
            return none;

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            if (rule == null || !rule.Enabled)
                continue;

            if (!FlaskBarEngine.ConditionsHold(rule.Conditions, rule.MatchAny, snapshot, debuffMaps))
                continue;

            return new SafetyDecision
            {
                Fire = true,
                Action = rule.Action,
                RuleName = "safety rule " + (i + 1),
                Detail = "life " + snapshot.Health.Life + "/" + snapshot.Health.MaxLife
                         + " (" + snapshot.Health.LifePercent.ToString("0.0") + "%)"
            };
        }

        return none;
    }
}
