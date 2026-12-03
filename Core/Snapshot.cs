using System;
using System.Collections.Generic;

namespace FlaskHelper;

public readonly struct HealthView
{
    public float LifePercent { get; init; }
    public float EsPercent { get; init; }
    public bool HasEnergyShield { get; init; }
    public float ManaPercent { get; init; }
    public float ManaValue { get; init; }
    public bool IsDead { get; init; }

    /// <summary>Raw pool the percentage came from, so a log line says what was actually read.</summary>
    public int Life { get; init; }
    public int MaxLife { get; init; }
}

public readonly struct MonsterView
{
    public MonsterTier Tier { get; init; }
    public double DistanceSquared { get; init; }
    public bool IsFullHealthUnique { get; init; }

    /// <summary>
    /// True when the entity is targetable but flagged CannotBeDamaged, or not targetable at all:
    /// a stasis or phased unique. Defaults to false so a forgotten value counts the monster.
    /// </summary>
    public bool IsUnattackable { get; init; }
}

public readonly struct FlaskView
{
    public int Slot { get; init; }
    public string BaseName { get; init; }
    public IReadOnlyCollection<FlaskActions> Actions { get; init; }
    public FlaskInstantType InstantType { get; init; }
    public int UsesLeft { get; init; }
    public string Buff1 { get; init; }
    public string Buff2 { get; init; }

    public bool Instant => InstantType != FlaskInstantType.None;

    public bool HasAction(FlaskActions action)
    {
        if (Actions == null)
            return false;

        foreach (var candidate in Actions)
        {
            if (candidate == action)
                return true;
        }

        return false;
    }
}

public readonly struct SlotView
{
    public bool Enabled { get; init; }
    public int ReservedUses { get; init; }
}

public readonly struct UsageView
{
    public bool DontUseWhileActive { get; init; }
    public bool InstantOverride { get; init; }
    public int MinMsBetweenUses { get; init; }
    public bool LifeFlasksStayForLife { get; init; }
}

public sealed class PlayerSnapshot
{
    /// <summary>
    /// False for the placeholder the snapshot holds while the player entity cannot be read (a loading
    /// screen, an area transition). The zeroed Health of that placeholder is indistinguishable from a
    /// real "0% life, alive" reading, so nothing may act on a snapshot that does not carry this flag.
    /// </summary>
    public bool HasReading { get; init; }

    public HealthView Health { get; init; }
    public IReadOnlyList<string> Buffs { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, int> BuffCharges { get; init; } = new Dictionary<string, int>();
    public IReadOnlyList<MonsterView> Monsters { get; init; } = Array.Empty<MonsterView>();
    public long MovingMs { get; init; }
    public bool Cycloning { get; init; }
    public bool BossEngaged { get; init; }
    public IReadOnlyList<FlaskView> Flasks { get; init; } = Array.Empty<FlaskView>();
}
