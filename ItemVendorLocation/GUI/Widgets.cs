using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace ItemVendorLocation.GUI;

internal static class Widgets
{
    private const float BadgePadding = 8f;

    private static readonly Dictionary<uint, float> CardHeights = new();

    // height 0 sizes the card to its content, one frame late; width 0 fills the row.
    public static CardScope Card(string id, float width = 0f, float height = 0f, float padding = Theme.Space.Md)
    {
        return new(id, width, height, Theme.Px(padding));
    }

    public static void Text(string text, Vector4 color)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
    }

    public static void Icon(FontAwesomeIcon icon, Vector4 color)
    {
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            Text(icon.ToIconString(), color);
        }
    }

    public static void Heading(FontAwesomeIcon icon, string title)
    {
        if (!Theme.Enabled)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted(title);
            ImGui.Separator();
            return;
        }

        Icon(icon, Theme.Accent);
        ImGui.SameLine(0f, Theme.Px(Theme.Space.Sm));
        ImGui.TextUnformatted(title);
    }

    public static void SameLineRight(float width)
    {
        ImGui.SameLine();
        var offset = ImGui.GetContentRegionAvail().X - width;
        if (offset > 0f)
        {
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + offset);
        }
    }

    public static bool Toggle(string label, ref bool value)
    {
        if (!Theme.Enabled)
        {
            return ImGui.Checkbox(label, ref value);
        }

        var frame = ImGui.GetFrameHeight();
        var height = MathF.Round(frame * 0.7f);
        var width = MathF.Round(height * 1.8f);
        var text = VisibleLabel(label);
        var textSize = ImGui.CalcTextSize(text);
        var gap = text.Length > 0 ? Theme.Px(Theme.Space.Sm) : 0f;
        var size = new Vector2(width + gap + textSize.X, frame);

        var pos = ImGui.GetCursorScreenPos();
        var key = ImGui.GetID(label);
        var changed = ImGui.InvisibleButton(label, size);
        if (changed)
        {
            value = !value;
        }

        var hovered = ImGui.IsItemHovered();
        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var on = Anim.Toward(key, value ? 1f : 0f);
        var trackMin = new Vector2(pos.X, pos.Y + ((frame - height) * 0.5f));
        var trackMax = trackMin + new Vector2(width, height);
        var offColor = hovered ? Theme.ButtonActive : Theme.ButtonHover;
        var onColor = hovered ? Theme.AccentHover : Theme.Accent;

        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(trackMin, trackMax, Theme.U32(Vector4.Lerp(offColor, onColor, on)), height * 0.5f);

        var knobRadius = (height * 0.5f) - Theme.Px(3f);
        var knobCenter = new Vector2(trackMin.X + (height * 0.5f) + ((width - height) * on), trackMin.Y + (height * 0.5f));
        draw.AddCircleFilled(knobCenter, knobRadius, Theme.U32(Vector4.Lerp(Theme.KnobOff, Theme.KnobOn, on)));

        if (text.Length > 0)
        {
            draw.AddText(new Vector2(trackMax.X + gap, pos.Y + ((frame - textSize.Y) * 0.5f)), Theme.U32(Theme.Text), text);
        }

        FocusRing(pos, pos + size);
        return changed;
    }

    // A frame-high question mark, so it lines up with toggles, combos and inputs on the same row.
    public static void HelpMarker(string text)
    {
        var glyph = FontAwesomeIcon.QuestionCircle.ToIconString();
        var height = ImGui.GetFrameHeight();
        Vector2 glyphSize;
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            glyphSize = ImGui.CalcTextSize(glyph);
        }

        var pos = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(glyphSize.X, height));
        var hovered = ImGui.IsItemHovered();

        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            var ink = hovered ? Theme.Text : Theme.TextFaint;
            ImGui.GetWindowDrawList().AddText(new Vector2(pos.X, pos.Y + ((height - glyphSize.Y) * 0.5f)), Theme.U32(ink), glyph);
        }

        if (!hovered)
        {
            return;
        }

        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 32f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    // Label on the left, then leaves the cursor at a right-aligned slot for one control of the given width.
    public static void SettingLabel(string label, string? help, float controlWidth)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        if (help != null)
        {
            ImGui.SameLine(0f, Theme.Px(Theme.Space.Sm));
            HelpMarker(help);
        }

        SameLineRight(controlWidth);
        ImGui.SetNextItemWidth(controlWidth);
    }

    // Same as SettingLabel for a control that follows something else on the row, with a short caption before it.
    public static void RightControl(string caption, float controlWidth)
    {
        var gap = Theme.Px(Theme.Space.Sm);
        SameLineRight(ImGui.CalcTextSize(caption).X + gap + controlWidth);
        ImGui.AlignTextToFramePadding();
        Text(caption, Theme.TextMuted);
        ImGui.SameLine(0f, gap);
        ImGui.SetNextItemWidth(controlWidth);
    }

    public static bool LinkButton(string id, FontAwesomeIcon icon, string label)
    {
        if (!Theme.Enabled)
        {
            var pressed = ImGui.Button($"{label}##{id}");
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            }

            return pressed;
        }

        var glyph = icon.ToIconString();
        var height = ImGui.GetFrameHeight();
        var padding = Theme.Px(8f);
        var gap = Theme.Px(6f);
        Vector2 glyphSize;
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            glyphSize = ImGui.CalcTextSize(glyph);
        }

        var textSize = ImGui.CalcTextSize(label);
        var size = new Vector2((padding * 2f) + glyphSize.X + gap + textSize.X, height);
        var pos = ImGui.GetCursorScreenPos();

        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var fill = ImGui.IsItemActive() ? Theme.ButtonActive : hovered ? Theme.ButtonHover : Theme.Button;
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, pos + size, Theme.U32(fill), Theme.Px(6f));
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            draw.AddText(new Vector2(pos.X + padding, pos.Y + ((height - glyphSize.Y) * 0.5f)), Theme.U32(Theme.Accent), glyph);
        }

        draw.AddText(new Vector2(pos.X + padding + glyphSize.X + gap, pos.Y + ((height - textSize.Y) * 0.5f)), Theme.U32(Theme.Text), label);

        FocusRing(pos, pos + size);
        return clicked;
    }

    public static bool Swatch(string id, Vector4 color, bool selected, string tooltip)
    {
        var size = ImGui.GetFrameHeight();
        var pos = ImGui.GetCursorScreenPos();
        var key = ImGui.GetID(id);

        var clicked = ImGui.InvisibleButton(id, new Vector2(size));
        var hovered = ImGui.IsItemHovered();
        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(tooltip);
        }

        var ring = Anim.Toward(key, selected ? 1f : 0f);
        var center = pos + new Vector2(size * 0.5f);
        var draw = ImGui.GetWindowDrawList();
        draw.AddCircleFilled(center, (size * 0.5f) - Theme.Px(hovered ? 4f : 5f), Theme.U32(color), 24);
        if (ring > 0.01f)
        {
            draw.AddCircle(center, (size * 0.5f) - Theme.Px(1f), Theme.U32(color with { W = ring }), 24, Theme.Px(2f));
        }

        return clicked && !selected;
    }

    // Frame-high like HelpMarker, with the pill centred in it.
    public static void Badge(string text)
    {
        if (!Theme.Enabled)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(text);
            return;
        }

        var textSize = ImGui.CalcTextSize(text);
        var padding = Theme.Px(BadgePadding);
        var frame = ImGui.GetFrameHeight();
        var pos = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(textSize.X + (padding * 2f), frame));

        var pillHeight = textSize.Y + Theme.Px(4f);
        var pillMin = new Vector2(pos.X, pos.Y + ((frame - pillHeight) * 0.5f));
        var pillMax = pillMin + new Vector2(textSize.X + (padding * 2f), pillHeight);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pillMin, pillMax, Theme.U32(Theme.SurfaceActive), pillHeight * 0.5f);
        draw.AddText(new Vector2(pos.X + padding, pos.Y + ((frame - textSize.Y) * 0.5f)), Theme.U32(Theme.TextMuted), text);
    }

    private static string VisibleLabel(string label)
    {
        var hidden = label.IndexOf("##", StringComparison.Ordinal);
        return hidden >= 0 ? label[..hidden] : label;
    }

    private static void FocusRing(Vector2 min, Vector2 max)
    {
        if (!ImGui.IsItemFocused() || !ImGui.GetIO().NavVisible)
        {
            return;
        }

        var grow = new Vector2(Theme.Px(2f));
        ImGui.GetWindowDrawList().AddRect(min - grow, max + grow, Theme.U32(Theme.Accent), Theme.Px(6f), ImDrawFlags.None, Theme.Px(2f));
    }

    internal sealed class CardScope : IDisposable
    {
        private readonly uint _key;
        private readonly bool _autoHeight;
        private readonly bool _visible;
        private readonly float _padding;
        private readonly bool _custom;

        public CardScope(string id, float width, float height, float padding)
        {
            // without the custom look a card is only an id scope
            _custom = Theme.Enabled;
            if (!_custom)
            {
                ImGui.PushID(id);
                return;
            }

            _padding = padding;
            _key = ImGui.GetID(id);
            _autoHeight = height <= 0f;
            if (_autoHeight && !CardHeights.TryGetValue(_key, out height))
            {
                height = Theme.Px(72f);
            }

            ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Surface);
            ImGui.PushStyleColor(ImGuiCol.Border, Theme.Border);
            ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, Theme.Px(Theme.Radius.Md));
            ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(padding));
            _visible = ImGui.BeginChild(id, new Vector2(width, height), true,
                ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.AlwaysUseWindowPadding);
            ImGui.PopStyleVar(3);
            ImGui.PopStyleColor(2);
        }

        public void Dispose()
        {
            if (!_custom)
            {
                ImGui.PopID();
                return;
            }

            // A clipped card lays nothing out, so its measurement would be wrong.
            if (_autoHeight && _visible)
            {
                CardHeights[_key] = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + _padding;
            }

            ImGui.EndChild();
        }
    }
}
