using System.Collections.Generic;

namespace FlaskHelper;

public static class TriggerLabels
{
    private static readonly (TriggerKind Kind, string Label)[] KindList =
    {
        (TriggerKind.LowLife, "Life below"),
        (TriggerKind.LowEnergyShield, "ES below"),
        (TriggerKind.LowMana, "Mana below"),
        (TriggerKind.ManaBelowFlat, "Mana under"),
        (TriggerKind.Frozen, "Frozen"),
        (TriggerKind.Burning, "Burning"),
        (TriggerKind.Shocked, "Shocked"),
        (TriggerKind.Cursed, "Cursed"),
        (TriggerKind.Poisoned, "Poisoned"),
        (TriggerKind.Bleeding, "Bleeding"),
        (TriggerKind.CorruptingBlood, "Corrupting blood"),
        (TriggerKind.MonstersNearby, "Monsters nearby"),
        (TriggerKind.BossEngaged, "Boss engaged"),
        (TriggerKind.MovingFor, "Moving for"),
        (TriggerKind.Cycloning, "Cycloning"),
        (TriggerKind.OutOfLifeFlasks, "No life flask left")
    };

    public static string[] KindNames()
    {
        var names = new string[KindList.Length];
        for (var i = 0; i < KindList.Length; i++)
            names[i] = KindList[i].Label;
        return names;
    }

    public static int KindIndex(TriggerKind kind)
    {
        for (var i = 0; i < KindList.Length; i++)
        {
            if (KindList[i].Kind == kind)
                return i;
        }

        return 0;
    }

    public static TriggerKind KindAt(int index)
        => index >= 0 && index < KindList.Length ? KindList[index].Kind : TriggerKind.LowLife;

    /// <summary>The condition as a person reads it: kind plus its number.</summary>
    public static string Label(TriggerInstance condition)
    {
        if (condition == null)
            return "?";

        switch (condition.Kind)
        {
            case TriggerKind.LowLife: return "Life < " + condition.Percent + "%";
            case TriggerKind.LowEnergyShield: return "ES < " + condition.Percent + "%";
            case TriggerKind.LowMana: return "Mana < " + condition.Percent + "%";
            case TriggerKind.ManaBelowFlat: return "Mana < " + condition.FlatValue;
            case TriggerKind.Frozen: return "Frozen";
            case TriggerKind.Burning: return "Burning";
            case TriggerKind.Shocked: return "Shocked";
            case TriggerKind.Cursed: return "Cursed";
            case TriggerKind.Poisoned: return "Poisoned";
            case TriggerKind.Bleeding: return "Bleeding";
            case TriggerKind.CorruptingBlood: return "Corrupt blood x" + condition.MinStacks;
            case TriggerKind.MonstersNearby:
                return condition.Count <= 0
                    ? "Monsters (off)"
                    : condition.Count + (condition.Count == 1 ? " monster within " : " monsters within ") + condition.Distance;
            case TriggerKind.BossEngaged: return "Boss engaged";
            case TriggerKind.MovingFor: return "Moving " + condition.Ms + " ms";
            case TriggerKind.Cycloning: return "Cycloning";
            case TriggerKind.OutOfLifeFlasks: return "No life flask left";
            default: return condition.Kind.ToString();
        }
    }

    public static string Rarities(TriggerInstance condition)
    {
        if (condition == null)
            return "";

        var parts = new List<string>();
        if (condition.CountNormal) parts.Add("normal");
        if (condition.CountMagic) parts.Add("magic");
        if (condition.CountRare) parts.Add("rare");
        if (condition.CountUnique) parts.Add("unique");
        return string.Join("/", parts);
    }
}
