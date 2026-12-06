using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace ItemVendorLocation.GUI;

internal static class Theme
{
    public static readonly Vector4 Bg = Hex(0x15161A);
    public static readonly Vector4 TitleBar = Hex(0x0F1013);
    public static readonly Vector4 Surface = Hex(0x1C1E23);
    public static readonly Vector4 SurfaceHover = Hex(0x24272D);
    public static readonly Vector4 SurfaceActive = Hex(0x2C3037);
    public static readonly Vector4 Border = Hex(0x2A2D34);
    public static readonly Vector4 BorderStrong = Hex(0x3D414A);

    public static readonly Vector4 Input = Hex(0x0F1013);
    public static readonly Vector4 InputHover = Hex(0x171A1E);
    public static readonly Vector4 InputActive = Hex(0x1F2227);
    public static readonly Vector4 Button = Hex(0x2D3037);
    public static readonly Vector4 ButtonHover = Hex(0x373B43);
    public static readonly Vector4 ButtonActive = Hex(0x42464F);

    private static readonly Vector4 CustomText = Hex(0xECEDEF);
    private static readonly Vector4 CustomTextMuted = Hex(0xA2A6AE);
    private static readonly Vector4 CustomTextFaint = Hex(0x6A6F78);

    // Off while a window uses stock controls in the user's own Dalamud style, set per window by ThemedWindow
    public static bool Enabled { get; set; } = true;

    public static Vector4 Text => Enabled ? CustomText : StyleColor(ImGuiCol.Text);
    public static Vector4 TextMuted => Enabled ? CustomTextMuted : StyleColor(ImGuiCol.TextDisabled);
    public static Vector4 TextFaint => Enabled ? CustomTextFaint : StyleColor(ImGuiCol.TextDisabled);

    public static AccentColor Current { get; private set; }
    public static Vector4 Accent { get; private set; }
    public static Vector4 AccentHover { get; private set; }
    public static Vector4 AccentSoft { get; private set; }

    static Theme() => SetAccent(AccentColor.Gold);

    public static class Space
    {
        public const float Xs = 4f, Sm = 8f, Md = 12f, Lg = 16f, Xl = 24f;
    }

    public static class Radius
    {
        public const float Sm = 4f, Md = 8f, Lg = 10f;
    }

    public static void SetAccent(AccentColor accent)
    {
        Current = accent;
        Accent = ColorOf(accent);
        AccentHover = Vector4.Lerp(Accent, Vector4.One, 0.14f) with { W = 1f };
        AccentSoft = Accent with { W = 0.16f };
    }

    public static Vector4 ColorOf(AccentColor accent) => accent switch
    {
        AccentColor.Blue => Hex(0x338CED),
        AccentColor.Aqua => Hex(0x00A888),
        AccentColor.Green => Hex(0x0AAC23),
        AccentColor.Violet => Hex(0x9887EF),
        AccentColor.Rose => Hex(0xE24D8B),
        _ => Hex(0xD28E05),
    };

    public static float Px(float value) => MathF.Round(value * ImGuiHelpers.GlobalScale);

    public static Vector2 Px(float x, float y) => new(Px(x), Px(y));

    public static uint U32(Vector4 color) => ImGui.GetColorU32(color);

    public static Scope Push(float windowPadding = Space.Lg)
    {
        var scope = new Scope();

        scope.Color(ImGuiCol.Text, Text);
        scope.Color(ImGuiCol.TextDisabled, TextFaint);
        scope.Color(ImGuiCol.TextSelectedBg, AccentSoft);
        scope.Color(ImGuiCol.WindowBg, Bg);
        scope.Color(ImGuiCol.ChildBg, Vector4.Zero);
        scope.Color(ImGuiCol.PopupBg, Surface);
        scope.Color(ImGuiCol.Border, BorderStrong);
        scope.Color(ImGuiCol.BorderShadow, Vector4.Zero);
        scope.Color(ImGuiCol.TitleBg, TitleBar);
        scope.Color(ImGuiCol.TitleBgActive, TitleBar);
        scope.Color(ImGuiCol.TitleBgCollapsed, TitleBar);
        scope.Color(ImGuiCol.MenuBarBg, TitleBar);

        scope.Color(ImGuiCol.FrameBg, Input);
        scope.Color(ImGuiCol.FrameBgHovered, InputHover);
        scope.Color(ImGuiCol.FrameBgActive, InputActive);
        scope.Color(ImGuiCol.CheckMark, Accent);
        scope.Color(ImGuiCol.SliderGrab, Accent);
        scope.Color(ImGuiCol.SliderGrabActive, AccentHover);
        scope.Color(ImGuiCol.Button, Button);
        scope.Color(ImGuiCol.ButtonHovered, ButtonHover);
        scope.Color(ImGuiCol.ButtonActive, ButtonActive);
        scope.Color(ImGuiCol.Header, AccentSoft);
        scope.Color(ImGuiCol.HeaderHovered, SurfaceHover);
        scope.Color(ImGuiCol.HeaderActive, SurfaceActive);

        scope.Color(ImGuiCol.Separator, Border);
        scope.Color(ImGuiCol.SeparatorHovered, BorderStrong);
        scope.Color(ImGuiCol.SeparatorActive, Accent);
        scope.Color(ImGuiCol.ResizeGrip, Border);
        scope.Color(ImGuiCol.ResizeGripHovered, BorderStrong);
        scope.Color(ImGuiCol.ResizeGripActive, Accent);
        scope.Color(ImGuiCol.ScrollbarBg, Vector4.Zero);
        scope.Color(ImGuiCol.ScrollbarGrab, BorderStrong);
        scope.Color(ImGuiCol.ScrollbarGrabHovered, TextFaint);
        scope.Color(ImGuiCol.ScrollbarGrabActive, TextMuted);
        scope.Color(ImGuiCol.NavHighlight, Accent);

        scope.Color(ImGuiCol.TableHeaderBg, SurfaceHover);
        scope.Color(ImGuiCol.TableBorderStrong, BorderStrong);
        scope.Color(ImGuiCol.TableBorderLight, Border);
        scope.Color(ImGuiCol.TableRowBg, Vector4.Zero);
        scope.Color(ImGuiCol.TableRowBgAlt, new Vector4(1f, 1f, 1f, 0.025f));

        // The close button's hit box grows with FramePadding.X, and Dalamud clears it by ItemInnerSpacing.X.
        var inherited = ImGui.GetStyle();
        var framePaddingX = inherited.FramePadding.X;
        var titleButtonGap = MathF.Max(inherited.ItemInnerSpacing.X, framePaddingX * 2f);

        scope.Var(ImGuiStyleVar.WindowPadding, new Vector2(Px(windowPadding)));
        scope.Var(ImGuiStyleVar.WindowRounding, Px(Radius.Lg));
        scope.Var(ImGuiStyleVar.WindowBorderSize, 1f);
        scope.Var(ImGuiStyleVar.ChildRounding, Px(Radius.Md));
        scope.Var(ImGuiStyleVar.ChildBorderSize, 1f);
        scope.Var(ImGuiStyleVar.PopupRounding, Px(Radius.Md));
        scope.Var(ImGuiStyleVar.PopupBorderSize, 1f);
        scope.Var(ImGuiStyleVar.FramePadding, new Vector2(framePaddingX, Px(FramePaddingY)));
        scope.Var(ImGuiStyleVar.FrameRounding, Px(6f));
        scope.Var(ImGuiStyleVar.FrameBorderSize, 0f);
        scope.Var(ImGuiStyleVar.ItemSpacing, Px(Space.Sm, Space.Sm));
        scope.Var(ImGuiStyleVar.ItemInnerSpacing, new Vector2(titleButtonGap, Px(6f)));
        scope.Var(ImGuiStyleVar.CellPadding, Px(10f, 6f));
        scope.Var(ImGuiStyleVar.ScrollbarSize, Px(10f));
        scope.Var(ImGuiStyleVar.ScrollbarRounding, Px(Radius.Lg));
        scope.Var(ImGuiStyleVar.GrabRounding, Px(6f));

        return scope;
    }

    // Roomier frames for combos and inputs. Only for a window's content: its title bar keeps the padding it was built with.
    public static Vector2 ContentFramePadding => Px(10f, FramePaddingY);

    public static void TitleAccent()
    {
        if (ImGui.IsWindowDocked())
        {
            return;
        }

        var pos = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var solid = U32(Accent);
        var clear = U32(Accent with { W = 0f });

        // Sits on the title bar's bottom edge, which scrolling content is clipped away from.
        var bottom = pos.Y + ImGui.GetFrameHeight();
        var draw = ImGui.GetWindowDrawList();
        draw.PushClipRect(pos, pos + size, false);
        draw.AddRectFilledMultiColor(new Vector2(pos.X, bottom - Px(2f)), new Vector2(pos.X + size.X, bottom), solid, clear, clear, solid);
        draw.PopClipRect();
    }

    private const float FramePaddingY = 6f;

    private static Vector4 StyleColor(ImGuiCol color) => ImGui.GetStyle().Colors[(int)color];

    private static Vector4 Hex(uint rgb) => new(
        ((rgb >> 16) & 0xFF) / 255f,
        ((rgb >> 8) & 0xFF) / 255f,
        (rgb & 0xFF) / 255f,
        1f);

    internal sealed class Scope : IDisposable
    {
        private int _colors;
        private int _vars;

        public void Color(ImGuiCol target, Vector4 value)
        {
            ImGui.PushStyleColor(target, value);
            _colors++;
        }

        public void Var(ImGuiStyleVar target, float value)
        {
            ImGui.PushStyleVar(target, value);
            _vars++;
        }

        public void Var(ImGuiStyleVar target, Vector2 value)
        {
            ImGui.PushStyleVar(target, value);
            _vars++;
        }

        public void Dispose()
        {
            if (_vars > 0)
            {
                ImGui.PopStyleVar(_vars);
            }

            if (_colors > 0)
            {
                ImGui.PopStyleColor(_colors);
            }

            _vars = 0;
            _colors = 0;
        }
    }
}
