using System.Linq;
using Dalamud.Interface.Windowing;
using ItemVendorLocation.Models;
using System.Numerics;
using Dalamud.Interface.Components;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;

namespace ItemVendorLocation.GUI;

public class VendorResultsWindow : Window
{
    private ItemInfo _itemToDisplay;

    public VendorResultsWindow() : base("Item Vendor Location")
    {
        SizeConstraints = new WindowSizeConstraints()
        {
            MinimumSize = new(409, 120),
            MaximumSize = new(-1, -1),
        };
    }

    private void DrawTableRow(NpcInfo npcInfo, string shopName, NpcLocation location, string costStr, bool showRequirements)
    {
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn();
#if DEBUG
        ImGui.Text(npcInfo.Id.ToString());
        _ = ImGui.TableNextColumn();
#endif
        ImGui.Text(npcInfo.Name);
        _ = ImGui.TableNextColumn();
        if (Service.Configuration.ShowShopName && _itemToDisplay.HasShopNames())
        {
            ImGui.Text(shopName ?? "");
            _ = ImGui.TableNextColumn();
        }

        if (location != null)
        {
            if (location.TerritoryType == 282)
            {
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
                if (ImGui.Button($"{placeString}###{npcInfo.Id}"))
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
            ImGui.Text("No location");
        }

        _ = ImGui.TableNextColumn();

        ImGui.Text(costStr);

        if (_itemToDisplay.Type == ItemType.Achievement)
        {
            _ = ImGui.TableNextColumn();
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

    public override void Draw()
    {
        ImGui.Text($"{_itemToDisplay.Name} Vendor list:");
        ImGuiComponents.HelpMarker("You can right-click the button to copy vendor info to clipboard");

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

        if (!ImGui.BeginChild("VendorListChild"))
            return;
        if (!ImGui.BeginTable("Vendors", columnCount, ImGuiTableFlags.Borders | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY, new(-1, -1)))
            return;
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
        ImGui.EndChild();
    }

    public void SetItemToDisplay(ItemInfo item)
    {
        _itemToDisplay = item;
    }
}