using System;
using System.Collections.Generic;
using System.Linq;
using CheapLoc;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using ItemVendorLocation.Models;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using System.Threading.Tasks;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Game.Text;
using ItemInfo = ItemVendorLocation.Models.ItemInfo;
using FFXIVClientStructs.FFXIV.Component.GUI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Inventory;
using Dalamud.Game.Inventory.InventoryEventArgTypes;

namespace ItemVendorLocation;

public class EntryPoint : IDalamudPlugin
{
    private readonly string _buttonName;

    public ItemLookup ItemLookup;
    public static string Name => "ItemVendorLocation";

    public const string _commandName = "/pvendor";

    private readonly WindowSystem _windowSystem;
    private readonly ExcelSheet<Item> _items;

    // Index of the "Shop Selling Price" line in the ItemDetail (item tooltip) string array
    private const int ShopSellingPriceStringIndex = 63;

    // The glamour dresser item panel is refreshed with 15 values, its notes text is at index 7
    private const int DresserDetailValueCount = 15;
    private const int DresserDetailNotesIndex = 7;

    // TODO: I'm keeping track of this in too many locations. It needs to be cleaned up.
    private static uint _currentItemId = 0;

    public EntryPoint(IDalamudPluginInterface pi)
    {
        _ = pi.Create<Service>();

        Localization.SetupLocalization(Service.ClientState.ClientLanguage);
        _buttonName = Loc.Localize("ContextMenuItem", "Vendor location");
        ItemLookup = new();
        Service.Plugin = this;
        Service.Configuration = pi.GetPluginConfig() as PluginConfiguration ?? new PluginConfiguration();
        GUI.Theme.SetAccent(Service.Configuration.Accent);
        Service.ChatTwoIpc = new(pi);
        Service.ChatTwoIpc.Enable();
        Service.ItemVendorLocationIpc = new();

        Service.HighlightObject = new();
        Service.HighlightMenus = new();
        Service.Teleporter = new();

        // Initialize the UI
        _windowSystem = new(typeof(EntryPoint).AssemblyQualifiedName);
        Service.SettingsUi = new();
        Service.VendorResultsUi = new();
        Service.ItemSearchUi = new();

        _items = Service.DataManager.GetExcelSheet<Item>()!;

        _windowSystem.AddWindow(Service.VendorResultsUi);
        _windowSystem.AddWindow(Service.SettingsUi);
        _windowSystem.AddWindow(Service.ItemSearchUi);

        Service.ChatTwoIpc.OnOpenChatTwoItemContextMenu += OnOpenChatTwoItemContextMenu;
        Service.ContextMenu.OnMenuOpened += ContextMenu_OnMenuOpened;
        Service.Interface.UiBuilder.Draw += _windowSystem.Draw;
        Service.Interface.UiBuilder.OpenConfigUi += OnOpenConfigUi;
        Service.GameInventory.InventoryChangedRaw += OnInventoryChanged;

        Service.AddonLifecycle.RegisterListener(AddonEvent.PreRequestedUpdate, "ItemDetail", OnItemDetailPreRequestedUpdate);
        Service.AddonLifecycle.RegisterListener(AddonEvent.PreRefresh, "MiragePrismPrismItemDetail", OnMiragePrismPrismItemDetailPreRefresh);

        _ = Service.CommandManager.AddHandler(_commandName, new(OnCommand)
        {
            HelpMessage = "Displays the Item Vendor Location config window",

        });
    }

    private void OnInventoryChanged(IReadOnlyCollection<InventoryEventArgs> events)
    {
        foreach (var e in events)
        {
            if ((e.Type == GameInventoryEvent.Changed || e.Type == GameInventoryEvent.Added) && e.Item.ItemId == _currentItemId)
            {
                Service.HighlightObject.ClearNpcInfo();
                Service.HighlightMenus.ClearAllInfo();
            }
        }
    }

    // Runs before the glamour dresser item panel reads its values, so the game lays out the added line itself
    private static unsafe void OnMiragePrismPrismItemDetailPreRefresh(AddonEvent type, AddonArgs args)
    {
        if (args is not AddonRefreshArgs refreshArgs || refreshArgs.AtkValueCount != DresserDetailValueCount)
        {
            return;
        }

        var notes = (AtkValue*)refreshArgs.AtkValues + DresserDetailNotesIndex;
        if (notes->Type != AtkValueType.ManagedString)
        {
            return;
        }

        var text = SeString.Parse(notes->String.AsSpan());
        if (!string.IsNullOrWhiteSpace(text.TextValue))
        {
            _ = text.Append(NewLinePayload.Payload);
            _ = text.Append(NewLinePayload.Payload);
        }

        var itemId = Utilities.CorrectItemId(AgentMiragePrismPrismItemDetail.Instance()->ItemId);
        _ = text.Append(Utilities.GetToolTipString(itemId));
        notes->SetManagedString(text.EncodeWithNullTerminator());
    }

    private void ContextMenu_OnMenuOpened(IMenuOpenedArgs args)
    {
        if (!Service.Configuration.ShowContextMenuItem)
        {
            return;
        }

        var itemInfos = Utilities.GetItemInfoFromContextMenu(args);
        if (itemInfos.Count == 0)
        {
            return;
        }

        foreach (var (itemInfo, isGlamour) in itemInfos)
        {
            var menuItem = new MenuItem
            {
                IsEnabled = true,
                IsReturn = false,
                IsSubmenu = false,
                Prefix = SeIconChar.BoxedLetterV,
                PrefixColor = 518,
            };

            if (isGlamour)
                menuItem.Name = _buttonName + "(Glamour)";
            else
                menuItem.Name = _buttonName;

            menuItem.OnClicked = _ => { ContextMenuCallback(itemInfo); };
            args.AddMenuItem(menuItem);
        }
    }

    private void OnCommand(string command, string args)
    {
        if (args.IsNullOrEmpty())
        {
            //Service.ItemSearchUi.IsOpen = true;
            Service.SettingsUi.IsOpen = true;
            return;
        }

        if (args == "config")
        {
            Service.SettingsUi.IsOpen = true;
            return;
        }

        _ = Task.Run(() =>
        {
            if (_items.Any(i => string.Equals(i.Name.ExtractText(), args, StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var itemDetails in _items.Where(i => string.Equals(i.Name.ExtractText(), args, StringComparison.OrdinalIgnoreCase))
                                                  .Select(item => ItemLookup.GetItemInfo(item.RowId)).Where(itemDetails => itemDetails != null))
                {
                    ShowSingleVendor(itemDetails!);
                }

                return;
            }

            var items = _items.Where(i => i.Name.ExtractText().Contains(args, StringComparison.OrdinalIgnoreCase)).ToList();
            switch (items.Count)
            {
                case 0:
                    Utilities.OutputChatLine($" No items found for \"{args}\"");
                    return;
                case > 20:
                    Utilities.OutputChatLine("You may want to refine your search");
                    break;
            }

            uint results = 0;
            foreach (var item in items)
            {
                if (results == Service.Configuration.MaxSearchResults)
                {
                    Utilities.OutputChatLine($"Displayed {Service.Configuration.MaxSearchResults}/{items.Count} matches.");
                    if (items.Count > Service.Configuration.MaxSearchResults)
                    {
                        Utilities.OutputChatLine("You may want to be more specific.");
                    }

                    break;
                }

                var itemDetails = ItemLookup.GetItemInfo(item.RowId);
                if (itemDetails == null)
                {
                    continue;
                }

                results++;
                ShowSingleVendor(itemDetails);
            }

            if (results == 0)
            {
                Utilities.OutputChatLine($"No vendors found for \"{args}\"");
            }
        });
    }

    private void OnOpenConfigUi()
    {
        Service.SettingsUi.IsOpen = true;
    }

    private void OnOpenChatTwoItemContextMenu(uint itemId)
    {
        if (!Service.Configuration.ShowContextMenuItem)
        {
            return;
        }

        var itemInfo = ItemLookup.GetItemInfo(itemId);
        if (itemInfo == null)
        {
            return;
        }

        if (ImGui.Selectable(_buttonName))
        {
            ContextMenuCallback(itemInfo);
        }
    }

    // Runs just before the item tooltip (ItemDetail addon) reads its string array,
    // so a line rewritten here is what the tooltip ends up showing.
    private unsafe void OnItemDetailPreRequestedUpdate(AddonEvent type, AddonArgs args)
    {
        var itemInfo = ItemLookup.GetItemInfo(Utilities.CorrectItemId((uint)Service.GameGui.HoveredItem));
        if (itemInfo == null)
        {
            return;
        }

        var stringArray = AtkStage.Instance()->GetStringArrayData(StringArrayType.ItemDetail);
        if (stringArray == null || stringArray->Size <= ShopSellingPriceStringIndex)
        {
            return;
        }

        var origPtr = stringArray->StringArray[ShopSellingPriceStringIndex];
        if (!origPtr.HasValue)
        {
            return;
        }

        var origText = SeString.Parse(origPtr.AsSpan()).TextValue;
        var colonIndex = origText.IndexOfAny(['：', ':']);
        // Avoid modification for items with no Shop Selling Price line (e.g. certain seasonal items)
        if (colonIndex == -1)
        {
            return;
        }

        string costStr;
        switch (itemInfo.Type)
        {
            case ItemType.GcShop:
                var npcInfos = itemInfo.NpcInfos;
                var playerGC = UIState.Instance()->PlayerState.GrandCompany;
                var otherGcVendorIds = Dictionaries.GcVendorIdMap.Values.Where(i => i != Dictionaries.GcVendorIdMap[playerGC]);
                // Only remove items if doing so doesn't remove all the results
                if (npcInfos.Any(i => !otherGcVendorIds.Contains(i.Id)))
                {
                    _ = npcInfos.RemoveAll(i => otherGcVendorIds.Contains(i.Id));
                }

                var info = npcInfos.First();
                costStr = $"{info.Costs[0].Item2} x{info.Costs[0].Item1}";
                break;
            case ItemType.SpecialShop:
                costStr = "Special Vendor";
                break;
            case ItemType.FcShop:
                costStr = $"FC Credits x{itemInfo.NpcInfos.First().Costs[0].Item1}";
                break;
            case ItemType.CollectableExchange:
                costStr = "Collectables Exchange Reward";
                break;
            default:
                return;
        }

        SeString newStr = string.Concat(origText.AsSpan(0, colonIndex), ": ", costStr);
        byte[] encoded = [.. newStr.Encode(), 0];
        // suppressUpdates: the addon is about to read this array anyway, so don't queue another update
        stringArray->SetValue(ShopSellingPriceStringIndex, encoded, false, true, true);
    }

    private static void ContextMenuCallback(ItemInfo itemInfo)
    {
        // filteredResults allows us to apply filters without modifying core data,
        // itemInfo is initialized once upon plugin load, so a filter would not
        // be able to be unchecked otherwise
        ItemInfo filteredResults = new()
        {
            AchievementDescription = itemInfo.AchievementDescription,
            Id = itemInfo.Id,
            Name = itemInfo.Name,
            Type = itemInfo.Type,
            NpcInfos = itemInfo.NpcInfos,
            SpecialShopCategory = itemInfo.SpecialShopCategory,
        };

        filteredResults.ApplyFilters();

        ResultDisplayHandler(filteredResults);
    }

    private static void ShowMultipleVendors(ItemInfo item)
    {
        Service.VendorResultsUi.SetItemToDisplay(item);
        Service.VendorResultsUi.IsOpen = true;
        Service.VendorResultsUi.Collapsed = false;
        Service.VendorResultsUi.CollapsedCondition = ImGuiCond.Once;
        Service.HighlightObject.SetNpcInfo([.. item.NpcInfos]);
        Service.HighlightMenus.SetItemInfo(item);
    }

    private static void ShowSingleVendor(ItemInfo item)
    {
        NpcInfo vendor;
        SeStringBuilder sb = new();
        try
        {
            vendor = item.NpcInfos.Where(i => i.Location != null).OrderBy(i => i.RequirementStatus).First();
        }
        catch (InvalidOperationException)
        {
            _ = sb.AddText("No NPCs with a location could be found for ");
            _ = sb.Append(SeString.CreateItemLink(item.Id, false));
            Utilities.OutputChatLine(sb.BuiltString);
            return;
        }

        _ = sb.Append(SeString.CreateItemLink(item.Id, false));
        _ = sb.AddText(" can be purchased from ");
        _ = sb.AddUiForeground(Service.Configuration.NPCNameChatColor);
        _ = sb.AddText(vendor.Name);
        _ = sb.AddUiForegroundOff();
        _ = sb.AddText(" at ");
        _ = sb.Append(SeString.CreateMapLink(vendor.Location.TerritoryType, vendor.Location.MapId, vendor.Location.MapX, vendor.Location.MapY));
        if (Service.Configuration.ShowTeleportButton && Service.Teleporter.FindNearestAetheryte(vendor.Location) != null)
        {
            _ = sb.AddText(" ");
            _ = sb.Append(Service.Teleporter.CreateChatLink(vendor));
        }

        Utilities.OutputChatLine(sb.BuiltString);
        Service.HighlightObject.SetNpcInfo([.. item.NpcInfos]);
        Service.HighlightMenus.SetItemInfo(item);

        if (vendor.Requirements != null)
        {
            foreach (var requirement in vendor.Requirements.Where(r => r.Status != RequirementStatus.Met))
            {
                Utilities.OutputChatLine($"Requires: {requirement.Description}");
            }
        }
    }

    private static void ResultDisplayHandler(ItemInfo item)
    {
        _currentItemId = item.Id;
        var viewType = Service.Configuration.ResultsViewType;
        if (Service.Configuration.SearchDisplayModifier != VirtualKey.NO_KEY && Service.KeyState.GetRawValue(Service.Configuration.SearchDisplayModifier) == 1)
        {
            viewType = viewType == ResultsViewType.Single ? ResultsViewType.Multiple : ResultsViewType.Single;
        }

        if (viewType == ResultsViewType.Multiple)
        {
            ShowMultipleVendors(item);
        }
        else
        {
            ShowSingleVendor(item);
        }
    }

    #region IDisposable Support

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        Service.AddonLifecycle.UnregisterListener(AddonEvent.PreRequestedUpdate, "ItemDetail", OnItemDetailPreRequestedUpdate);
        Service.AddonLifecycle.UnregisterListener(AddonEvent.PreRefresh, "MiragePrismPrismItemDetail", OnMiragePrismPrismItemDetailPreRefresh);

        Service.ChatTwoIpc.OnOpenChatTwoItemContextMenu -= OnOpenChatTwoItemContextMenu;
        Service.ChatTwoIpc.Disable();
        Service.ItemVendorLocationIpc.Dispose();
        Service.HighlightObject.Dispose();
        Service.HighlightMenus.Dispose();
        Service.Teleporter.Dispose();

        _ = Service.CommandManager.RemoveHandler(_commandName);
        Service.ContextMenu.OnMenuOpened -= ContextMenu_OnMenuOpened;

        Service.Interface.UiBuilder.Draw -= _windowSystem.Draw;
        Service.Interface.UiBuilder.OpenConfigUi -= OnOpenConfigUi;
        Service.GameInventory.InventoryChangedRaw -= OnInventoryChanged;
        _windowSystem.RemoveAllWindows();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    #endregion
}