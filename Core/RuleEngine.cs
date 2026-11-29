using System.Collections.Generic;

namespace FlaskHelper;

public sealed class Rule
{
    public bool Enabled { get; set; }
    public string Name { get; set; } = "";
    public List<string> TriggerIds { get; set; } = new();
    public RuleAction Action { get; set; }
    public FlaskKind Kind { get; set; }
    public bool IgnoreActiveBuff { get; set; }
    public int MinMsSinceThisRule { get; set; }
    public bool RespectReservedUses { get; set; } = true;
    public bool SkipInBossMode { get; set; }
}

public sealed class FlaskDecision
{
    public int? Slot { get; init; }
    public int? RuleIndex { get; init; }
    public string RuleName { get; init; }
    public IReadOnlyList<string> HeldReasons { get; init; } = System.Array.Empty<string>();
}

public static class RuleEngine
{
    public static FlaskDecision DecideFlask(PlayerSnapshot snapshot, IReadOnlyList<TriggerInstance> triggers,
        IReadOnlyList<Rule> rules, IReadOnlyList<SlotView> slots, UsageView usage, long nowMs,
        IReadOnlyList<long> lastUseMs, IReadOnlyList<long> lastFireMs, bool bossMode,
        IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
    {
        var held = new List<string>();
        if (snapshot == null || rules == null)
            return new FlaskDecision { HeldReasons = held };

        var triggerMap = BuildTriggerMap(triggers);

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            if (rule == null || !rule.Enabled)
                continue;

            if (RuleActionMap.IsSafetyAction(rule.Action))
                continue;

            if (rule.SkipInBossMode && bossMode)
                continue;

            if (!TriggersHold(rule, triggerMap, snapshot, debuffMaps))
                continue;

            if (OnRuleCooldown(rule, i, nowMs, lastFireMs))
                continue;

            var candidates = FlaskMatcher.Candidates(rule.Action, rule.Kind, snapshot, slots, usage, nowMs,
                lastUseMs, rule.IgnoreActiveBuff, rule.RespectReservedUses);

            if (candidates.Count == 0)
            {
                held.Add(rule.Name + ": no usable flask");
                continue;
            }

            return new FlaskDecision { Slot = candidates[0].Slot, RuleIndex = i, RuleName = rule.Name, HeldReasons = held };
        }

        return new FlaskDecision { HeldReasons = held };
    }

    internal static Dictionary<string, TriggerInstance> BuildTriggerMap(IReadOnlyList<TriggerInstance> triggers)
    {
        var map = new Dictionary<string, TriggerInstance>();
        if (triggers == null)
            return map;

        for (var i = 0; i < triggers.Count; i++)
        {
            var trigger = triggers[i];
            if (trigger == null || string.IsNullOrEmpty(trigger.Id) || map.ContainsKey(trigger.Id))
                continue;

            map[trigger.Id] = trigger;
        }

        return map;
    }

    internal static bool TriggersHold(Rule rule, Dictionary<string, TriggerInstance> triggerMap,
        PlayerSnapshot snapshot, IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
    {
        if (rule.TriggerIds == null || rule.TriggerIds.Count == 0)
            return false;

        for (var i = 0; i < rule.TriggerIds.Count; i++)
        {
            if (!triggerMap.TryGetValue(rule.TriggerIds[i], out var trigger))
                return false;

            if (!TriggerEvaluator.IsMet(trigger, snapshot, debuffMaps))
                return false;
        }

        return true;
    }

    private static bool OnRuleCooldown(Rule rule, int ruleIndex, long nowMs, IReadOnlyList<long> lastFireMs)
    {
        if (rule.MinMsSinceThisRule <= 0 || lastFireMs == null || ruleIndex >= lastFireMs.Count)
            return false;

        return nowMs - lastFireMs[ruleIndex] < rule.MinMsSinceThisRule;
    }
}
