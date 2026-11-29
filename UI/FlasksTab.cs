using System;
using System.Collections.Generic;
using System.Numerics;

namespace FlaskHelper;

public partial class FlaskHelper
{
    private static readonly Vector4 LiveColor = new(0.4f, 0.79f, 0.54f, 1f);
    private static readonly Vector4 DisabledColor = new(0.55f, 0.57f, 0.62f, 1f);

    private int _expandedSlot = -1;

    private void DrawFlasksTab()
    {
        FlaskRows.Text(SquirrelUi.Muted, "Your flasks, top to bottom is priority. Click a flask to change its triggers.");

        var flasks = _snapshot.Flasks;
        var slots = Settings.Slots;
        if (slots == null)
            return;

        if (flasks == null || flasks.Count == 0)
        {
            FlaskRows.Text(SquirrelUi.Muted, Settings.Enable.Value
                ? "Waiting for the game to report your flasks."
                : "FlaskHelper is off. Turn it on in the General tab.");
            return;
        }

        for (var i = 0; i < slots.Length; i++)
        {
            var live = FindLive(flasks, i);
            DrawFlaskRow(i, live, live.HasValue ? StoredProfile(live.Value) : null);
        }
    }

    private void DrawFlaskRow(int index, FlaskView? live, FlaskProfile profile)
    {
        var id = "slot" + index;
        var slot = Settings.Slots[index];
        var expanded = _expandedSlot == index;
        var rowStart = ImGui.GetCursorScreenPos();
        var rowWidth = ImGui.GetContentRegionAvail().X;
        var rowHeight = ImGui.GetTextLineHeight() + 8f;
        var lineX = ImGui.GetCursorPosX();

        // Click and hover are read before anything is drawn, so the row can tint itself.
        ImGui.SetCursorScreenPos(new Vector2(rowStart.X + 40f, rowStart.Y));
        ImGui.InvisibleButton("##rowClick" + id, new Vector2(Math.Max(1f, rowWidth - 40f), rowHeight));
        var clicked = ImGui.IsItemClicked();
        var hovered = ImGui.IsItemHovered();

        if (clicked)
            _expandedSlot = expanded ? -1 : index;

        var drawList = ImGui.GetWindowDrawList();
        drawList.ChannelsSplit(2);
        drawList.ChannelsSetCurrent(1);

        try
        {
            ImGui.SetCursorScreenPos(rowStart);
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

            ImGui.SameLine();
            FlaskRows.Text(DisabledColor, "|");
            ImGui.SameLine();

            var summaryWidth = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - ImGui.GetCursorPosX() - 70f;
            FlaskRows.Text(profile != null ? SquirrelUi.Muted : DisabledColor, Truncate(Summary(profile), summaryWidth));

            // Key and the open/closed marker sit against the right edge.
            var rightX = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - 64f;
            if (rightX > ImGui.GetCursorPosX() + 12f)
                ImGui.SameLine(rightX);

            ImGui.TextColored(DisabledColor, slot.Hotkey.Value.Key.ToString());
            ImGui.SameLine();
            ImGui.TextColored(DisabledColor, expanded ? "v" : ">");
        }
        finally
        {
            drawList.ChannelsSetCurrent(0);
            if (hovered)
            {
                drawList.AddRectFilled(new Vector2(rowStart.X - 4f, rowStart.Y - 2f),
                    new Vector2(rowStart.X + rowWidth, rowStart.Y + rowHeight), HoverFill, 4f);
            }

            drawList.ChannelsMerge();
        }

        ImGui.SetCursorScreenPos(new Vector2(rowStart.X, rowStart.Y + rowHeight));

        if (expanded)
            DrawExpandedPanel(index, live, profile, lineX);

        ImGui.Separator();
    }

    private const uint HoverFill = 0xFF2B2023;

    private const uint PanelFill = 0xFF2C2420;
    private const uint PanelBorder = 0xFF46343A;

    /// <summary>
    /// The open block sits in its own inset panel so it stops blending into the settings background.
    /// Drawn on a second draw-list channel, underneath the controls.
    /// </summary>
    private void DrawExpandedPanel(int index, FlaskView? live, FlaskProfile profile, float lineX)
    {
        var drawList = ImGui.GetWindowDrawList();
        var width = ImGui.GetContentRegionAvail().X;
        var panelStart = ImGui.GetCursorScreenPos();
        var panelLeft = panelStart.X + 10f;
        var panelRight = panelStart.X + width - 4f;

        ImGui.SetCursorScreenPos(new Vector2(panelLeft + 10f, panelStart.Y + 8f));

        drawList.ChannelsSplit(2);
        drawList.ChannelsSetCurrent(1);
        try
        {
            DrawFlaskEditor(index, live, profile);
        }
        finally
        {
            var bottom = ImGui.GetCursorScreenPos().Y + 8f;
            drawList.ChannelsSetCurrent(0);
            drawList.AddRectFilled(new Vector2(panelLeft, panelStart.Y), new Vector2(panelRight, bottom), PanelFill, 6f);
            drawList.AddRect(new Vector2(panelLeft, panelStart.Y), new Vector2(panelRight, bottom), PanelBorder, 6f, 1f);
            drawList.ChannelsMerge();
            ImGui.SetCursorScreenPos(new Vector2(panelStart.X, bottom));
        }
    }

    private void DrawFlaskEditor(int index, FlaskView? live, FlaskProfile profile)
    {
        var id = "slot" + index;
        var lineX = ImGui.GetCursorPosX();

        FlaskRows.Hotkey(Settings.Slots[index].Hotkey, "Hotkey:", "key" + id);

        if (profile == null)
        {
            ImGui.SetCursorPosX(lineX);
            FlaskRows.Text(SquirrelUi.Muted, "Read on the next tick, then its triggers appear here.");
            return;
        }

        ImGui.SetCursorPosX(lineX);
        var reserved = profile.ReservedUses;
        FlaskRows.IntSlider("Reserved uses", ref reserved, 0, 5, id + "_res",
            "Uses kept back on the flask for manual use.");
        profile.ReservedUses = reserved;

        profile.BossMode = FlaskRows.Toggle("Boss mode", profile.BossMode, id + "_boss",
            "Skip this flask while a boss is being fought. Bosses are detected from the game, not a hotkey.");

        // SectionHeader draws from the window padding, so indent by however far the panel content sits.
        ImGui.SetCursorPosX(lineX);
        var indent = Math.Max(0f, lineX - ImGui.GetStyle().WindowPadding.X);
        if (indent > 0f)
            ImGui.Indent(indent);
        SquirrelUi.SectionHeader("Triggers");
        if (indent > 0f)
            ImGui.Unindent(indent);

        ImGui.SetCursorPosX(lineX);
        DrawAilmentRow(profile, id);

        if (!live.HasValue)
            return;

        ImGui.SetCursorPosX(lineX);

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

    /// <summary>The one-line answer to "what does this flask do".</summary>
    private static string Summary(FlaskProfile profile)
    {
        if (profile?.Rows == null)
            return "not read yet";

        var parts = new List<string>();
        foreach (var row in profile.Rows)
        {
            if (row == null || !row.Enabled)
                continue;

            parts.Add(TriggerLabels.Label(row));
        }

        return parts.Count == 0 ? "no triggers" : string.Join(", ", parts);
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
        var chips = new List<FlaskRows.Chip>();
        var remove = (TriggerKind?)null;

        foreach (var kind in FlaskProfiles.AilmentKinds)
        {
            var row = FlaskProfiles.FindRow(profile, kind);
            if (row == null)
                continue;

            chips.Add(new FlaskRows.Chip { Label = TriggerLabels.Label(row) + "  x", Active = true });
        }

        chips.Add(new FlaskRows.Chip { Label = "+ add", Active = false });

        FlaskRows.ChipRow("Ailments", chips, id + "_ail");

        var index = 0;
        foreach (var kind in FlaskProfiles.AilmentKinds)
        {
            if (FlaskProfiles.FindRow(profile, kind) == null)
                continue;

            if (chips[index].Clicked)
                remove = kind;

            index++;
        }

        if (remove.HasValue)
            FlaskProfiles.Remove(profile, remove.Value);

        if (chips[index].Clicked)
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
    }

    /// <summary>Read-only lookup: drawing must never create settings.</summary>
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

    /// <summary>Clips a one-line summary so the row can never wrap into the row beneath it.</summary>
    private static string Truncate(string text, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
            return "";

        if (ImGui.CalcTextSize(text).X <= maxWidth)
            return text;

        var cut = text;
        while (cut.Length > 1 && ImGui.CalcTextSize(cut + "..").X > maxWidth)
            cut = cut.Substring(0, cut.Length - 1);

        return cut.Length > 1 ? cut + ".." : "";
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
