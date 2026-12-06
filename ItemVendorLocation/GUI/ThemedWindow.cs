using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace ItemVendorLocation.GUI;

public abstract class ThemedWindow : Window
{
    private Theme.Scope? _theme;

    protected ThemedWindow(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None, bool forceMainWindow = false)
        : base(name, flags, forceMainWindow)
    {
    }

    protected float WindowPadding { get; init; } = Theme.Space.Lg;

    public override void PreDraw()
    {
        _theme = Theme.Push(WindowPadding);
    }

    public override void PostDraw()
    {
        _theme?.Dispose();
        _theme = null;
    }

    public sealed override void Draw()
    {
        if (!Flags.HasFlag(ImGuiWindowFlags.NoTitleBar))
        {
            Theme.TitleAccent();
        }

        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Theme.ContentFramePadding);
        try
        {
            DrawContent();
        }
        finally
        {
            ImGui.PopStyleVar();
        }
    }

    protected abstract void DrawContent();
}
