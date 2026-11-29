namespace FlaskHelper;

public static class TriggerLabels
{
    public static string Describe(TriggerInstance trigger)
    {
        if (trigger == null)
            return "?";

        switch (trigger.Kind)
        {
            case TriggerKind.LowLife: return "Life < " + trigger.Percent + "%";
            case TriggerKind.LowEnergyShield: return "ES < " + trigger.Percent + "%";
            case TriggerKind.LowMana: return "Mana < " + trigger.Percent + "%";
            case TriggerKind.ManaBelowFlat: return "Mana < " + trigger.FlatValue;
            case TriggerKind.Frozen: return "Frozen";
            case TriggerKind.Burning: return "Burning";
            case TriggerKind.Shocked: return "Shocked";
            case TriggerKind.Cursed: return "Cursed";
            case TriggerKind.Poisoned: return "Poisoned";
            case TriggerKind.Bleeding: return "Bleeding";
            case TriggerKind.CorruptingBlood: return "Corrupt blood x" + trigger.MinStacks;
            case TriggerKind.MonstersNearby:
                return trigger.Count <= 0 ? "Pack (off)" : trigger.Count + " mobs in " + trigger.Distance;
            case TriggerKind.RareOrUniqueNearby:
                return trigger.Count <= 0 ? "Rares (off)" : trigger.Count + " rares in " + trigger.Distance;
            case TriggerKind.BossEngaged: return "Boss engaged";
            case TriggerKind.MovingFor: return "Moving " + trigger.Ms + " ms";
            case TriggerKind.Cycloning: return "Cycloning";
            case TriggerKind.OutOfLifeFlasks: return "No life flask";
            default: return trigger.Kind.ToString();
        }
    }
}
