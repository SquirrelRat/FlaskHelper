using System.Collections.Generic;

namespace FlaskHelper;

public static class RuleActionMap
{
    private static readonly Dictionary<RuleAction, FlaskActions> Primary = new()
    {
        [RuleAction.UseLife] = FlaskActions.Life,
        [RuleAction.UseMana] = FlaskActions.Mana,
        [RuleAction.UseHybrid] = FlaskActions.Hybrid,
        [RuleAction.UseDefense] = FlaskActions.Defense,
        [RuleAction.UseOffense] = FlaskActions.Offense,
        [RuleAction.UseSpeedrun] = FlaskActions.Speedrun,
        [RuleAction.UseSilver] = FlaskActions.OffenseAndSpeedrun,
        [RuleAction.UsePoisonImmune] = FlaskActions.PoisonImmune,
        [RuleAction.UseFreezeImmune] = FlaskActions.FreezeImmune,
        [RuleAction.UseIgniteImmune] = FlaskActions.IgniteImmune,
        [RuleAction.UseShockImmune] = FlaskActions.ShockImmune,
        [RuleAction.UseBleedImmune] = FlaskActions.BleedImmune,
        [RuleAction.UseCurseImmune] = FlaskActions.CurseImmune
    };

    private static readonly Dictionary<RuleAction, FlaskActions[]> Roles = new()
    {
        [RuleAction.UseLife] = new[] { FlaskActions.Life, FlaskActions.Hybrid },
        [RuleAction.UseMana] = new[] { FlaskActions.Mana, FlaskActions.Hybrid },
        [RuleAction.UseHybrid] = new[] { FlaskActions.Hybrid },
        [RuleAction.UseDefense] = new[] { FlaskActions.Defense },
        [RuleAction.UseOffense] = new[] { FlaskActions.Offense, FlaskActions.OffenseAndSpeedrun },
        [RuleAction.UseSpeedrun] = new[] { FlaskActions.Speedrun },
        [RuleAction.UseSilver] = new[] { FlaskActions.OffenseAndSpeedrun },
        [RuleAction.UsePoisonImmune] = new[] { FlaskActions.PoisonImmune },
        [RuleAction.UseFreezeImmune] = new[] { FlaskActions.FreezeImmune },
        [RuleAction.UseIgniteImmune] = new[] { FlaskActions.IgniteImmune },
        [RuleAction.UseShockImmune] = new[] { FlaskActions.ShockImmune },
        [RuleAction.UseBleedImmune] = new[] { FlaskActions.BleedImmune },
        [RuleAction.UseCurseImmune] = new[] { FlaskActions.CurseImmune },
        [RuleAction.UseAnyUtility] = new[]
        {
            FlaskActions.Defense, FlaskActions.Speedrun, FlaskActions.Offense, FlaskActions.OffenseAndSpeedrun,
            FlaskActions.Utility, FlaskActions.PoisonImmune, FlaskActions.FreezeImmune, FlaskActions.IgniteImmune,
            FlaskActions.ShockImmune, FlaskActions.BleedImmune, FlaskActions.CurseImmune, FlaskActions.UniqueFlask
        }
    };

    private static readonly Dictionary<RuleAction, int> Slots = new()
    {
        [RuleAction.Slot1] = 0,
        [RuleAction.Slot2] = 1,
        [RuleAction.Slot3] = 2,
        [RuleAction.Slot4] = 3,
        [RuleAction.Slot5] = 4
    };

    public static IReadOnlyCollection<FlaskActions> ActionsFor(RuleAction action)
        => Roles.TryGetValue(action, out var actions) ? actions : System.Array.Empty<FlaskActions>();

    public static bool TrySlot(RuleAction action, out int slot) => Slots.TryGetValue(action, out slot);

    public static bool TryPrimary(RuleAction action, out FlaskActions primary) => Primary.TryGetValue(action, out primary);

    public static bool IsSafetyAction(RuleAction action) => action == RuleAction.LogOut || action == RuleAction.CloseClient;
}

public static class FlaskMatcher
{
    public static IReadOnlyList<FlaskView> Candidates(RuleAction action, FlaskKind kind, PlayerSnapshot snapshot,
        IReadOnlyList<SlotView> slots, UsageView usage, long nowMs, IReadOnlyList<long> lastUseMs,
        bool ignoreActiveBuff, bool respectReservedUses)
    {
        var candidates = new List<FlaskView>();
        if (snapshot == null || snapshot.Flasks == null)
            return candidates;

        var hasSlotTarget = RuleActionMap.TrySlot(action, out var slotTarget);
        var wanted = RuleActionMap.ActionsFor(action);
        RuleActionMap.TryPrimary(action, out var primary);

        var flasks = snapshot.Flasks;
        for (var i = 0; i < flasks.Count; i++)
        {
            var flask = flasks[i];

            if (hasSlotTarget)
            {
                if (flask.Slot != slotTarget)
                    continue;
            }
            else if (!MatchesRole(flask, wanted))
            {
                continue;
            }

            if (!SlotEnabled(slots, flask.Slot))
                continue;

            if (kind == FlaskKind.InstantOnly && !flask.Instant)
                continue;

            if (kind == FlaskKind.RegenOnly && flask.Instant)
                continue;

            if (!HasUsesAboveReserve(flask, slots, respectReservedUses))
                continue;

            if (!OffCooldown(flask, usage, nowMs, lastUseMs))
                continue;

            if (EffectBlocked(flask, snapshot, usage, ignoreActiveBuff))
                continue;

            if (!hasSlotTarget && usage.LifeFlasksStayForLife
                && (action == RuleAction.UseOffense || action == RuleAction.UseDefense)
                && IsLifeOrHybrid(flask))
                continue;

            candidates.Add(flask);
        }

        candidates.Sort((a, b) =>
        {
            var aPrimary = Matches(a, primary) ? 1 : 0;
            var bPrimary = Matches(b, primary) ? 1 : 0;
            if (aPrimary != bPrimary) return bPrimary.CompareTo(aPrimary);

            var aCount = a.Actions?.Count ?? 0;
            var bCount = b.Actions?.Count ?? 0;
            if (aCount != bCount) return aCount.CompareTo(bCount);

            if (a.UsesLeft != b.UsesLeft) return b.UsesLeft.CompareTo(a.UsesLeft);

            return a.Slot.CompareTo(b.Slot);
        });

        return candidates;
    }

    private static bool Matches(FlaskView flask, FlaskActions action) => flask.HasAction(action);

    private static bool MatchesRole(FlaskView flask, IReadOnlyCollection<FlaskActions> wanted)
    {
        if (flask.Actions == null || wanted == null)
            return false;

        foreach (var action in wanted)
        {
            if (flask.HasAction(action))
                return true;
        }

        return false;
    }

    private static bool IsLifeOrHybrid(FlaskView flask)
        => flask.HasAction(FlaskActions.Life) || flask.HasAction(FlaskActions.Hybrid);

    private static bool SlotEnabled(IReadOnlyList<SlotView> slots, int slot)
    {
        if (slots == null || slot < 0 || slot >= slots.Count)
            return false;

        return slots[slot].Enabled;
    }

    private static bool HasUsesAboveReserve(FlaskView flask, IReadOnlyList<SlotView> slots, bool respectReservedUses)
    {
        var reserved = 0;
        if (respectReservedUses && slots != null && flask.Slot >= 0 && flask.Slot < slots.Count)
            reserved = slots[flask.Slot].ReservedUses;

        return flask.UsesLeft - reserved > 0;
    }

    private static bool OffCooldown(FlaskView flask, UsageView usage, long nowMs, IReadOnlyList<long> lastUseMs)
    {
        if (usage.MinMsBetweenUses <= 0)
            return true;

        if (lastUseMs == null || flask.Slot < 0 || flask.Slot >= lastUseMs.Count)
            return true;

        return nowMs - lastUseMs[flask.Slot] >= usage.MinMsBetweenUses;
    }

    private static bool EffectBlocked(FlaskView flask, PlayerSnapshot snapshot, UsageView usage, bool ignoreActiveBuff)
    {
        if (!usage.DontUseWhileActive)
            return false;

        if (!BuffActive(snapshot, flask.Buff1) && !BuffActive(snapshot, flask.Buff2))
            return false;

        if (ignoreActiveBuff && usage.InstantOverride && flask.Instant)
            return false;

        return true;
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
}
