using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Microsoft.Win32;

namespace ItemVendorLocation.GUI;

internal static class Theme
{
    private static readonly Palette Dark = new()
    {
        Bg = Hex(0x15161A),
        TitleBar = Hex(0x0F1013),
        Surface = Hex(0x1C1E23),
        SurfaceHover = Hex(0x24272D),
        SurfaceActive = Hex(0x2C3037),
        Border = Hex(0x2A2D34),
        BorderStrong = Hex(0x3D414A),
        Input = Hex(0x0F1013),
        InputHover = Hex(0x171A1E),
        InputActive = Hex(0x1F2227),
        Button = Hex(0x2D3037),
        ButtonHover = Hex(0x373B43),
        ButtonActive = Hex(0x42464F),
        Text = Hex(0xECEDEF),
        TextMuted = Hex(0xA2A6AE),
        TextFaint = Hex(0x6A6F78),
    };

    private static readonly Palette Light = new()
    {
        IsLight = true,
        Bg = Hex(0xF3F4F6),
        TitleBar = Hex(0xE4E6EA),
        Surface = Hex(0xFFFFFF),
        SurfaceHover = Hex(0xF0F1F4),
        SurfaceActive = Hex(0xE4E6EA),
        Border = Hex(0xDCDFE4),
        BorderStrong = Hex(0xC2C6CE),
        Input = Hex(0xEEF0F3),
        InputHover = Hex(0xE6E8EC),
        InputActive = Hex(0xDDE0E5),
        Button = Hex(0xE4E6EA),
        ButtonHover = Hex(0xD8DBE0),
        ButtonActive = Hex(0xCBCFD6),
        Text = Hex(0x1B1D21),
        TextMuted = Hex(0x5C616B),
        TextFaint = Hex(0x8E939C),
    };

    private static Palette _palette = Dark;
    private static bool _systemIsLight;
    private static long? _systemCheckedAt;

    public static Vector4 Bg => _palette.Bg;
    public static Vector4 TitleBar => _palette.TitleBar;
    public static Vector4 Surface => _palette.Surface;
    public static Vector4 SurfaceHover => _palette.SurfaceHover;
    public static Vector4 SurfaceActive => _palette.SurfaceActive;
    public static Vector4 Border => _palette.Border;
    public static Vector4 BorderStrong => _palette.BorderStrong;

    public static Vector4 Input => _palette.Input;
    public static Vector4 InputHover => _palette.InputHover;
    public static Vector4 InputActive => _palette.InputActive;
    public static Vector4 Button => _palette.Button;
    public static Vector4 ButtonHover => _palette.ButtonHover;
    public static Vector4 ButtonActive => _palette.ButtonActive;

    // Off while a window uses stock controls in the user's own Dalamud style, set per window by ThemedWindow
    public static bool Enabled { get; set; } = true;

    public static Vector4 Text => Enabled ? _palette.Text : StyleColor(ImGuiCol.Text);
    public static Vector4 TextMuted => Enabled ? _palette.TextMuted : StyleColor(ImGuiCol.TextDisabled);
    public static Vector4 TextFaint => Enabled ? _palette.TextFaint : StyleColor(ImGuiCol.TextDisabled);

    // The knob of a toggle that is off / on, and the tint on every other table row
    public static Vector4 KnobOff => _palette.IsLight ? Vector4.One : _palette.Text;
    public static Vector4 KnobOn => _palette.IsLight ? Vector4.One : _palette.TitleBar;
    public static Vector4 RowAlt => _palette.IsLight ? new Vector4(0f, 0f, 0f, 0.03f) : new Vector4(1f, 1f, 1f, 0.025f);

    public static AccentColor Current { get; private set; }
    public static Vector4 Accent { get; private set; }
    public static Vector4 AccentHover => Vector4.Lerp(Accent, _palette.IsLight ? new Vector4(0f, 0f, 0f, 1f) : Vector4.One, 0.14f) with { W = 1f };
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
        AccentSoft = Accent with { W = 0.16f };
    }

    public static void SetMode(ThemeMode mode)
    {
        var light = mode == ThemeMode.Light || (mode == ThemeMode.System && SystemIsLight());
        _palette = light ? Light : Dark;
    }

    // The Windows "app mode" color setting, re-read every couple of seconds
    private static bool SystemIsLight()
    {
        var now = Environment.TickCount64;
        if (_systemCheckedAt is { } checkedAt && now - checkedAt < 2000)
        {
            return _systemIsLight;
        }

        _systemCheckedAt = now;
        try
        {
            _systemIsLight = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is int value && value != 0;
        }
        catch (Exception)
        {
            _systemIsLight = false;
        }

        return _systemIsLight;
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
        scope.Color(ImGuiCol.TableRowBgAlt, RowAlt);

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

    private sealed class Palette
    {
        public bool IsLight { get; init; }
        public Vector4 Bg { get; init; }
        public Vector4 TitleBar { get; init; }
        public Vector4 Surface { get; init; }
        public Vector4 SurfaceHover { get; init; }
        public Vector4 SurfaceActive { get; init; }
        public Vector4 Border { get; init; }
        public Vector4 BorderStrong { get; init; }
        public Vector4 Input { get; init; }
        public Vector4 InputHover { get; init; }
        public Vector4 InputActive { get; init; }
        public Vector4 Button { get; init; }
        public Vector4 ButtonHover { get; init; }
        public Vector4 ButtonActive { get; init; }
        public Vector4 Text { get; init; }
        public Vector4 TextMuted { get; init; }
        public Vector4 TextFaint { get; init; }
    }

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
