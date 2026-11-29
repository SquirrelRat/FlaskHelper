using System.Collections.Generic;

namespace FlaskHelper;

public static class Defaults
{
    public static List<TriggerInstance> Triggers()
    {
        return new List<TriggerInstance>
        {
            Life("low_life_65", "Low life 65", 65),
            Life("low_life_urgent_50", "Low life urgent 50", 50),
            Es("low_es_65", "Low ES 65", 65),
            Es("low_es_urgent_50", "Low ES urgent 50", 50),
            Mana("low_mana_30", "Low mana 30", 30),
            Mana("urgent_mana_10", "Urgent mana 10", 10),
            new TriggerInstance { Id = "mana_under_10", Name = "Mana under 10", Kind = TriggerKind.ManaBelowFlat, FlatValue = 10 },
            new TriggerInstance { Id = "corrupted_blood_10", Name = "Corrupted blood 10", Kind = TriggerKind.CorruptingBlood, MinStacks = 10 },
            Ailment("frozen", "Frozen", TriggerKind.Frozen),
            Ailment("burning", "Burning", TriggerKind.Burning),
            Ailment("shocked", "Shocked", TriggerKind.Shocked),
            Ailment("cursed", "Cursed", TriggerKind.Cursed),
            Ailment("poisoned", "Poisoned", TriggerKind.Poisoned),
            Ailment("bleeding", "Bleeding", TriggerKind.Bleeding),
            new TriggerInstance { Id = "moving_1500", Name = "Moving 1500 ms", Kind = TriggerKind.MovingFor, Ms = 1500 },
            new TriggerInstance
            {
                Id = "pack_defend", Name = "Pack worth defending", Kind = TriggerKind.MonstersNearby,
                Count = 0, Distance = 400, CountNormal = false, CountMagic = true, CountRare = true, CountUnique = true
            },
            new TriggerInstance
            {
                Id = "pack_attack", Name = "Pack worth attacking", Kind = TriggerKind.MonstersNearby,
                Count = 0, Distance = 400, CountNormal = false, CountMagic = false, CountRare = false, CountUnique = false
            },
            new TriggerInstance { Id = "boss_engaged", Name = "Boss engaged", Kind = TriggerKind.BossEngaged },
            Life("logout_life_22", "Logout life 22", 22),
            new TriggerInstance { Id = "no_life_flask", Name = "No life flask", Kind = TriggerKind.OutOfLifeFlasks }
        };
    }

    private static TriggerInstance Life(string id, string name, int percent)
        => new TriggerInstance { Id = id, Name = name, Kind = TriggerKind.LowLife, Percent = percent };

    private static TriggerInstance Es(string id, string name, int percent)
        => new TriggerInstance { Id = id, Name = name, Kind = TriggerKind.LowEnergyShield, Percent = percent };

    private static TriggerInstance Mana(string id, string name, int percent)
        => new TriggerInstance { Id = id, Name = name, Kind = TriggerKind.LowMana, Percent = percent };

    private static TriggerInstance Ailment(string id, string name, TriggerKind kind)
        => new TriggerInstance { Id = id, Name = name, Kind = kind };

    public static List<Rule> FlaskRules()
    {
        return new List<Rule>
        {
            Flask("Instant life", RuleAction.UseLife, FlaskKind.InstantOnly, true, "low_life_urgent_50"),
            Flask("Life flask", RuleAction.UseLife, FlaskKind.RegenOnly, false, "low_life_65"),
            Flask("Instant mana", RuleAction.UseMana, FlaskKind.InstantOnly, true, "urgent_mana_10"),
            Flask("Mana flask", RuleAction.UseMana, FlaskKind.RegenOnly, false, "low_mana_30"),
            Flask("Mana flask when nearly dry", RuleAction.UseMana, FlaskKind.RegenOnly, false, "mana_under_10"),
            Ailment("Bleed flask", RuleAction.UseBleedImmune, "bleeding"),
            Ailment("Corrupting blood flask", RuleAction.UseBleedImmune, "corrupted_blood_10"),
            Ailment("Frozen flask", RuleAction.UseFreezeImmune, "frozen"),
            Ailment("Burning flask", RuleAction.UseIgniteImmune, "burning"),
            Ailment("Shock flask", RuleAction.UseShockImmune, "shocked"),
            Ailment("Poison flask", RuleAction.UsePoisonImmune, "poisoned"),
            Ailment("Curse flask", RuleAction.UseCurseImmune, "cursed"),
            Boss("Defence on low life", RuleAction.UseDefense, "low_life_urgent_50"),
            Boss("Defence on low ES", RuleAction.UseDefense, "low_es_urgent_50"),
            Boss("Defence on a pack", RuleAction.UseDefense, "pack_defend"),
            new Rule
            {
                Enabled = false, Name = "Quicksilver while moving", Action = RuleAction.UseSpeedrun, Kind = FlaskKind.Either,
                TriggerIds = new List<string> { "moving_1500" }
            },
            new Rule
            {
                Enabled = false, Name = "Silver while moving", Action = RuleAction.UseSilver, Kind = FlaskKind.Either,
                TriggerIds = new List<string> { "moving_1500" }
            },
            new Rule
            {
                Enabled = false, Name = "Offence on a pack", Action = RuleAction.UseOffense, Kind = FlaskKind.Either,
                TriggerIds = new List<string> { "pack_attack" }, SkipInBossMode = true
            },
            new Rule
            {
                Enabled = false, Name = "Offence on low life", Action = RuleAction.UseOffense, Kind = FlaskKind.Either,
                TriggerIds = new List<string> { "low_life_urgent_50" }, SkipInBossMode = true
            }
        };
    }

    public static List<Rule> SafetyRules()
    {
        return new List<Rule>
        {
            new Rule
            {
                Enabled = false, Name = "Log out at low life", Action = RuleAction.LogOut, Kind = FlaskKind.Either,
                RespectReservedUses = true, TriggerIds = new List<string> { "logout_life_22" }
            },
            new Rule
            {
                Enabled = false, Name = "No life flask and hurt", Action = RuleAction.CloseClient, Kind = FlaskKind.Either,
                RespectReservedUses = true, TriggerIds = new List<string> { "no_life_flask", "low_life_65" }
            }
        };
    }

    private static Rule Flask(string name, RuleAction action, FlaskKind kind, bool ignoreActiveBuff, params string[] triggerIds)
        => new Rule
        {
            Enabled = true, Name = name, Action = action, Kind = kind, IgnoreActiveBuff = ignoreActiveBuff,
            RespectReservedUses = true, TriggerIds = new List<string>(triggerIds)
        };

    private static Rule Ailment(string name, RuleAction action, params string[] triggerIds)
        => new Rule
        {
            Enabled = true, Name = name, Action = action, Kind = FlaskKind.Either, SkipInBossMode = true,
            RespectReservedUses = true, TriggerIds = new List<string>(triggerIds)
        };

    private static Rule Boss(string name, RuleAction action, params string[] triggerIds)
        => new Rule
        {
            Enabled = true, Name = name, Action = action, Kind = FlaskKind.Either, SkipInBossMode = true,
            RespectReservedUses = true, TriggerIds = new List<string>(triggerIds)
        };
}

