using System;
using System.Linq;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.Windowing;
using ItemVendorLocation.Models;
using System.Numerics;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;

namespace ItemVendorLocation.GUI;

public class VendorResultsWindow : ThemedWindow
{
    private const FontAwesomeIcon TeleportIcon = FontAwesomeIcon.LocationArrow;

    private const int MaxColumns = 8;

    private ItemInfo _itemToDisplay;
    private bool _showTeleportSlot;

    // Width each column needs, measured while drawing so the table knows when it has to scroll sideways
    private readonly float[] _columnWidths = new float[MaxColumns];
    private readonly float[] _headerWidths = new float[MaxColumns];
    private readonly float[] _drawnWidths = new float[MaxColumns];
    private int _columnsSetUp;
    private bool _cellOpen;
    private bool _cellVisible;

    public VendorResultsWindow() : base("Item Vendor Location")
    {
        WindowPadding = Theme.Space.Md;
        SizeConstraints = new WindowSizeConstraints()
        {
            MinimumSize = new(460, 190),
            MaximumSize = new(-1, -1),
        };

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Cog,
            IconOffset = new Vector2(2, 1),
            Click = _ => Service.SettingsUi.Toggle(),
            ShowTooltip = () => ImGui.SetTooltip("Open settings"),
        });
    }

    private void DrawTableRow(NpcInfo npcInfo, string shopName, NpcLocation location, string costStr, bool showRequirements)
    {
        ImGui.TableNextRow();
        NextCell();
#if DEBUG
        ImGui.AlignTextToFramePadding();
        ImGui.Text(npcInfo.Id.ToString());
        NextCell();
#endif
        ImGui.AlignTextToFramePadding();
        ImGui.Text(npcInfo.Name);
        NextCell();
        if (Service.Configuration.ShowShopName && _itemToDisplay.HasShopNames())
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text(shopName ?? "");
            NextCell();
        }

        DrawTeleportSlot(npcInfo, location);
        if (location != null)
        {
            if (location.TerritoryType == 282)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.Text("Player Housing");
            }
            else
            {
                // The <i>Endeavor</i> fix
                string placeString = location.TerritoryExcel.PlaceName.Value.Name.ExtractText();
                placeString = placeString.Replace("\u0002", "");
                placeString = placeString.Replace("\u001a", "");
                placeString = placeString.Replace("\u0003", "");
                placeString = placeString.Replace("\u0001", "");

                placeString = $"{placeString} ({location.MapX:F1}, {location.MapY:F1})";

                // need to use an ID here, the armorer/blacksmith vendors have the same location, resulting in a problem otherwise
                if (Widgets.LinkButton($"location{npcInfo.Id}", FontAwesomeIcon.MapMarkerAlt, placeString))
                {
                    Service.HighlightObject.SetNpcInfo([npcInfo]);
                    _ = Service.GameGui.OpenMapWithMapLink(new(location.TerritoryType, location.MapId, location.MapX, location.MapY, 0f));
                }

                var isHoveringButton = ImGui.IsItemHovered();

                if (isHoveringButton)
                {
                    ImGui.SetTooltip("Open map");
                    if (ImGui.IsMouseReleased(ImGuiMouseButton.Right))
                    {
                        ImGui.SetClipboardText($"{_itemToDisplay.Name} -> {npcInfo.Name}@{placeString}, costs {costStr}");
                        Service.NotificationManager.AddNotification(new()
                        {
                            Content = "Copied vendor info to clipboard",
                            Title = "ItemVendorLocation",
                            Type = NotificationType.Success,
                        });
                    }
                }
            }
        }
        else
        {
            ImGui.AlignTextToFramePadding();
            Widgets.Text("No location", Theme.TextMuted);
        }

        NextCell();

        DrawCosts(npcInfo, costStr);

        if (_itemToDisplay.Type == ItemType.Achievement)
        {
            NextCell();
            ImGui.AlignTextToFramePadding();
            ImGui.Text(_itemToDisplay.AchievementDescription);
        }

        if (showRequirements)
        {
            NextCell();
            if (npcInfo.Requirements != null)
            {
                foreach (var requirement in npcInfo.Requirements)
                {
                    DrawRequirement(requirement);
                }
            }
        }

        EndCell();
    }

    private void NextCell()
    {
        EndCell();
        _cellVisible = ImGui.TableNextColumn();
        ImGui.BeginGroup();
        _cellOpen = true;
    }

    private void EndCell()
    {
        if (!_cellOpen)
        {
            return;
        }

        _cellOpen = false;
        ImGui.EndGroup();
        var column = ImGui.TableGetColumnIndex();
        if (_cellVisible && column is >= 0 and < MaxColumns)
        {
            _drawnWidths[column] = MathF.Max(_drawnWidths[column], ImGui.GetItemRectSize().X);
        }
    }

    private void SetupColumn(string label)
    {
        ImGui.TableSetupColumn(label);
        _headerWidths[_columnsSetUp] = ImGui.CalcTextSize(label).X;
        _drawnWidths[_columnsSetUp] = -1f;
        _columnsSetUp++;
    }

    // 0 lets the columns share the visible width, a wider value makes the table scroll sideways
    private float GetScrollWidth(int columnCount, float available)
    {
        var style = ImGui.GetStyle();
        var needed = 0f;
        for (var i = 0; i < columnCount; i++)
        {
            needed += _columnWidths[i] + (style.CellPadding.X * 2f) + 1f;
        }

        return needed > available - style.ScrollbarSize ? MathF.Max(needed, available) : 0f;
    }

    // Costs paid with an item become buttons that link the item in chat
    private static void DrawCosts(NpcInfo npcInfo, string costStr)
    {
        if (npcInfo.Costs == null || npcInfo.Costs.All(cost => cost.ItemId == 0))
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text(costStr.TrimEnd());
            return;
        }

        for (var i = 0; i < npcInfo.Costs.Count; i++)
        {
            var cost = npcInfo.Costs[i];
            var label = $"{cost.Name} x{cost.Amount}";
            if (cost.ItemId == 0)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.Text(label);
                continue;
            }

            if (Widgets.LinkButton($"cost{npcInfo.Id}_{i}", FontAwesomeIcon.Link, label))
            {
                Utilities.OutputChatLine(SeString.CreateItemLink(cost.ItemId, false));
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Link in chat");
            }
        }
    }

    private static void DrawRequirement(Requirement requirement)
    {
        ImGui.AlignTextToFramePadding();
        var status = requirement.Status;
        if (status == RequirementStatus.Unknown)
        {
            ImGui.Text(requirement.Description);
        }
        else
        {
            ImGui.TextColored(status == RequirementStatus.Met ? ImGuiColors.HealerGreen : ImGuiColors.DalamudRed, requirement.Description);
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(status switch
            {
                RequirementStatus.Met => "You meet this requirement",
                RequirementStatus.NotMet => "You don't meet this requirement yet",
                _ => Service.UnlockState.IsAchievementListLoaded
                    ? "Can't tell whether you meet this. Check your rank under Travel > Shared FATE."
                    : "Can't tell whether you meet this yet. Open your Achievements window to load your progress.",
            });
        }
    }

    public override void PreOpenCheck()
    {
        if (_itemToDisplay != null)
        {
            return;
        }

        IsOpen = false;
    }

    protected override void DrawContent()
    {
        DrawHeader();

        var cardHeight = MathF.Max(ImGui.GetContentRegionAvail().Y, Theme.Px(60f));
        using var card = Widgets.Card("VendorListChild", 0f, cardHeight, Theme.Space.Sm);
        if (!Theme.Enabled)
        {
            DrawTable();
            return;
        }

        // Compact frames inside the table, so a row is only as tall as its location button.
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Theme.Px(10f, 3f));
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, Theme.Px(10f, 4f));
        try
        {
            DrawTable();
        }
        finally
        {
            ImGui.PopStyleVar(2);
        }
    }

    private void DrawHeader()
    {
        var vendorCount = _itemToDisplay.NpcInfos.Count;
        const string help = "You can right-click the map button to copy vendor info to clipboard";

        ImGui.AlignTextToFramePadding();
        ImGui.Text(_itemToDisplay.Name);
        ImGui.SameLine(0f, Theme.Px(Theme.Space.Sm));
        Widgets.Badge(vendorCount == 1 ? "1 vendor" : $"{vendorCount} vendors");
        ImGui.SameLine(0f, Theme.Px(Theme.Space.Sm));
        Widgets.HelpMarker(help);
    }

    private void DrawTable()
    {
        var columnCount = 3;
#if DEBUG
        columnCount++;
#endif
        if (_itemToDisplay.Type == ItemType.Achievement)
        {
            columnCount++;
        }

        if (Service.Configuration.ShowShopName && _itemToDisplay.HasShopNames())
        {
            columnCount++;
        }

        var showRequirements = _itemToDisplay.NpcInfos.Any(npc => npc.Requirements != null);
        if (showRequirements)
        {
            columnCount++;
        }

        const ImGuiTableFlags tableFlags = ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollX | ImGuiTableFlags.ScrollY | ImGuiTableFlags.PadOuterX;
        var available = ImGui.GetContentRegionAvail();
        if (!ImGui.BeginTable("Vendors", columnCount, tableFlags, available, GetScrollWidth(columnCount, available.X)))
        {
            return;
        }

        _columnsSetUp = 0;

        ImGui.TableSetupScrollFreeze(0, 1);
#if DEBUG
        SetupColumn("NPC ID");
#endif
        SetupColumn("NPC Name");
        if (Service.Configuration.ShowShopName && _itemToDisplay.HasShopNames())
        {
            SetupColumn("Shop Name");
        }

        SetupColumn("Location");
        SetupColumn(_itemToDisplay.Type == ItemType.CollectableExchange ? "Exchange Rate" : "Cost");

        if (_itemToDisplay.Type == ItemType.Achievement)
        {
            SetupColumn("Obtain Requirement");
        }

        if (showRequirements)
        {
            SetupColumn("Requirement");
        }

        ImGui.TableHeadersRow();

        _showTeleportSlot = Service.Configuration.ShowTeleportButton
            && _itemToDisplay.NpcInfos.Any(npc => npc.Location != null && Service.Teleporter.FindNearestAetheryte(npc.Location) != null);
        foreach (var npcInfo in _itemToDisplay.NpcInfos)
        {
            string costStr;
            if (_itemToDisplay.Type == ItemType.CollectableExchange)
            {
                costStr = npcInfo.Costs.Aggregate("", (current, cost) => current + $"{cost.Name} will yield {cost.Amount}\n");
            }
            else
            {
                costStr = npcInfo.Costs.Aggregate("", (current, cost) => current + $"{cost.Name} x{cost.Amount}, ");
                costStr = costStr.Length > 0 ? costStr[..^2] : "";
            }

            DrawTableRow(npcInfo, npcInfo.ShopName, npcInfo.Location, costStr, showRequirements);
        }

        ImGui.EndTable();

        for (var i = 0; i < columnCount; i++)
        {
            // a column scrolled out of view draws nothing, so it keeps the width it had
            if (_drawnWidths[i] >= 0f)
            {
                _columnWidths[i] = MathF.Max(_drawnWidths[i], _headerWidths[i]);
            }
        }
    }

    private void DrawTeleportSlot(NpcInfo npcInfo, NpcLocation location)
    {
        if (!_showTeleportSlot)
        {
            return;
        }

        if (location != null && Service.Teleporter.FindNearestAetheryte(location) is { } aetheryte)
        {
            var themed = Theme.Enabled;
            if (themed)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Accent);
            }

            var clicked = ImGuiComponents.IconButton($"teleport{npcInfo.Id}", TeleportIcon);
            if (themed)
            {
                ImGui.PopStyleColor();
            }

            if (clicked)
            {
                Service.HighlightObject.SetNpcInfo([npcInfo]);
                Service.Teleporter.TeleportNear(location);
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

                ImGui.SetTooltip($"Teleport to {aetheryte.PlaceName.Value.Name.ExtractText()}");
            }
        }
        else
        {
            ImGui.Dummy(new Vector2(TeleportButtonWidth(), ImGui.GetFrameHeight()));
        }

        ImGui.SameLine();
    }

    private static float TeleportButtonWidth()
    {
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            return ImGui.CalcTextSize(TeleportIcon.ToIconString()).X + (ImGui.GetStyle().FramePadding.X * 2f);
        }
    }

    public void SetItemToDisplay(ItemInfo item)
    {
        _itemToDisplay = item;
        Array.Clear(_columnWidths);
    }
}
