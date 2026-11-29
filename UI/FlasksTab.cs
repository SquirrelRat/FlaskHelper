using System.Collections.Generic;
using System.Numerics;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static readonly Vector4 LiveColor = new(0.4f, 0.79f, 0.54f, 1f);
    private static readonly uint CardBorder = 0xFF46343A;

    private void DrawFlasksTab()
    {
        ImGui.TextColored(SquirrelUi.Muted, "These are the flasks in your bar. Each one is a card: when its conditions are met, it is used.");

        var flasks = FlaskInventory.ReadAll(GameController, _data, null);
        var slots = Settings.FlaskBar;
        if (slots == null)
            return;

        for (var i = 0; i < slots.Length; i++)
            DrawFlaskCard(slots[i], i, FindLive(flasks, i));
    }

    private void DrawFlaskCard(FlaskSlotSettings slot, int index, FlaskView? live)
    {
        var id = "slot" + index;
        var drawList = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var lineX = ImGui.GetCursorPosX();

        // Header: what is actually in the slot right now.
        slot.Enabled.Value = SquirrelUi.PillMini(slot.Enabled.Value, "on" + id, 18f);
        ImGui.SameLine();
        ImGui.TextColored(SquirrelUi.Muted, (index + 1).ToString());
        ImGui.SameLine();

        if (live.HasValue)
        {
            var flask = live.Value;
            ImGui.TextColored(LiveColor, flask.BaseName);
            ImGui.SameLine();
            ImGui.TextColored(SquirrelUi.Muted, RoleText(flask) + ", " + flask.UsesLeft + " uses");
        }
        else
        {
            ImGui.TextColored(SquirrelUi.Muted, "empty slot");
        }

        ImGui.SetCursorPosX(lineX);
        FlaskRows.Hotkey(slot.Hotkey, "Key", "key" + id);

        ImGui.SetCursorPosX(lineX);
        var reserved = slot.ReservedUses.Value;
        FlaskRows.IntSlider("Reserved uses", ref reserved, 0, 5, id + "_res",
            "Uses kept back on the flask for manual use.");
        slot.ReservedUses.Value = reserved;

        slot.SkipInBossMode.Value = FlaskRows.Toggle("Skip in boss mode", slot.SkipInBossMode.Value, id + "_boss");

        ImGui.SetCursorPosX(lineX);
        DrawConditions(slot.Conditions, id, true, slot.MatchAny);

        // Outline drawn after the content, so a tall card can never clip its own controls.
        var end = ImGui.GetCursorScreenPos();
        var min = new Vector2(start.X - 6f, start.Y - 4f);
        var max = new Vector2(start.X + ImGui.GetContentRegionAvail().X + 6f, end.Y + 2f);
        drawList.AddRect(min, max, CardBorder, 4f, 1f);

        ImGui.Dummy(new Vector2(0, 8f));
    }

    private static FlaskView? FindLive(IReadOnlyList<FlaskView> flasks, int slot)
    {
        if (flasks == null)
            return null;

        for (var i = 0; i < flasks.Count; i++)
        {
            if (flasks[i].Slot == slot)
                return flasks[i];
        }

        return null;
    }

    private static string RoleText(FlaskView flask)
    {
        if (flask.HasAction(FlaskActions.Life) || flask.HasAction(FlaskActions.Hybrid))
            return flask.Instant ? "life, instant" : "life, regen";

        if (flask.HasAction(FlaskActions.Mana))
            return flask.Instant ? "mana, instant" : "mana, regen";

        if (flask.HasAction(FlaskActions.Defense)) return "defence";
        if (flask.HasAction(FlaskActions.OffenseAndSpeedrun)) return "silver";
        if (flask.HasAction(FlaskActions.Offense)) return "offence";
        if (flask.HasAction(FlaskActions.Speedrun)) return "speed";
        if (flask.HasAction(FlaskActions.BleedImmune)) return "bleed immune";
        if (flask.HasAction(FlaskActions.FreezeImmune)) return "freeze immune";
        if (flask.HasAction(FlaskActions.IgniteImmune)) return "ignite immune";
        if (flask.HasAction(FlaskActions.ShockImmune)) return "shock immune";
        if (flask.HasAction(FlaskActions.PoisonImmune)) return "poison immune";
        if (flask.HasAction(FlaskActions.CurseImmune)) return "curse immune";
        return "utility";
    }
}
