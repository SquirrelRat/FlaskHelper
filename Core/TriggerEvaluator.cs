using System.Collections.Generic;

namespace FlaskHelper;

public static class TriggerEvaluator
{
    public static bool IsMet(TriggerInstance trigger, PlayerSnapshot snapshot,
        IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps)
    {
        if (trigger == null || snapshot == null)
            return false;

        switch (trigger.Kind)
        {
            case TriggerKind.LowLife:
                return !snapshot.Health.IsDead && snapshot.Health.LifePercent < trigger.Percent;

            case TriggerKind.LowEnergyShield:
                return snapshot.Health.HasEnergyShield && snapshot.Health.EsPercent < trigger.Percent;

            case TriggerKind.LowMana:
                return snapshot.Health.ManaPercent < trigger.Percent;

            case TriggerKind.ManaBelowFlat:
                return snapshot.Health.ManaValue < trigger.FlatValue;

            case TriggerKind.Frozen:
            case TriggerKind.Burning:
            case TriggerKind.Shocked:
            case TriggerKind.Cursed:
            case TriggerKind.Poisoned:
            case TriggerKind.Bleeding:
                return HasDebuff(snapshot, debuffMaps, trigger.Kind, 0);

            case TriggerKind.CorruptingBlood:
                return HasDebuff(snapshot, debuffMaps, trigger.Kind, trigger.MinStacks);

            case TriggerKind.MonstersNearby:
                return trigger.Count > 0 && CountMonsters(snapshot, trigger, false) >= trigger.Count;

            case TriggerKind.RareOrUniqueNearby:
                return trigger.Count > 0 && CountMonsters(snapshot, trigger, true) >= trigger.Count;

            case TriggerKind.BossEngaged:
                return snapshot.BossEngaged;

            case TriggerKind.MovingFor:
                return snapshot.MovingMs >= trigger.Ms;

            case TriggerKind.Cycloning:
                return snapshot.Cycloning;

            case TriggerKind.OutOfLifeFlasks:
                return !HasUsableLifeFlask(snapshot);

            default:
                return false;
        }
    }

    private static bool HasDebuff(PlayerSnapshot snapshot,
        IReadOnlyDictionary<TriggerKind, IReadOnlyDictionary<string, int>> debuffMaps,
        TriggerKind kind, int minStacks)
    {
        if (debuffMaps == null || !debuffMaps.TryGetValue(kind, out var map) || map == null)
            return false;

        var buffs = snapshot.Buffs;
        for (var i = 0; i < buffs.Count; i++)
        {
            var name = buffs[i];
            if (name == null || !map.TryGetValue(name, out var filterId))
                continue;

            // 0 = any, 1 = hostiles only, 2 = players and minions.
            if (filterId == 1)
                continue;

            if (minStacks <= 0)
                return true;

            if (snapshot.BuffCharges != null
                && snapshot.BuffCharges.TryGetValue(name, out var charges)
                && charges >= minStacks)
                return true;
        }

        return false;
    }

    private static int CountMonsters(PlayerSnapshot snapshot, TriggerInstance trigger, bool rareOrUniqueOnly)
    {
        var maxDistanceSquared = (double)trigger.Distance * trigger.Distance;
        var count = 0;

        var monsters = snapshot.Monsters;
        for (var i = 0; i < monsters.Count; i++)
        {
            var monster = monsters[i];
            if (monster.DistanceSquared > maxDistanceSquared)
                continue;

            if (monster.IsFullHealthUnique && trigger.IgnoreFullHealthUniques)
                continue;

            bool counted;
            if (rareOrUniqueOnly)
                counted = monster.Tier == MonsterTier.Rare || monster.Tier == MonsterTier.Unique;
            else
                counted = monster.Tier switch
                {
                    MonsterTier.Normal => trigger.CountNormal,
                    MonsterTier.Magic => trigger.CountMagic,
                    MonsterTier.Rare => trigger.CountRare,
                    MonsterTier.Unique => trigger.CountUnique,
                    _ => false
                };

            if (counted)
                count++;
        }

        return count;
    }

    private static bool HasUsableLifeFlask(PlayerSnapshot snapshot)
    {
        var flasks = snapshot.Flasks;
        for (var i = 0; i < flasks.Count; i++)
        {
            var flask = flasks[i];
            if (flask.UsesLeft <= 0 || flask.Actions == null)
                continue;

            if (flask.Actions.Contains(FlaskActions.Life) || flask.Actions.Contains(FlaskActions.Hybrid))
                return true;
        }

        return false;
    }
}
