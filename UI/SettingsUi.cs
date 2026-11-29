using System.Numerics;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private int _settingsTab;

    public override void DrawSettings()
    {
        SquirrelUi.PushSettingsStyle();
        try
        {
            if (ImGui.BeginChild("##fhSide", new Vector2(140, 0), ImGuiChildFlags.None, ImGuiWindowFlags.None))
            {
                SettingsTab("Rules", 0);
                SettingsTab("Triggers", 1);
                SettingsTab("Flasks", 2);
                SettingsTab("Safety", 3);
                SettingsTab("General", 4);
            }
            ImGui.EndChild();
            ImGui.SameLine();
            if (ImGui.BeginChild("##fhMain", new Vector2(0, 0), ImGuiChildFlags.Borders, ImGuiWindowFlags.None))
            {
                var ver = GetType().Assembly.GetName().Version?.ToString(2);
                SquirrelUi.HouseHeader("FlaskHelper", ver);
                switch (_settingsTab)
                {
                    case 0: DrawRulesTab(); break;
                    case 1: DrawTriggersTab(); break;
                    case 2: DrawFlasksTab(); break;
                    case 3: DrawSafetyTab(); break;
                    default: DrawGeneralTab(); break;
                }
            }
            ImGui.EndChild();
        }
        finally
        {
            SquirrelUi.PopSettingsStyle();
        }
    }

    private void SettingsTab(string label, int id)
    {
        if (SquirrelUi.SidebarRow(label, null, _settingsTab == id, "fhtab" + id, 0)) _settingsTab = id;
    }

    private void DrawRulesTab() => SquirrelUi.SectionHeader("Rules");
    private void DrawTriggersTab() => SquirrelUi.SectionHeader("Triggers");
    private void DrawFlasksTab() => SquirrelUi.SectionHeader("Flasks");
    private void DrawSafetyTab() => SquirrelUi.SectionHeader("Safety");
    private void DrawGeneralTab() => SquirrelUi.SectionHeader("General");
}
