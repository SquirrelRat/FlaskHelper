using ExileCore.Shared.Nodes;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private void DrawFlasksTab()
    {
        SquirrelUi.SectionHeader("Flask slots");
        ImGui.TextColored(SquirrelUi.Muted, "Reserved uses stay on the flask for manual use.");

        for (var i = 0; i < Settings.Slots.Length; i++)
        {
            var slot = Settings.Slots[i];
            SquirrelUi.SectionHeader("Flask " + (i + 1));
            Toggle("Enable", slot.Enabled, "slotEnable" + i);
            FlaskRows.Hotkey(slot.Hotkey, "Hotkey", "slotKey" + i);
            FlaskRows.NodeSlider(slot.ReservedUses, "Reserved uses", "slotRes" + i,
                "Uses kept back on the flask. 1 always leaves one use for manual use.");
        }

        SquirrelUi.SectionHeader("What the plugin sees");
        var flasks = FlaskInventory.ReadAll(GameController, _data, m => LogError(m, 10));
        if (flasks.Count == 0)
        {
            ImGui.TextColored(SquirrelUi.Muted, "No flasks in the flask slots.");
            return;
        }

        foreach (var flask in flasks)
        {
            var actions = flask.Actions == null ? "" : string.Join("/", flask.Actions);
            ImGui.TextColored(SquirrelUi.Muted,
                "Slot " + (flask.Slot + 1) + ": " + flask.BaseName + " - " + flask.UsesLeft + " uses - " +
                flask.InstantType + " - " + actions);
        }
    }
}
