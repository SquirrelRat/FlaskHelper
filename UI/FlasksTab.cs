using System.Collections.Generic;
using System.Numerics;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static readonly Vector4 LiveColor = new(0.4f, 0.79f, 0.54f, 1f);
    private static readonly Vector4 DisabledColor = new(0.55f, 0.57f, 0.62f, 1f);
    private static readonly uint CardBorder = 0xFF46343A;

    private void DrawFlasksTab()
    {
        ImGui.TextColored(SquirrelUi.Muted, "These are the flasks in your bar. Each card is a profile for that flask type, so swapping flasks keeps the settings.");

        var flasks = FlaskInventory.ReadAll(GameController, _data, null);
        var slots = Settings.Slots;
        if (slots == null)
            return;

        for (var i = 0; i < slots.Length; i++)
        {
            var live = FindLive(flasks, i);
            DrawFlaskCard(slots[i], i, live, live.HasValue ? ProfileFor(live.Value) : null);
        }
    }

    private void DrawFlaskCard(FlaskSlotSettings slot, int index, FlaskView? live, FlaskProfile profile)
    {
        var id = "slot" + index;
        var drawList = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var lineX = ImGui.GetCursorPosX();

        slot.Enabled.Value = SquirrelUi.PillMini(slot.Enabled.Value, "on" + id, 18f);
        ImGui.SameLine();
        ImGui.TextColored(SquirrelUi.Muted, (index + 1).ToString());
        ImGui.SameLine();

        if (live.HasValue)
        {
            ImGui.TextColored(LiveColor, live.Value.BaseName);
            ImGui.SameLine();
            ImGui.TextColored(SquirrelUi.Muted, RoleText(live.Value) + ", " + live.Value.UsesLeft + " uses");
        }
        else
        {
            ImGui.TextColored(SquirrelUi.Muted, "empty slot");
        }

        ImGui.SetCursorPosX(lineX);
        FlaskRows.Hotkey(slot.Hotkey, "Hotkey:", "key" + id);

        if (profile == null)
        {
            ImGui.TextColored(SquirrelUi.Muted, "No profile yet - it is written the first time this flask is read.");
            ImGui.Dummy(new Vector2(0, 6f));
            DrawCardOutline(drawList, start);
            return;
        }

        ImGui.SetCursorPosX(lineX);
        var reserved = profile.ReservedUses;
        FlaskRows.IntSlider("Reserved uses", ref reserved, 0, 5, id + "_res",
            "Uses kept back on the flask for manual use.");
        profile.ReservedUses = reserved;

        profile.BossMode = FlaskRows.Toggle("Boss mode", profile.BossMode, id + "_boss",
            "Skip this flask while a boss is being fought. Bosses are detected from the game, not a hotkey.");

        SquirrelUi.SectionHeader("Triggers");
        ImGui.SetCursorPosX(lineX);
        DrawAilmentRow(profile, id);

        if (FlaskProfiles.OffersLife(live.Value))
            DrawRow(profile, TriggerKind.LowLife, "Life below", id);

        if (FlaskProfiles.OffersMana(live.Value))
        {
            DrawRow(profile, TriggerKind.LowMana, "Mana below", id);
            DrawRow(profile, TriggerKind.ManaBelowFlat, "Mana under", id);
        }

        if (FlaskProfiles.OffersMonsters(live.Value))
            DrawRow(profile, TriggerKind.MonstersNearby, "Monsters nearby", id);

        if (FlaskProfiles.OffersMovement(live.Value))
            DrawRow(profile, TriggerKind.MovingFor, "Moving for", id);

        drawList.AddRect(new Vector2(start.X - 6f, start.Y - 4f),
            new Vector2(start.X + ImGui.GetContentRegionAvail().X + 6f, ImGui.GetCursorScreenPos().Y + 2f),
            CardBorder, 4f, 1f);

        ImGui.Dummy(new Vector2(0, 8f));
    }

    private static void DrawCardOutline(ImDrawListPtr drawList, Vector2 start)
    {
        drawList.AddRect(new Vector2(start.X - 6f, start.Y - 4f),
            new Vector2(start.X + ImGui.GetContentRegionAvail().X + 6f, ImGui.GetCursorScreenPos().Y + 2f),
            CardBorder, 4f, 1f);
    }

    /// <summary>One condition row: a switch, a name, and the numbers that name reads.</summary>
    private void DrawRow(FlaskProfile profile, TriggerKind kind, string label, string id)
    {
        var row = FlaskProfiles.FindRow(profile, kind);
        if (row == null)
        {
            row = FlaskProfiles.NewRow(kind);
            FlaskProfiles.AddOrReplace(profile, row);
        }

        var lineX = ImGui.GetCursorPosX();
        var rowId = id + "_" + kind;

        row.Enabled = SquirrelUi.PillMini(row.Enabled, "row" + rowId, 18f);
        ImGui.SameLine();
        ImGui.TextColored(row.Enabled ? SquirrelUi.Muted : DisabledColor, label);
        ImGui.SameLine();
        ImGui.TextColored(row.Enabled ? new Vector4(0.72f, 0.68f, 1f, 1f) : DisabledColor, TriggerLabels.Label(row));

        ImGui.SetCursorPosX(lineX);
        if (row.Enabled)
            DrawConditionNumbers(row, rowId);
    }

    private void DrawAilmentRow(FlaskProfile profile, string id)
    {
        var lineX = ImGui.GetCursorPosX();

        ImGui.TextColored(SquirrelUi.Muted, "Ailments");

        foreach (var kind in FlaskProfiles.AilmentKinds)
        {
            var row = FlaskProfiles.FindRow(profile, kind);
            if (row == null)
                continue;

            ImGui.SameLine();
            if (SquirrelUi.Button(TriggerLabels.Label(row) + " x", "ail" + id + "_" + kind, 0))
                FlaskProfiles.Remove(profile, kind);
        }

        ImGui.SameLine();
        if (SquirrelUi.Button("+ add", "addAil" + id, 0))
            ImGui.OpenPopup("ailPopup" + id);

        if (ImGui.BeginPopup("ailPopup" + id))
        {
            foreach (var kind in FlaskProfiles.AilmentKinds)
            {
                var present = FlaskProfiles.FindRow(profile, kind) != null;
                if (!ImGui.Checkbox(TriggerLabels.Label(new TriggerInstance { Kind = kind }) + "##" + id + kind, ref present))
                    continue;

                if (present)
                    FlaskProfiles.AddOrReplace(profile, FlaskProfiles.NewRow(kind));
                else
                    FlaskProfiles.Remove(profile, kind);
            }

            ImGui.EndPopup();
        }

        ImGui.SetCursorPosX(lineX);
    }

    private FlaskProfile ProfileFor(FlaskView flask)
    {
        var key = FlaskProfiles.Key(flask);
        if (string.IsNullOrEmpty(key))
            return null;

        if (!Settings.Profiles.TryGetValue(key, out var profile))
        {
            profile = FlaskProfiles.Create(flask);
            Settings.Profiles[key] = profile;
        }

        return profile;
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
