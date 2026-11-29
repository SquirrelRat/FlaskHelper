using System.Collections.Generic;

namespace FlaskHelper;

/// <summary>
/// One flask slot as the engine sees it: the user's choices for that slot, with the conditions inline.
/// </summary>
public sealed class SlotState
{
    public bool Enabled { get; init; }
    public bool SkipInBossMode { get; init; }
    public bool MatchAny { get; init; }
    public int ReservedUses { get; init; }
    public IReadOnlyList<TriggerInstance> Conditions { get; init; } = System.Array.Empty<TriggerInstance>();
}

public sealed class BarDecision
{
    public int? Slot { get; init; }
    public string Detail { get; init; }
    public IReadOnlyList<string> Held { get; init; } = System.Array.Empty<string>();
}

/// <summary>
/// The whole flask lane: slot order is priority, so the first usable flask in the bar fires.
/// </summary>
public static class FlaskBarEngine
{
    public static BarDecision Decide(IReadOnlyList<FlaskView> flasks, IReadOnlyList<SlotState> slots,
        PlayerSnapshot snapshot, UsageView usage, long nowMs, IReadOnlyList<long> lastUseMs, bool bossMode,
        IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
    {
        var held = new List<string>();
        if (flasks == null || slots == null || snapshot == null)
            return new BarDecision { Held = held };

        for (var slot = 0; slot < slots.Count; slot++)
        {
            var state = slots[slot];
            if (state == null || !state.Enabled)
                continue;

            if (state.Conditions == null || state.Conditions.Count == 0)
                continue;

            if (state.SkipInBossMode && bossMode)
            {
                held.Add(slot + ": boss mode");
                continue;
            }

            var flask = FindFlask(flasks, slot);
            if (!flask.HasValue)
            {
                held.Add(slot + ": empty");
                continue;
            }

            if (!ConditionsHold(state, snapshot, debuffMaps))
                continue;

            if (flask.Value.UsesLeft <= state.ReservedUses)
            {
                held.Add(slot + ": no charges");
                continue;
            }

            if (usage.MinMsBetweenUses > 0 && lastUseMs != null && slot < lastUseMs.Count
                && nowMs - lastUseMs[slot] < usage.MinMsBetweenUses)
            {
                held.Add(slot + ": cooldown");
                continue;
            }

            if (EffectActive(flask.Value, snapshot, usage))
            {
                held.Add(slot + ": effect active");
                continue;
            }

            return new BarDecision { Slot = slot, Detail = ConditionsDetail(state), Held = held };
        }

        return new BarDecision { Held = held };
    }

    public static bool ConditionsHold(SlotState state, PlayerSnapshot snapshot,
        IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
        => ConditionsHold(state.Conditions, state.MatchAny, snapshot, debuffMaps);

    public static bool ConditionsHold(IReadOnlyList<TriggerInstance> conditions, bool matchAny, PlayerSnapshot snapshot,
        IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
    {
        if (conditions == null || conditions.Count == 0)
            return false;

        var any = false;
        for (var i = 0; i < conditions.Count; i++)
        {
            var condition = conditions[i];
            if (condition == null || !condition.Enabled)
                continue;

            any = true;
            var met = TriggerEvaluator.IsMet(condition, snapshot, debuffMaps);
            if (matchAny && met)
                return true;

            if (!matchAny && !met)
                return false;
        }

        // An all-of group with only disabled rows has nothing to say; an any-of group with none either.
        return matchAny ? false : any;
    }

    private static FlaskView? FindFlask(IReadOnlyList<FlaskView> flasks, int slot)
    {
        for (var i = 0; i < flasks.Count; i++)
        {
            if (flasks[i].Slot == slot)
                return flasks[i];
        }

        return null;
    }

    private static bool EffectActive(FlaskView flask, PlayerSnapshot snapshot, UsageView usage)
    {
        if (!usage.DontUseWhileActive)
            return false;

        if (!BuffActive(snapshot, flask.Buff1) && !BuffActive(snapshot, flask.Buff2))
            return false;

        // An instant flask may still be used for emergency recovery while its effect runs.
        return !(usage.InstantOverride && flask.Instant);
    }

    private static bool BuffActive(PlayerSnapshot snapshot, string buff)
    {
        if (string.IsNullOrEmpty(buff) || snapshot.Buffs == null)
            return false;

        var buffs = snapshot.Buffs;
        for (var i = 0; i < buffs.Count; i++)
        {
            if (buffs[i] == buff)
                return true;
        }

        return false;
    }

    private static string ConditionsDetail(SlotState state)
    {
        if (state.Conditions == null || state.Conditions.Count == 0)
            return "";

        var join = state.MatchAny ? " or " : " and ";
        var parts = new string[state.Conditions.Count];
        for (var i = 0; i < state.Conditions.Count; i++)
            parts[i] = TriggerLabels.Label(state.Conditions[i]);

        return string.Join(join, parts);
    }
}
