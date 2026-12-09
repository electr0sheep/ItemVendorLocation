using Dalamud.Interface.Windowing;
using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Lumina.Excel.Sheets;
using System.Linq;
using Dalamud.Game.ClientState.Keys;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Dalamud.Bindings.ImGui;

namespace ItemVendorLocation.GUI;

public class SettingsWindow : ThemedWindow
{
    private const float ControlWidth = 200f;
    private const int ChatColorsPerRow = 16;

    // In the order of the ThemeMode values
    private static readonly string[] ThemeModeNames = ["System Default", "Light", "Dark"];

    // In the order of the MenuHighlightStyle values
    private static readonly string[] MenuHighlightStyleNames = ["Row", "Text Color"];

    // UIColor rows by id, and the first row of each distinct colour for the picker.
    private Dictionary<uint, uint>? _uiColors;
    private List<(uint RowId, uint Rgba)>? _chatColorChoices;

    public SettingsWindow() : base("Item Vendor Location Settings###ItemVendorLocationSettings")
    {
        RespectCloseHotkey = true;

        SizeCondition = ImGuiCond.FirstUseEver;
        Size = new Vector2(620, 720);
        SizeConstraints = new WindowSizeConstraints()
        {
            MinimumSize = new(520, 300),
            MaximumSize = new(-1, -1),
        };
    }

    protected override void DrawContent()
    {
#if DEBUG
        DrawDebug();
#endif
        DrawResults();
        DrawHighlighting();
        DrawContextMenu();
        DrawChat();
        DrawAppearance();
    }

#if DEBUG
    private static void DrawDebug()
    {
        using var card = Widgets.Card("debug");
        Widgets.Heading(FontAwesomeIcon.Bug, "Debug");

        ImGui.SetNextItemWidth(Theme.Px(ControlWidth));
        var num = Service.Configuration.BuildDebugVendorInfo;
        if (ImGui.InputInt("NPC ID", ref num))
        {
            Service.Configuration.BuildDebugVendorInfo = num;
            Service.Configuration.Save();
        }
        if (ImGui.Button("Build Debug Vendor Info"))
        {
            Service.Plugin.ItemLookup.BuildDebugVendorInfo((uint)num);
        }
        ImGui.SameLine();
        if (ImGui.Button("Build NPC location"))
        {
            Service.Plugin.ItemLookup.BuildDebugNpcLocation((uint)num);
        }
    }
#endif

    private static void DrawResults()
    {
        using var card = Widgets.Card("results");
        Widgets.Heading(FontAwesomeIcon.ListUl, "Results");

        var controlWidth = Theme.Px(ControlWidth);

        var resultsViewTypeNames = Enum.GetNames<ResultsViewType>();
        var resultsViewTypeValues = Enum.GetValues<ResultsViewType>();
        var selectedResultsViewType = Array.IndexOf(resultsViewTypeValues, Service.Configuration.ResultsViewType);
        Widgets.SettingLabel("Results View Type", @"How the plugin displays vendor location results.

Single will pick the first result and print it to your chat window.

Multiple will display the results in a popup window. If you leave it as this the plugin will function as it did before with no changes.", controlWidth);
        if (ImGui.Combo("##ResultsViewType", ref selectedResultsViewType, resultsViewTypeNames, resultsViewTypeNames.Length))
        {
            Service.Configuration.ResultsViewType = resultsViewTypeValues[selectedResultsViewType];
            Service.Configuration.Save();
        }

        var keyNames = Service.KeyState.GetValidVirtualKeys().Select(i => i.GetFancyName()).ToArray();
        keyNames = [.. keyNames.Prepend("None")];
        var keyValues = Service.KeyState.GetValidVirtualKeys().ToArray();
        keyValues = [.. keyValues.Prepend(VirtualKey.NO_KEY)];
        var selectedKey = Array.IndexOf(keyValues, Service.Configuration.SearchDisplayModifier);
        Widgets.SettingLabel("Results View Type Modifier", @"Changes the Results View Type when held.", controlWidth);
        if (ImGui.Combo("##ResultsViewTypeModifier", ref selectedKey, keyNames, keyNames.Length))
        {
            Service.Configuration.SearchDisplayModifier = keyValues[selectedKey];
            Service.Configuration.Save();
        }

        int maxSearchResults = Service.Configuration.MaxSearchResults;
        Widgets.SettingLabel("Max Search Results", @"The max number of search results when using the text command to prevent chat spam.

Max allowable is 50.", controlWidth);
        if (ImGui.InputInt("##MaxSearchResults", ref maxSearchResults))
        {
            if (maxSearchResults is <= 50 and >= 1)
            {
                Service.Configuration.MaxSearchResults = (ushort)maxSearchResults;
                Service.Configuration.Save();
            }
        }

        var filterDuplicates = Service.Configuration.FilterDuplicates;
        if (ToggleSetting("Filter Duplicates", ref filterDuplicates, @"If enabled, will filter duplicate vendors by location"))
        {
            Service.Configuration.FilterDuplicates = filterDuplicates;
            Service.Configuration.Save();
        }

        var filterGCResults = Service.Configuration.FilterGCResults;
        if (ToggleSetting("Filter GC Results", ref filterGCResults, @"If enabled, will only show your own GC vendor"))
        {
            Service.Configuration.FilterGCResults = filterGCResults;
            Service.Configuration.Save();
        }

        var filterNPCsWithNoLocation = Service.Configuration.FilterNPCsWithNoLocation;
        if (ToggleSetting("Filter Results With No Location", ref filterNPCsWithNoLocation, @"If enabled, will only show npcs with a location"))
        {
            Service.Configuration.FilterNPCsWithNoLocation = filterNPCsWithNoLocation;
            Service.Configuration.Save();
        }

        var excludeIrregularTomestoneVendors = Service.Configuration.ExcludeIrregularTomestoneVendors;
        if (ToggleSetting("Exclude Irregular Tomestone Vendors", ref excludeIrregularTomestoneVendors, @"If enabled, will leave out the itinerant moogles, who trade for Irregular Tomestones (Moogle Treasure Trove).

Items only they sell will no longer be treated as sold by a vendor."))
        {
            Service.Configuration.ExcludeIrregularTomestoneVendors = excludeIrregularTomestoneVendors;
            Service.Configuration.Save();
        }

        var showShopName = Service.Configuration.ShowShopName;
        if (ToggleSetting("Show Shop Info", ref showShopName, @"If enabled, will show shop name info e.g. 'Purchase Disciple of Magic Gear - Purchase Gear (Lv. 20-29)'"))
        {
            Service.Configuration.ShowShopName = showShopName;
            Service.Configuration.Save();
        }

        var showTeleportButton = Service.Configuration.ShowTeleportButton;
        if (ToggleSetting("Show Teleport Button", ref showTeleportButton, @"If enabled, will show a teleport button next to vendor locations, and a Teleport link in chat results.

Clicking it flags the vendor on your map and teleports you to the nearest aetheryte you are attuned to."))
        {
            Service.Configuration.ShowTeleportButton = showTeleportButton;
            Service.Configuration.Save();
        }
    }

    private static void DrawHighlighting()
    {
        using var card = Widgets.Card("highlighting");
        Widgets.Heading(FontAwesomeIcon.Highlighter, "Highlighting");

        var highlightSelectedNpc = Service.Configuration.HighlightSelectedNpc;
        if (ToggleSetting("Highlight selected npc", ref highlightSelectedNpc, @"If enabled, will highlight npcs that sell last item searched for once they are visible on-screen"))
        {
            Service.Configuration.HighlightSelectedNpc = highlightSelectedNpc;
            Service.Framework.Run(() => Service.HighlightObject.ToggleHighlight(highlightSelectedNpc));
            Service.Configuration.Save();
        }

        var highlightColorNames = Enum.GetNames<ObjectHighlightColor>();
        var highlightColorValues = Enum.GetValues<ObjectHighlightColor>();
        var selectedHighlightColor = Array.IndexOf(highlightColorValues, Service.Configuration.HighlightColor);
        Widgets.RightControl("Highlight Color", Theme.Px(150f));
        if (ImGui.Combo("##HighlightColor", ref selectedHighlightColor, highlightColorNames, highlightColorNames.Length))
        {
            Service.Configuration.HighlightColor = (ObjectHighlightColor)selectedHighlightColor;
            Service.Configuration.Save();
        }

        var highlightMenuSelections = Service.Configuration.HighlightMenuSelections;
        if (ToggleSetting("Highlight menu selections", ref highlightMenuSelections, @"If enabled, will highlight menu selections so items are easier to find."))
        {
            Service.Configuration.HighlightMenuSelections = highlightMenuSelections;
            Service.Configuration.Save();
        }

        // this part seems dumb to me, but it works
        var selectedShopHighlightColor = Service.Configuration.ShopHighlightColor;
        Widgets.RightControl("Highlight Color", ImGui.GetFrameHeight());
        selectedShopHighlightColor = ImGuiComponents.ColorPickerWithPalette(1, "Highlight Color", selectedShopHighlightColor, ImGuiColorEditFlags.NoAlpha);
        if (selectedShopHighlightColor != Service.Configuration.ShopHighlightColor)
        {
            Service.Configuration.ShopHighlightColor = selectedShopHighlightColor;
            Service.Configuration.Save();
        }

        var menuHighlightStyles = Enum.GetValues<MenuHighlightStyle>();
        var selectedMenuHighlightStyle = Array.IndexOf(menuHighlightStyles, Service.Configuration.MenuHighlightStyle);
        Widgets.SettingLabel("Menu Highlight Style", @"How menu selections are highlighted.

Row colors the whole row, like the game does when you hover over it.

Text Color colors the text instead.", Theme.Px(150f));
        if (ImGui.Combo("##MenuHighlightStyle", ref selectedMenuHighlightStyle, MenuHighlightStyleNames, MenuHighlightStyleNames.Length))
        {
            Service.Configuration.MenuHighlightStyle = menuHighlightStyles[selectedMenuHighlightStyle];
            Service.Configuration.Save();
        }
    }

    private static void DrawContextMenu()
    {
        using var card = Widgets.Card("contextmenu");
        Widgets.Heading(FontAwesomeIcon.Bars, "Context Menu");

        var showContextMenuItem = Service.Configuration.ShowContextMenuItem;
        if (ToggleSetting("Show Vendor Location Entry", ref showContextMenuItem, @"If enabled, will add a 'Vendor location' entry to the context menu of items sold by vendors.

Searching with /pvendor works either way."))
        {
            Service.Configuration.ShowContextMenuItem = showContextMenuItem;
            Service.Configuration.Save();
        }
    }

    private void DrawChat()
    {
        using var card = Widgets.Card("chat");
        Widgets.Heading(FontAwesomeIcon.Comment, "Chat");

        Widgets.SettingLabel("NPC Name Text Color", @"The chat text color of the NPC name when searching via /pvendor.", Theme.Px(60f));
        DrawChatColorPicker(Theme.Px(60f));
    }

    // Lists the colors defined in the UIColor sheet as swatches.
    private void DrawChatColorPicker(float width)
    {
        if (_uiColors == null || _chatColorChoices == null)
        {
            var rows = Service.DataManager.GetExcelSheet<UIColor>().ToList();
            _uiColors = rows.ToDictionary(i => i.RowId, i => i.ClassicFF);
            _chatColorChoices = rows.DistinctBy(i => i.ClassicFF).Select(i => (RowId: i.RowId, Rgba: i.ClassicFF)).ToList();
        }

        const ImGuiColorEditFlags flags = ImGuiColorEditFlags.NoAlpha | ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoDragDrop;
        const string popup = "NpcNameChatColors";

        var current = _uiColors.GetValueOrDefault(Service.Configuration.NPCNameChatColor);
        if (ImGui.ColorButton("##NpcNameChatColor", ToColor(current), flags, new Vector2(width, ImGui.GetFrameHeight())))
        {
            ImGui.OpenPopup(popup);
        }

        if (!ImGui.BeginPopup(popup))
        {
            return;
        }

        var swatch = new Vector2(Theme.Px(20f));
        for (var i = 0; i < _chatColorChoices.Count; i++)
        {
            var (rowId, rgba) = _chatColorChoices[i];
            if (i % ChatColorsPerRow != 0)
            {
                ImGui.SameLine(0f, Theme.Px(Theme.Space.Xs));
            }

            if (ImGui.ColorButton($"##UIColor{rowId}", ToColor(rgba), flags, swatch))
            {
                Service.Configuration.NPCNameChatColor = (ushort)rowId;
                Service.Configuration.Save();
                ImGui.CloseCurrentPopup();
            }

            if (rgba == current)
            {
                ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), Theme.U32(Theme.Text), Theme.Px(4f), ImDrawFlags.None, Theme.Px(2f));
            }
        }

        ImGui.EndPopup();
    }

    // UIColor stores RGBA with red in the high byte.
    private static Vector4 ToColor(uint rgba)
    {
        return new Vector4((rgba >> 24) & 0xFF, (rgba >> 16) & 0xFF, (rgba >> 8) & 0xFF, rgba & 0xFF) / 255f;
    }

    private static void DrawAppearance()
    {
        using var card = Widgets.Card("appearance");
        Widgets.Heading(FontAwesomeIcon.Palette, "Appearance");

        var useCustomUi = Service.Configuration.UseCustomUi;
        if (ToggleSetting("Use Custom UI", ref useCustomUi, @"If enabled, the plugin's windows use their own look.

If disabled, they use standard controls and follow your Dalamud style."))
        {
            Service.Configuration.UseCustomUi = useCustomUi;
            Service.Configuration.Save();
        }

        if (!Theme.Enabled)
        {
            return;
        }

        var themeModes = Enum.GetValues<ThemeMode>();
        var selectedThemeMode = Array.IndexOf(themeModes, Service.Configuration.ThemeMode);
        Widgets.SettingLabel("Theme", @"System Default follows the app mode in your Windows color settings.", Theme.Px(ControlWidth));
        if (ImGui.Combo("##ThemeMode", ref selectedThemeMode, ThemeModeNames, ThemeModeNames.Length))
        {
            Service.Configuration.ThemeMode = themeModes[selectedThemeMode];
            Service.Configuration.Save();
        }

        ImGui.AlignTextToFramePadding();
        ImGui.Text("Accent Color");
        foreach (var accent in Enum.GetValues<AccentColor>())
        {
            ImGui.SameLine(0f, Theme.Px(Theme.Space.Xs));
            if (!Widgets.Swatch($"accent{accent}", Theme.ColorOf(accent), accent == Theme.Current, accent.ToString()))
            {
                continue;
            }

            Theme.SetAccent(accent);
            Service.Configuration.Accent = accent;
            Service.Configuration.Save();
        }
    }

    private static bool ToggleSetting(string label, ref bool value, string help)
    {
        var changed = Widgets.Toggle(label, ref value);
        ImGui.SameLine(0f, Theme.Px(Theme.Space.Sm));
        Widgets.HelpMarker(help);
        return changed;
    }
}
