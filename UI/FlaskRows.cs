using System;
using System.Collections.Generic;
using System.Numerics;
using ExileCore.Shared.Nodes;
using Hexa.NET.ImGui;
using UiHelpers = SquirrelUi;
using Vector2N = System.Numerics.Vector2;

namespace FlaskHelper;

// Local v2 row helpers: control at x=0, label at x=44, slider track at x=270.
// Same grid as the other squirrelrat plugins.
internal static class FlaskRows
{
    private static string _editingSliderId;
    private static bool _sliderEditFocus;

    /// <summary>
    /// ImGui's text calls take a printf format string. Anything that can contain a percent sign must
    /// be escaped first, exactly as SquirrelUI does internally.
    /// </summary>
    /// <summary>
    /// One chip in a <see cref="ChipRow"/>: text, whether it reads as on, and whether it was clicked.
    /// </summary>
    public sealed class Chip
    {
        public string Label;
        public bool Active;
        public bool Clicked;
    }

    /// <summary>
    /// A label and a run of chips on one baseline, drawn from a single row height so mixed text,
    /// buttons and chips cannot drift apart. Clicks are reported through each chip.
    /// </summary>
    public static void ChipRow(string label, List<Chip> chips, string id)
    {
        if (chips == null || chips.Count == 0)
            return;

        var start = ImGui.GetCursorScreenPos();
        var lineH = ImGui.GetTextLineHeight();
        var rowH = lineH + 6f;
        var dl = ImGui.GetWindowDrawList();
        var x = start.X;

        if (!string.IsNullOrEmpty(label))
        {
            dl.AddText(new Vector2N(x, start.Y + (rowH - lineH) * 0.5f), ImGui.GetColorU32(UiHelpers.Muted), label);
            x += ImGui.CalcTextSize(label).X + 12f;
        }

        for (var i = 0; i < chips.Count; i++)
        {
            var chip = chips[i];
            var width = ImGui.CalcTextSize(chip.Label).X + 14f;

            ImGui.SetCursorScreenPos(new Vector2N(x, start.Y));
            ImGui.InvisibleButton("##chip_" + id + "_" + i, new Vector2N(width, rowH));
            var clicked = ImGui.IsItemClicked();
            var hovered = ImGui.IsItemHovered();

            var fill = chip.Active
                ? ImGui.GetColorU32(new Vector4(0.486f, 0.36f, 1f, 1f))
                : ImGui.GetColorU32(hovered ? new Vector4(0.24f, 0.26f, 0.31f, 1f) : new Vector4(0.12f, 0.13f, 0.15f, 1f));

            dl.AddRectFilled(new Vector2N(x, start.Y), new Vector2N(x + width, start.Y + rowH), fill, 8f);
            dl.AddText(new Vector2N(x + 7f, start.Y + (rowH - lineH) * 0.5f),
                ImGui.GetColorU32(chip.Active ? new Vector4(1f, 1f, 1f, 1f) : UiHelpers.Muted), chip.Label);

            if (clicked)
                chip.Clicked = true;

            x += width + 6f;
        }

        ImGui.SetCursorScreenPos(new Vector2N(start.X, start.Y + rowH + 4f));
    }

    public static void Text(System.Numerics.Vector4 color, string text)
    {
        ImGui.TextColored(color, (text ?? "").Replace("%", "%%"));
    }

    public static bool Toggle(string label, bool value, string id, string help = null)
    {
        var start = ImGui.GetCursorScreenPos();
        float lineH = ImGui.GetTextLineHeight();
        float rowH = lineH + 8f;
        float w = ImGui.GetContentRegionAvail().X;

        ImGui.SetCursorScreenPos(start);
        var pillValue = UiHelpers.PillMini(value, "fh_pill_" + id, rowH);
        ImGui.SetCursorScreenPos(start + new Vector2N(44f, 0f));
        ImGui.InvisibleButton("##bfr_row_" + id, new Vector2N(w - 44f, rowH));
        bool rowClicked = ImGui.IsItemClicked();
        bool hovered = ImGui.IsItemHovered();

        ImGui.SetCursorScreenPos(start + new Vector2N(44f, (rowH - lineH) * 0.5f));
        ImGui.TextColored(hovered ? new Vector4(1f, 1f, 1f, 1f) : UiHelpers.Muted, (label ?? "").Replace("%", "%%"));
        if (help != null)
        {
            ImGui.SetCursorScreenPos(start + new Vector2N(44f + ImGui.CalcTextSize(label).X + 8f, (rowH - lineH) * 0.5f));
            UiHelpers.HelpMarker(help);
        }

        if (pillValue != value) value = pillValue;
        else if (rowClicked) value = !value;
        ImGui.SetCursorScreenPos(new Vector2N(start.X, start.Y + rowH));
        return value;
    }

    public static void NodeSlider(RangeNode<int> node, string label, string id, string help = null, bool disabled = false)
    {
        var value = node.Value;
        IntSlider(label, ref value, node.Min, node.Max, id, help, 44f, disabled);
        if (value != node.Value) node.Value = value;
    }

    public static void Hotkey(HotkeyNodeV2 node, string label, string id, string help = null)
    {
        var start = ImGui.GetCursorScreenPos();
        float h = ImGui.GetTextLineHeight() + 8f;
        var text = label + " [" + node.Value + "]";
        var textSize = ImGui.CalcTextSize(text);

        ImGui.PushStyleColor(ImGuiCol.Button, 0u);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, 0u);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, 0u);
        ImGui.PushStyleColor(ImGuiCol.Text, 0u);
        ImGui.SetCursorScreenPos(start + new Vector2N(34f, 0f));
        node.DrawPickerButton(new string(' ', Math.Max(8, text.Length + 4)) + "##" + id + "_picker");
        ImGui.PopStyleColor(4);

        ImGui.SetCursorScreenPos(start + new Vector2N(34f, 0f));
        UiHelpers.Button(text, id, 0);
        if (help != null)
        {
            ImGui.SetCursorScreenPos(start + new Vector2N(34f + textSize.X + 28f, (h - ImGui.GetTextLineHeight()) * 0.5f));
            UiHelpers.HelpMarker(help);
        }
        ImGui.SetCursorScreenPos(new Vector2N(start.X, start.Y + h));
    }

    public static bool IntSlider(string label, ref int value, int min, int max, string id,
        string help = null, float rightGutter = 44f, bool disabled = false, float trackStart = 270f)
    {
        var start = ImGui.GetCursorScreenPos();
        float lineH = ImGui.GetTextLineHeight();
        float h = lineH + 8f;
        float w = ImGui.GetContentRegionAvail().X;
        float valueRight = w - rightGutter;
        var maxValueText = Math.Max(Math.Abs((long)min), Math.Abs((long)max)).ToString();
        float valueColumnW = ImGui.CalcTextSize(maxValueText).X;
        float trackEnd = Math.Max(trackStart, valueRight - valueColumnW - 12f);
        float trackY = start.Y + h * 0.5f;

        ImGui.BeginDisabled(disabled);
        ImGui.SetCursorScreenPos(start + new Vector2N(trackStart, 0f));
        ImGui.InvisibleButton("##bfr_slider_" + id, new Vector2N(Math.Max(1f, trackEnd - trackStart), h));
        bool active = ImGui.IsItemActive();
        bool hovered = ImGui.IsItemHovered();

        var text = value.ToString();
        var textSize = ImGui.CalcTextSize(text);
        var textPos = new Vector2N(start.X + valueRight - textSize.X, start.Y + (h - lineH) * 0.5f);
        bool editing = _editingSliderId == id;

        if (!editing && ImGui.IsMouseHoveringRect(textPos - new Vector2N(6f, 3f), textPos + textSize + new Vector2N(6f, 3f))
            && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            _editingSliderId = id;
            _sliderEditFocus = true;
            editing = true;
        }

        var dl = ImGui.GetWindowDrawList();
        uint accent = ImGui.GetColorU32(new Vector4(0.486f, 0.360f, 1f, 1f));
        uint trackCol = ImGui.GetColorU32(new Vector4(0.165f, 0.180f, 0.208f, 1f));
        uint labelCol = ImGui.GetColorU32(new Vector4(0.91f, 0.92f, 0.93f, 1f));
        uint valueCol = ImGui.GetColorU32(new Vector4(0.72f, 0.68f, 1f, 1f));

        float norm = max > min ? Math.Clamp((value - min) / (float)(max - min), 0f, 1f) : 0f;
        float lineStart = start.X + trackStart;
        float lineEnd = start.X + trackEnd;
        float dotX = lineStart + norm * (lineEnd - lineStart);

        var shownLabel = label;
        float labelMaxW = trackStart - 44f - 8f;
        while (shownLabel.Length > 1 && ImGui.CalcTextSize(shownLabel + "..").X > labelMaxW)
            shownLabel = shownLabel.Substring(0, shownLabel.Length - 1);
        if (shownLabel != label) shownLabel += "..";
        dl.AddText(new Vector2N(start.X + 44f, start.Y + (h - lineH) * 0.5f), labelCol, shownLabel);
        var labelW = ImGui.CalcTextSize(shownLabel).X;
        if (help != null && 44f + labelW + 8f < trackStart - 8f)
        {
            ImGui.SetCursorScreenPos(new Vector2N(start.X + 44f + labelW + 8f, start.Y + (h - lineH) * 0.5f));
            UiHelpers.HelpMarker(help);
        }

        dl.AddLine(new Vector2N(lineStart, trackY), new Vector2N(lineEnd, trackY), trackCol, 3f);
        if (dotX > lineStart) dl.AddLine(new Vector2N(lineStart, trackY), new Vector2N(dotX, trackY), accent, 3f);
        dl.AddCircleFilled(new Vector2N(dotX, trackY), hovered || active ? 6.5f : 5.5f,
            ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 1f)));
        if (!editing) dl.AddText(textPos, valueCol, text);

        if (editing)
        {
            ImGui.SetCursorScreenPos(new Vector2N(start.X + valueRight - 64f, start.Y + (h - lineH) * 0.5f - 2f));
            ImGui.SetNextItemWidth(64f);
            bool justOpened = false;
            if (_sliderEditFocus)
            {
                ImGui.SetKeyboardFocusHere();
                _sliderEditFocus = false;
                justOpened = true;
            }
            float editValue = value;
            bool enter = ImGui.InputFloat("##bfr_edit_" + id, ref editValue, 0f, 0f, "%g", ImGuiInputTextFlags.EnterReturnsTrue);
            value = Math.Clamp((int)Math.Round((double)editValue), min, max);
            if (enter || (!justOpened && ImGui.IsItemDeactivated()))
            {
                value = Math.Clamp((int)Math.Round((double)editValue), min, max);
                _editingSliderId = null;
            }
        }
        else if (active && max > min && lineEnd > lineStart)
        {
            float mx = ImGui.GetMousePos().X;
            float nn = Math.Clamp((mx - lineStart) / (lineEnd - lineStart), 0f, 1f);
            value = (int)Math.Round((double)(min + nn * (max - min)));
        }

        ImGui.EndDisabled();
        ImGui.SetCursorScreenPos(new Vector2N(start.X, start.Y + h));
        return true;
    }
}




