using System;
using System.Linq;
using System.Numerics;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private string _connectionReport;

    private void DrawSafetyTab()
    {
        SquirrelUi.SectionHeader("Lane");
        Toggle("Enable safety lane", Settings.Safety.Enabled, "safEnable",
            "Rules below can log you out. Off until you turn it on.");
        Toggle("Dry run", Settings.Safety.DryRun, "safDry",
            "Log what the lane would do and do nothing. The panic key still works.");
        FlaskRows.NodeSlider(Settings.Safety.GraceMs, "Grace after area entry", "safGrace",
            "Milliseconds after entering an area before the lane arms.");
        FlaskRows.Hotkey(Settings.Safety.PanicKey, "Panic key", "safPanic",
            "Logs out immediately, whatever the lane is doing.");

        SquirrelUi.SectionHeader("Connection");
        if (NetLogout.IsElevated)
            ImGui.TextColored(new Vector4(0.4f, 0.79f, 0.54f, 1f), "HUD is elevated: logging out is available.");
        else
            ImGui.TextColored(new Vector4(0.88f, 0.35f, 0.35f, 1f), "HUD is not elevated: logout will fail. Run the HUD as administrator.");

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

        SquirrelUi.SectionHeader("Safety rules");
        ImGui.TextColored(SquirrelUi.Muted, "Checked every frame. One fire per area, then the lane stays quiet.");
        DrawRuleList(Settings.SafetyRules, true);
    }
}
