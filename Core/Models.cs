using System.Collections.Generic;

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
    RareOrUniqueNearby,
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

public enum FlaskKind
{
    Either,
    InstantOnly,
    RegenOnly
}

public enum RuleAction
{
    UseLife,
    UseMana,
    UseHybrid,
    UseDefense,
    UseOffense,
    UseSpeedrun,
    UseSilver,
    UseAnyUtility,
    UsePoisonImmune,
    UseFreezeImmune,
    UseIgniteImmune,
    UseShockImmune,
    UseBleedImmune,
    UseCurseImmune,
    Slot1,
    Slot2,
    Slot3,
    Slot4,
    Slot5,
    LogOut,
    CloseClient
}

public sealed class TriggerInstance
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public TriggerKind Kind { get; set; }
    public int Percent { get; set; } = 50;
    public int FlatValue { get; set; }
    public int MinStacks { get; set; } = 10;
    public int Count { get; set; } = 1;
    public int Distance { get; set; } = 400;
    public bool CountNormal { get; set; }
    public bool CountMagic { get; set; } = true;
    public bool CountRare { get; set; } = true;
    public bool CountUnique { get; set; } = true;
    public bool IgnoreFullHealthUniques { get; set; }
    public int Ms { get; set; } = 1500;
}
