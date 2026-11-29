using System;
using System.Collections.Generic;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static readonly (string Title, TriggerKind[] Kinds)[] TriggerGroups =
    {
        ("Health", new[] { TriggerKind.LowLife, TriggerKind.LowEnergyShield, TriggerKind.LowMana, TriggerKind.ManaBelowFlat }),
        ("Ailments", new[] { TriggerKind.Frozen, TriggerKind.Burning, TriggerKind.Shocked, TriggerKind.Cursed, TriggerKind.Poisoned, TriggerKind.Bleeding, TriggerKind.CorruptingBlood }),
        ("Combat", new[] { TriggerKind.MonstersNearby, TriggerKind.RareOrUniqueNearby, TriggerKind.BossEngaged }),
        ("Movement", new[] { TriggerKind.MovingFor, TriggerKind.Cycloning }),
        ("Availability", new[] { TriggerKind.OutOfLifeFlasks })
    };

    private readonly List<TriggerInstance> _deletedTriggers = new();

    private void DrawTriggersTab()
    {
        ImGui.TextColored(SquirrelUi.Muted, "Numbers live here once. Rules pick a trigger by name.");
        var triggers = Settings.Triggers;
        if (triggers == null)
            return;

        foreach (var group in TriggerGroups)
        {
            SquirrelUi.SectionHeader(group.Title);
            var any = false;
            for (var i = 0; i < triggers.Count; i++)
            {
                var trigger = triggers[i];
                if (trigger == null || Array.IndexOf(group.Kinds, trigger.Kind) < 0)
                    continue;

                any = true;
                DrawTrigger(trigger, i);
            }

            if (!any)
                ImGui.TextColored(SquirrelUi.Muted, "None.");

            var startX = ImGui.GetCursorPosX();
            if (SquirrelUi.ActionButton("Add " + group.Title.ToLowerInvariant() + " trigger", "addGroup_" + group.Title, 0))
                triggers.Add(DefaultFor(group.Kinds[0]));
            ImGui.SetCursorPosX(startX);
        }

        FlushDeletedTriggers();
    }

    private void DrawTrigger(TriggerInstance trigger, int index)
    {
        var id = "trig" + index;
        ImGui.TextColored(SquirrelUi.Muted, TriggerLabels.Describe(trigger));

        switch (trigger.Kind)
        {
            case TriggerKind.LowLife:
            case TriggerKind.LowEnergyShield:
            case TriggerKind.LowMana:
            {
                var percent = trigger.Percent;
                FlaskRows.IntSlider("Below %", ref percent, 0, 100, id + "_pct");
                trigger.Percent = percent;
                break;
            }
            case TriggerKind.ManaBelowFlat:
            {
                var flat = trigger.FlatValue;
                FlaskRows.IntSlider("Below mana", ref flat, 0, 500, id + "_flat", null, 44f, false, 200f);
                trigger.FlatValue = flat;
                break;
            }
            case TriggerKind.CorruptingBlood:
            {
                var stacks = trigger.MinStacks;
                FlaskRows.IntSlider("Min stacks", ref stacks, 1, 20, id + "_stacks");
                trigger.MinStacks = stacks;
                break;
            }
            case TriggerKind.MonstersNearby:
            case TriggerKind.RareOrUniqueNearby:
            {
                var count = trigger.Count;
                FlaskRows.IntSlider("Monster count", ref count, 0, 30, id + "_count", "0 turns the trigger off.");
                trigger.Count = count;

                var distance = trigger.Distance;
                FlaskRows.IntSlider("Distance", ref distance, 0, 1500, id + "_dist");
                trigger.Distance = distance;

                if (trigger.Kind == TriggerKind.MonstersNearby)
                {
                    trigger.CountNormal = FlaskRows.Toggle("Normal monsters", trigger.CountNormal, id + "_normal");
                    trigger.CountMagic = FlaskRows.Toggle("Magic monsters", trigger.CountMagic, id + "_magic");
                    trigger.CountRare = FlaskRows.Toggle("Rare monsters", trigger.CountRare, id + "_rare");
                    trigger.CountUnique = FlaskRows.Toggle("Unique monsters", trigger.CountUnique, id + "_unique");
                }

                trigger.IgnoreFullHealthUniques = FlaskRows.Toggle("Ignore full-health uniques", trigger.IgnoreFullHealthUniques, id + "_fullhp");
                break;
            }
            case TriggerKind.MovingFor:
            {
                var ms = trigger.Ms;
                FlaskRows.IntSlider("Moving for ms", ref ms, 0, 10000, id + "_ms", null, 44f, false, 200f);
                trigger.Ms = ms;
                break;
            }
        }

        var startX = ImGui.GetCursorPosX();
        if (SquirrelUi.ActionButton("Remove trigger", "delTrigger" + index, 0))
            _deletedTriggers.Add(trigger);
        ImGui.SetCursorPosX(startX);
        ImGui.Separator();
    }

    private void FlushDeletedTriggers()
    {
        if (_deletedTriggers.Count == 0)
            return;

        foreach (var trigger in _deletedTriggers)
            Settings.Triggers.Remove(trigger);

        _deletedTriggers.Clear();
    }

    private static TriggerInstance DefaultFor(TriggerKind kind)
    {
        var instance = new TriggerInstance
        {
            Id = kind.ToString().ToLowerInvariant() + "_" + Guid.NewGuid().ToString("N").Substring(0, 6),
            Kind = kind
        };
        instance.Name = TriggerLabels.Describe(instance);
        return instance;
    }
}
