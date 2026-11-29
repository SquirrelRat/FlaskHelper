namespace FlaskHelper;

public enum TriggerKind
{
    LowLife,
    LowEnergyShield,
    LowMana,
    ManaBelowFlat,
    Frozen,
    Burning,
    Shocked,
    Cursed,
    Poisoned,
    Bleeding,
    CorruptingBlood,
    MonstersNearby,
    BossEngaged,
    MovingFor,
    Cycloning,
    OutOfLifeFlasks
}

public enum MonsterTier
{
    Normal,
    Magic,
    Rare,
    Unique
}

public enum FlaskActions
{
    Ignore = 0,
    None,
    Life,
    Mana,
    Hybrid,
    Defense,
    Utility,
    Speedrun,
    Offense,
    PoisonImmune,
    FreezeImmune,
    IgniteImmune,
    ShockImmune,
    BleedImmune,
    CurseImmune,
    UniqueFlask,
    OffenseAndSpeedrun = 16
}

public enum FlaskInstantType
{
    None,
    LowLife,
    Partial,
    Full
}

public enum SafetyAction
{
    LogOut,
    CloseClient
}

/// <summary>
/// One condition, as written on a flask card or a safety rule: a kind plus the numbers that kind reads.
/// </summary>
public sealed class TriggerInstance
{
    public bool Enabled { get; set; } = true;
    public TriggerKind Kind { get; set; }
    public int Percent { get; set; } = 50;
    public int FlatValue { get; set; }
    public int MinStacks { get; set; } = 10;
    public int Count { get; set; } = 3;
    public int Distance { get; set; } = 400;
    public bool CountNormal { get; set; }
    public bool CountMagic { get; set; } = true;
    public bool CountRare { get; set; } = true;
    public bool CountUnique { get; set; } = true;
    public bool IgnoreFullHealthUniques { get; set; }
    public int Ms { get; set; } = 1500;

    /// <summary>Only count monsters that can actually be hit right now.</summary>
    public bool OnlyAttackable { get; set; } = true;
}
