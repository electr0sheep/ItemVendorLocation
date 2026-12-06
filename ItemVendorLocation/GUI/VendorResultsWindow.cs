using System;
using System.Linq;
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

    private ItemInfo _itemToDisplay;
    private bool _showTeleportSlot;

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
        _ = ImGui.TableNextColumn();
#if DEBUG
        ImGui.AlignTextToFramePadding();
        ImGui.Text(npcInfo.Id.ToString());
        _ = ImGui.TableNextColumn();
#endif
        ImGui.AlignTextToFramePadding();
        ImGui.Text(npcInfo.Name);
        _ = ImGui.TableNextColumn();
        if (Service.Configuration.ShowShopName && _itemToDisplay.HasShopNames())
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text(shopName ?? "");
            _ = ImGui.TableNextColumn();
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

        _ = ImGui.TableNextColumn();

        ImGui.AlignTextToFramePadding();
        ImGui.Text(costStr.TrimEnd());

        if (_itemToDisplay.Type == ItemType.Achievement)
        {
            _ = ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.Text(_itemToDisplay.AchievementDescription);
        }

        if (showRequirements)
        {
            _ = ImGui.TableNextColumn();
            if (npcInfo.Requirements != null)
            {
                foreach (var requirement in npcInfo.Requirements)
                {
                    DrawRequirement(requirement);
                }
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
        const string help = "You can right-click the button to copy vendor info to clipboard";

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

        const ImGuiTableFlags tableFlags = ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.PadOuterX;
        if (!ImGui.BeginTable("Vendors", columnCount, tableFlags, ImGui.GetContentRegionAvail()))
        {
            return;
        }

        ImGui.TableSetupScrollFreeze(0, 1);
#if DEBUG
        ImGui.TableSetupColumn("NPC ID");
#endif
        ImGui.TableSetupColumn("NPC Name");
        if (Service.Configuration.ShowShopName && _itemToDisplay.HasShopNames())
        {
            ImGui.TableSetupColumn("Shop Name");
        }

        ImGui.TableSetupColumn("Location");
        ImGui.TableSetupColumn(_itemToDisplay.Type == ItemType.CollectableExchange ? "Exchange Rate" : "Cost");

        if (_itemToDisplay.Type == ItemType.Achievement)
        {
            ImGui.TableSetupColumn("Obtain Requirement");
        }

        if (showRequirements)
        {
            ImGui.TableSetupColumn("Requirement");
        }

        ImGui.TableHeadersRow();

        _showTeleportSlot = Service.Configuration.ShowTeleportButton
            && _itemToDisplay.NpcInfos.Any(npc => npc.Location != null && Service.Teleporter.FindNearestAetheryte(npc.Location) != null);
        foreach (var npcInfo in _itemToDisplay.NpcInfos)
        {
            string costStr;
            if (_itemToDisplay.Type == ItemType.CollectableExchange)
            {
                costStr = npcInfo.Costs.Aggregate("", (current, cost) => current + $"{cost.Item2} will yield {cost.Item1}\n");
            }
            else
            {
                costStr = npcInfo.Costs.Aggregate("", (current, cost) => current + $"{cost.Item2} x{cost.Item1}, ");
                costStr = costStr.Length > 0 ? costStr[..^2] : "";
            }

            DrawTableRow(npcInfo, npcInfo.ShopName, npcInfo.Location, costStr, showRequirements);
        }

        ImGui.EndTable();
    }

    private void DrawTeleportSlot(NpcInfo npcInfo, NpcLocation location)
    {
        if (!_showTeleportSlot)
        {
            return;
        }

        if (location != null && Service.Teleporter.FindNearestAetheryte(location) is { } aetheryte)
        {
            if (ImGuiComponents.IconButton($"teleport{npcInfo.Id}", TeleportIcon))
            {
                Service.HighlightObject.SetNpcInfo([npcInfo]);
                Service.Teleporter.TeleportNear(location);
            }

            if (ImGui.IsItemHovered())
            {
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
    }
}
