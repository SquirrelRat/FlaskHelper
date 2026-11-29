using System;
using System.Collections.Generic;
using System.Numerics;
using ExileCore.Shared.Nodes;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static string[] _kindNames;
    private static string[] _addConditionOptions;
    private static readonly Vector4 ConditionColor = new(0.72f, 0.68f, 1f, 1f);

    /// <summary>Kind dropdown with a leading placeholder, so index 0 means "nothing picked".</summary>
    private static string[] AddConditionOptions
    {
        get
        {
            if (_addConditionOptions != null)
                return _addConditionOptions;

            var kinds = TriggerLabels.KindNames();
            _addConditionOptions = new string[kinds.Length + 1];
            _addConditionOptions[0] = "add condition...";
            for (var i = 0; i < kinds.Length; i++)
                _addConditionOptions[i + 1] = kinds[i];

            return _addConditionOptions;
        }
    }

    /// <summary>
    /// Draws one condition list: each condition is a sentence you can change the numbers of, and the
    /// dropdown underneath adds another. Shared by flask cards and safety rules so both read the same.
    /// </summary>
    private void DrawConditions(List<TriggerInstance> conditions, string id, bool showMatchToggle, ToggleNode matchAny)
    {
        _kindNames ??= TriggerLabels.KindNames();
        if (conditions == null)
            return;

        var lineX = ImGui.GetCursorPosX();
        var removeAt = -1;

        for (var i = 0; i < conditions.Count; i++)
        {
            var condition = conditions[i];
            if (condition == null)
                continue;

            var cid = id + "_c" + i;
            ImGui.SetCursorPosX(lineX);

            if (SquirrelUi.Button("x", cid + "_del", 0))
                removeAt = i;

            ImGui.SameLine();
            var kindIndex = TriggerLabels.KindIndex(condition.Kind);
            ImGui.SetNextItemWidth(150);
            if (ImGui.Combo("##kind" + cid, ref kindIndex, _kindNames, _kindNames.Length))
                condition.Kind = TriggerLabels.KindAt(kindIndex);

            ImGui.SameLine();
            FlaskRows.Text(ConditionColor, TriggerLabels.Label(condition));

            ImGui.SetCursorPosX(lineX);
            DrawConditionNumbers(condition, cid);
        }

        if (removeAt >= 0)
            conditions.RemoveAt(removeAt);

        ImGui.SetCursorPosX(lineX);
        var choice = 0;
        ImGui.SetNextItemWidth(190);
        if (ImGui.Combo("##addCond" + id, ref choice, AddConditionOptions, AddConditionOptions.Length) && choice > 0)
            conditions.Add(Condition(TriggerLabels.KindAt(choice - 1)));

        if (showMatchToggle && conditions.Count > 1 && matchAny != null)
        {
            ImGui.SameLine();
            matchAny.Value = SquirrelUi.PillMini(matchAny.Value, "matchAny" + id, 18f);
            ImGui.SameLine();
            ImGui.TextColored(SquirrelUi.Muted, matchAny.Value ? "any of these" : "all of these");
        }
    }

    private void DrawConditionNumbers(TriggerInstance condition, string cid)
    {
        switch (condition.Kind)
        {
            case TriggerKind.LowLife:
            case TriggerKind.LowEnergyShield:
            case TriggerKind.LowMana:
            {
                var percent = condition.Percent;
                FlaskRows.IntSlider("Below %", ref percent, 0, 100, cid + "_pct");
                condition.Percent = percent;
                break;
            }
            case TriggerKind.ManaBelowFlat:
            {
                var flat = condition.FlatValue;
                FlaskRows.IntSlider("Below mana", ref flat, 0, 500, cid + "_flat");
                condition.FlatValue = flat;
                break;
            }
            case TriggerKind.CorruptingBlood:
            {
                var stacks = condition.MinStacks;
                FlaskRows.IntSlider("Min stacks", ref stacks, 1, 20, cid + "_stacks");
                condition.MinStacks = stacks;
                break;
            }
            case TriggerKind.MonstersNearby:
            {
                var count = condition.Count;
                FlaskRows.IntSlider("Monster count", ref count, 0, 30, cid + "_count", "0 turns the condition off.");
                condition.Count = count;

                var distance = condition.Distance;
                FlaskRows.IntSlider("Distance", ref distance, 0, 1500, cid + "_dist");
                condition.Distance = distance;

                var startX = ImGui.GetCursorPosX();
                var chipLine = ImGui.GetCursorScreenPos();

                // Chips are a touch taller than a text line, so the label is nudged to their text baseline.
                ImGui.SetCursorScreenPos(new Vector2(chipLine.X, chipLine.Y + 2f));
                ImGui.TextColored(SquirrelUi.Muted, "Counts");
                ImGui.SameLine();

                if (SquirrelUi.FilterChip("normal", condition.CountNormal, cid + "_n"))
                    condition.CountNormal = !condition.CountNormal;
                ImGui.SameLine();
                if (SquirrelUi.FilterChip("magic", condition.CountMagic, cid + "_m"))
                    condition.CountMagic = !condition.CountMagic;
                ImGui.SameLine();
                if (SquirrelUi.FilterChip("rare", condition.CountRare, cid + "_r"))
                    condition.CountRare = !condition.CountRare;
                ImGui.SameLine();
                if (SquirrelUi.FilterChip("unique", condition.CountUnique, cid + "_u"))
                    condition.CountUnique = !condition.CountUnique;

                // FilterChip leaves the cursor on its own line, so step past the run by hand.
                ImGui.SetCursorScreenPos(new Vector2(chipLine.X, chipLine.Y + ImGui.GetTextLineHeight() + 8f));
                ImGui.SetCursorPosX(startX);

                condition.OnlyAttackable = FlaskRows.Toggle("Attackable only", condition.OnlyAttackable, cid + "_attackable",
                    "Leave out anything that cannot be hit right now, such as a unique in stasis or between phases.");
                condition.IgnoreFullHealthUniques = FlaskRows.Toggle("Skip full-health uniques", condition.IgnoreFullHealthUniques, cid + "_fullhp",
                    "Leave out uniques standing at full health.");
                break;
            }
            case TriggerKind.MovingFor:
            {
                var ms = condition.Ms;
                FlaskRows.IntSlider("Moving for ms", ref ms, 0, 10000, cid + "_ms");
                condition.Ms = ms;
                break;
            }
        }
    }

    private static TriggerInstance Condition(TriggerKind kind)
    {
        switch (kind)
        {
            case TriggerKind.LowLife:
            case TriggerKind.LowEnergyShield:
            case TriggerKind.LowMana:
                return new TriggerInstance { Kind = kind, Percent = 50 };
            case TriggerKind.ManaBelowFlat:
                return new TriggerInstance { Kind = kind, FlatValue = 10 };
            case TriggerKind.MonstersNearby:
                return new TriggerInstance { Kind = kind, Count = 3, Distance = 400 };
            case TriggerKind.MovingFor:
                return new TriggerInstance { Kind = kind, Ms = 1500 };
            default:
                return new TriggerInstance { Kind = kind };
        }
    }
}
