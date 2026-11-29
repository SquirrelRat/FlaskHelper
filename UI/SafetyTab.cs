using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ExileCore.Shared.Nodes;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static readonly string[] SafetyActionNames = { "Log out", "Close client" };
    private static readonly Vector4 GoodColor = new(0.4f, 0.79f, 0.54f, 1f);
    private static readonly Vector4 BadColor = new(0.88f, 0.35f, 0.35f, 1f);
    private static readonly uint SafetyBorder = 0xFF46343A;

    private string _connectionReport;

    private void DrawSafetyTab()
    {
        SquirrelUi.SectionHeader("Lane");
        Toggle("Enable safety rules", Settings.Safety.Enabled, "safEnable",
            "Rules below can log you out. Off until you turn it on.");
        Toggle("Dry run", Settings.Safety.DryRun, "safDry",
            "Log what would happen and do nothing. The panic key still works.");
        FlaskRows.NodeSlider(Settings.Safety.GraceMs, "Grace after area entry", "safGrace",
            "Milliseconds after entering an area before the rules arm.");
        FlaskRows.Hotkey(Settings.Safety.PanicKey, "Panic key", "safPanic",
            "Logs out immediately, whatever the lane is doing.");

        SquirrelUi.SectionHeader("Connection");
        if (NetLogout.IsElevated)
            ImGui.TextColored(GoodColor, "HUD is elevated: logging out is available.");
        else
            ImGui.TextColored(BadColor, "HUD is not elevated: logout will fail. Run the HUD as administrator.");

        var startX = ImGui.GetCursorPosX();
        if (SquirrelUi.ActionButton("Check connection", "safCheck", 0))
        {
            var rows = NetLogout.EstablishedFor(GameController.Window.Process.Id);
            _connectionReport = rows.Count == 0
                ? "No established connection found."
                : string.Join("\n", rows.Select(r => r.ToString()));
        }
        ImGui.SetCursorPosX(startX);

        if (!string.IsNullOrEmpty(_connectionReport))
            ImGui.TextColored(SquirrelUi.Muted, _connectionReport);

        SquirrelUi.SectionHeader("Rules");
        ImGui.TextColored(SquirrelUi.Muted, "Checked every frame. One fire per area, then the lane stays quiet.");
        DrawSafetyRules();

        var addX = ImGui.GetCursorPosX();
        if (SquirrelUi.ActionButton("Add safety rule", "safAdd", 0))
        {
            Settings.SafetyRuleList.Add(new SafetyRuleSettings
            {
                Enabled = new ToggleNode(true),
                Action = SafetyAction.LogOut,
                MatchAny = new ToggleNode(true),
                Conditions = new List<TriggerInstance> { new() { Kind = TriggerKind.LowLife, Percent = 30 } }
            });
        }
        ImGui.SetCursorPosX(addX);
    }

    private void DrawSafetyRules()
    {
        var rules = Settings.SafetyRuleList;
        if (rules == null)
            return;

        var drawList = ImGui.GetWindowDrawList();
        var remove = -1;

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            if (rule == null)
                continue;

            var id = "srule" + i;
            var start = ImGui.GetCursorScreenPos();
            var lineX = ImGui.GetCursorPosX();

            rule.Enabled.Value = SquirrelUi.PillMini(rule.Enabled.Value, "on" + id, 18f);
            ImGui.SameLine();
            ImGui.TextColored(SquirrelUi.Muted, (i + 1).ToString());
            ImGui.SameLine();

            var actionIndex = rule.Action == SafetyAction.CloseClient ? 1 : 0;
            ImGui.SetNextItemWidth(130);
            if (ImGui.Combo("##act" + id, ref actionIndex, SafetyActionNames, SafetyActionNames.Length))
                rule.Action = actionIndex == 1 ? SafetyAction.CloseClient : SafetyAction.LogOut;

            ImGui.SameLine();
            if (SquirrelUi.Button("x", "del" + id, 0))
                remove = i;

            ImGui.SetCursorPosX(lineX);
            DrawConditions(rule.Conditions, id, true, rule.MatchAny);

            var end = ImGui.GetCursorScreenPos();
            var min = new Vector2(start.X - 6f, start.Y - 4f);
            var max = new Vector2(start.X + ImGui.GetContentRegionAvail().X + 6f, end.Y + 2f);
            drawList.AddRect(min, max, SafetyBorder, 4f, 1f);

            ImGui.Dummy(new Vector2(0, 8f));
        }

        if (remove >= 0)
            rules.RemoveAt(remove);
    }
}
