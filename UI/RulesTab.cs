using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static readonly string[] FlaskActionNames =
    {
        "UseLife", "UseMana", "UseHybrid", "UseDefense", "UseOffense", "UseSpeedrun", "UseSilver", "UseAnyUtility",
        "UsePoisonImmune", "UseFreezeImmune", "UseIgniteImmune", "UseShockImmune", "UseBleedImmune", "UseCurseImmune",
        "Slot1", "Slot2", "Slot3", "Slot4", "Slot5"
    };

    private static readonly string[] SafetyActionNames = { "LogOut", "CloseClient" };
    private static readonly string[] KindNames = { "Either", "InstantOnly", "RegenOnly" };

    private FlaskDecision _lastDecision = new();

    private void DrawRulesTab()
    {
        ImGui.TextColored(SquirrelUi.Muted, "Top to bottom: the first rule that can act does. A rule with no usable flask passes to the next.");
        DrawRuleList(Settings.Rules, false);
    }

    private void DrawRuleList(List<Rule> rules, bool safety)
    {
        if (rules == null)
            return;

        var remove = -1;
        var moveFrom = -1;
        var moveBy = 0;

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            if (rule == null)
                continue;

            var id = (safety ? "s" : "r") + i;
            ImGui.BeginChild("##card" + id, new Vector2(0, 86), ImGuiChildFlags.Borders, ImGuiWindowFlags.None);

            ImGui.TextColored(SquirrelUi.Muted, (i + 1).ToString());
            ImGui.SameLine();
            rule.Enabled = SquirrelUi.PillMini(rule.Enabled, "pill" + id, 18f);
            ImGui.SameLine();

            DrawTriggerChips(rule, id);

            ImGui.SameLine();
            ImGui.TextColored(SquirrelUi.Muted, "->");
            ImGui.SameLine();
            DrawActionCombo(rule, id, safety);

            ImGui.TextColored(SquirrelUi.Muted, rule.Name);
            DrawKindCombo(rule, id);

            if (!safety)
            {
                rule.IgnoreActiveBuff = SquirrelUi.PillMini(rule.IgnoreActiveBuff, "ign" + id, 18f);
                ImGui.SameLine();
                ImGui.TextColored(SquirrelUi.Muted, "ignore active effect");
                ImGui.SameLine();
                rule.RespectReservedUses = SquirrelUi.PillMini(rule.RespectReservedUses, "res" + id, 18f);
                ImGui.SameLine();
                ImGui.TextColored(SquirrelUi.Muted, "keep reserved");
                ImGui.SameLine();
                rule.SkipInBossMode = SquirrelUi.PillMini(rule.SkipInBossMode, "boss" + id, 18f);
                ImGui.SameLine();
                ImGui.TextColored(SquirrelUi.Muted, "skip in boss mode");
            }

            var status = RuleStatus(rule, i);
            if (status.Length > 0)
                ImGui.TextColored(status.StartsWith("held") ? new Vector4(0.78f, 0.63f, 0.29f, 1f) : new Vector4(0.4f, 0.79f, 0.54f, 1f), status);

            var startX = ImGui.GetCursorPosX();
            if (SquirrelUi.Button("up", "up" + id, 0) && i > 0)
            {
                moveFrom = i;
                moveBy = -1;
            }
            ImGui.SameLine();
            if (SquirrelUi.Button("down", "down" + id, 0) && i < rules.Count - 1)
            {
                moveFrom = i;
                moveBy = 1;
            }
            ImGui.SameLine();
            if (SquirrelUi.Button("remove", "rm" + id, 0))
                remove = i;
            ImGui.SetCursorPosX(startX);

            ImGui.EndChild();
        }

        if (remove >= 0)
            rules.RemoveAt(remove);

        if (moveFrom >= 0)
        {
            var target = moveFrom + moveBy;
            if (target >= 0 && target < rules.Count)
            {
                var moved = rules[moveFrom];
                rules.RemoveAt(moveFrom);
                rules.Insert(target, moved);
            }
        }

        var addX = ImGui.GetCursorPosX();
        if (SquirrelUi.ActionButton(safety ? "Add safety rule" : "Add rule", "add" + (safety ? "s" : "r"), 0))
        {
            rules.Add(new Rule
            {
                Enabled = true,
                Name = safety ? "New safety rule" : "New rule",
                Action = safety ? RuleAction.LogOut : RuleAction.UseLife,
                Kind = FlaskKind.Either,
                RespectReservedUses = true,
                TriggerIds = new List<string>()
            });
        }
        ImGui.SetCursorPosX(addX);
    }

    private void DrawTriggerChips(Rule rule, string id)
    {
        if (rule.TriggerIds == null)
            rule.TriggerIds = new List<string>();

        var removeAt = -1;
        for (var t = 0; t < rule.TriggerIds.Count; t++)
        {
            var trigger = FindTrigger(rule.TriggerIds[t]);
            var label = trigger == null ? rule.TriggerIds[t] + " (missing)" : TriggerLabels.Describe(trigger);
            ImGui.TextColored(new Vector4(0.86f, 0.87f, 0.9f, 1f), label);
            ImGui.SameLine();
            if (SquirrelUi.Button("x", "rmt" + id + "_" + t, 0))
                removeAt = t;
            ImGui.SameLine();
        }

        if (removeAt >= 0)
            rule.TriggerIds.RemoveAt(removeAt);

        var triggers = Settings.Triggers;
        if (triggers == null || triggers.Count == 0)
            return;

        var options = new string[triggers.Count + 1];
        options[0] = "+ trigger";
        for (var i = 0; i < triggers.Count; i++)
            options[i + 1] = TriggerLabels.Describe(triggers[i]);

        var choice = 0;
        ImGui.SetNextItemWidth(150);
        if (ImGui.Combo("##addTrig" + id, ref choice, options, options.Length) && choice > 0)
            rule.TriggerIds.Add(triggers[choice - 1].Id);
    }

    private void DrawActionCombo(Rule rule, string id, bool safety)
    {
        var names = safety ? SafetyActionNames : FlaskActionNames;
        var current = Array.IndexOf(names, rule.Action.ToString());
        if (current < 0)
            current = 0;

        ImGui.SetNextItemWidth(170);
        if (ImGui.Combo("##act" + id, ref current, names, names.Length))
            rule.Action = (RuleAction)Enum.Parse(typeof(RuleAction), names[current]);
    }

    private void DrawKindCombo(Rule rule, string id)
    {
        var current = (int)rule.Kind;
        ImGui.SetNextItemWidth(120);
        if (ImGui.Combo("##kind" + id, ref current, KindNames, KindNames.Length))
            rule.Kind = (FlaskKind)current;
    }

    private TriggerInstance FindTrigger(string triggerId)
    {
        if (Settings.Triggers == null || triggerId == null)
            return null;

        for (var i = 0; i < Settings.Triggers.Count; i++)
        {
            if (Settings.Triggers[i]?.Id == triggerId)
                return Settings.Triggers[i];
        }

        return null;
    }

    private string RuleStatus(Rule rule, int index)
    {
        if (rule == null)
            return "";

        if (_lastDecision?.RuleIndex == index)
            return "fired";

        if (_lastDecision?.HeldReasons != null && rule.Name != null)
        {
            foreach (var reason in _lastDecision.HeldReasons)
            {
                if (reason != null && reason.StartsWith(rule.Name + ":", StringComparison.Ordinal))
                    return "held: no usable flask";
            }
        }

        return "";
    }
}
