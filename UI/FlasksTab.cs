using System.Collections.Generic;
using System.Numerics;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static readonly Vector4 LiveColor = new(0.4f, 0.79f, 0.54f, 1f);
    private static readonly Vector4 DisabledColor = new(0.55f, 0.57f, 0.62f, 1f);
    private static readonly Vector4 ValueColor = new(0.72f, 0.68f, 1f, 1f);

    private const uint CardFill = 0xFF29221E;
    private const uint CardBorder = 0xFF46343A;

    private void DrawFlasksTab()
    {
        FlaskRows.Text(SquirrelUi.Muted, "These are the flasks in your bar. Each card is a profile for that flask type, so swapping flasks keeps the settings.");

        var flasks = _snapshot.Flasks;
        var slots = Settings.Slots;
        if (slots == null)
            return;

        if (flasks == null || flasks.Count == 0)
        {
            FlaskRows.Text(SquirrelUi.Muted, "Waiting for the game to report your flasks.");
            return;
        }

        for (var i = 0; i < slots.Length; i++)
        {
            var live = FindLive(flasks, i);
            DrawFlaskCard(slots[i], i, live, live.HasValue ? StoredProfile(live.Value) : null);
        }
    }

    private void DrawFlaskCard(FlaskSlotSettings slot, int index, FlaskView? live, FlaskProfile profile)
    {
        var id = "slot" + index;
        var drawList = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var lineX = ImGui.GetCursorPosX();

        // Two channels: content on top, the card's own background and border underneath it.
        drawList.ChannelsSplit(2);
        drawList.ChannelsSetCurrent(1);

        slot.Enabled.Value = SquirrelUi.PillMini(slot.Enabled.Value, "on" + id, 18f);
        ImGui.SameLine();
        FlaskRows.Text(SquirrelUi.Muted, (index + 1).ToString());
        ImGui.SameLine();

        if (live.HasValue)
        {
            FlaskRows.Text(LiveColor, live.Value.BaseName);
            ImGui.SameLine();
            FlaskRows.Text(SquirrelUi.Muted, RoleText(live.Value) + ", " + live.Value.UsesLeft + " uses");
        }
        else
        {
            FlaskRows.Text(SquirrelUi.Muted, "empty slot");
        }

        var headerBottom = ImGui.GetCursorScreenPos().Y + 3f;

        try
        {
            ImGui.SetCursorPosX(lineX);
            FlaskRows.Hotkey(slot.Hotkey, "Hotkey:", "key" + id);

            if (profile == null)
            {
                FlaskRows.Text(SquirrelUi.Muted, "This flask is read on the next tick, then its profile appears here.");
                return;
            }

            ImGui.SetCursorPosX(lineX);
            var reserved = profile.ReservedUses;
            FlaskRows.IntSlider("Reserved uses", ref reserved, 0, 5, id + "_res",
                "Uses kept back on the flask for manual use.");
            profile.ReservedUses = reserved;

            profile.BossMode = FlaskRows.Toggle("Boss mode", profile.BossMode, id + "_boss",
                "Skip this flask while a boss is being fought. Bosses are detected from the game, not a hotkey.");

            ImGui.SetCursorPosX(lineX);
            DrawAilmentRow(profile, id);

            if (live.HasValue)
            {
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
            }
        }
        finally
        {
            // A split channel must be merged even when drawing throws, or the draw list stays broken.
            FinishCard(drawList, start, headerBottom);
        }
    }

    /// <summary>Closes the card: background and border on the lower channel, then a gap before the next one.</summary>
    private static void FinishCard(ImDrawListPtr drawList, Vector2 start, float headerBottom)
    {
        var contentRight = start.X + ImGui.GetContentRegionAvail().X + 8f;
        var min = new Vector2(start.X - 8f, start.Y - 8f);
        var max = new Vector2(contentRight, ImGui.GetCursorScreenPos().Y + 8f);

        drawList.ChannelsSetCurrent(0);
        drawList.AddRectFilled(min, max, CardFill, 6f);
        drawList.AddRect(min, max, CardBorder, 6f, 1f);
        drawList.AddLine(new Vector2(min.X + 2f, headerBottom), new Vector2(max.X - 2f, headerBottom), CardBorder, 1f);
        drawList.ChannelsMerge();

        ImGui.Dummy(new Vector2(0, 12f));
    }

    /// <summary>One condition row: a switch, a name, and the numbers that name reads.</summary>
    private void DrawRow(FlaskProfile profile, TriggerKind kind, string label, string id)
    {
        var row = FlaskProfiles.FindRow(profile, kind);
        if (row == null)
            return;

        var lineX = ImGui.GetCursorPosX();
        var rowId = id + "_" + kind;

        row.Enabled = SquirrelUi.PillMini(row.Enabled, "row" + rowId, 18f);
        ImGui.SameLine();
        FlaskRows.Text(row.Enabled ? SquirrelUi.Muted : DisabledColor, label);

        ImGui.SetCursorPosX(lineX);
        if (row.Enabled)
            DrawConditionNumbers(row, rowId);
    }

    private void DrawAilmentRow(FlaskProfile profile, string id)
    {
        var lineX = ImGui.GetCursorPosX();

        FlaskRows.Text(SquirrelUi.Muted, "Ailments");

        var remove = (TriggerKind?)null;
        foreach (var kind in FlaskProfiles.AilmentKinds)
        {
            var row = FlaskProfiles.FindRow(profile, kind);
            if (row == null)
                continue;

            ImGui.SameLine();
            if (SquirrelUi.Button(TriggerLabels.Label(row) + " x", "ail" + id + "_" + kind, 0))
                remove = kind;
        }

        if (remove.HasValue)
            FlaskProfiles.Remove(profile, remove.Value);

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

    /// <summary>Read-only lookup: drawing a card must never create settings.</summary>
    private FlaskProfile StoredProfile(FlaskView flask)
    {
        var key = FlaskProfiles.Key(flask);
        if (string.IsNullOrEmpty(key) || Settings.Profiles == null)
            return null;

        return Settings.Profiles.TryGetValue(key, out var profile) ? profile : null;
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
