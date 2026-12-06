using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using ItemVendorLocation.Models;
using Lumina.Excel.Sheets;
using Lumina.Text.Expressions;
using Lumina.Text.ReadOnly;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.Net.Mime.MediaTypeNames;

namespace ItemVendorLocation;
internal class HighlightMenus : IDisposable
{
    private NpcInfo[] _npcInfo = [];
    private ItemInfo? _itemInfo = null;
    // The npc being talked to, when it sells the item
    private NpcInfo? _vendor = null;

    // Text nodes we recolored, with the color they had before and the one we gave them
    private readonly Dictionary<nint, (uint Original, uint Highlight)> _highlightedText = new();

    public HighlightMenus()
    {
        Service.Framework.Update += Framework_OnUpdate;
    }

    private unsafe void Framework_OnUpdate(IFramework framework)
    {
        _vendor = Service.Configuration.HighlightMenuSelections ? GetTargetedVendor() : null;
        if (_vendor == null)
        {
            if (_highlightedText.Count > 0)
            {
                HighlightInclusionShopAddon(false);
            }

            return;
        }

        HighlightShopAddon();
        HighlightSelectIconStringAddon();
        HighlightSelectStringAddon();
        HighlightInclusionShopAddon(true);
        HighlightShopExchangeCurrencyAddon();
        HighlightShopExchangeItemAddon();
        HighlightCollectablesShopAddon();
    }

    private unsafe NpcInfo? GetTargetedVendor()
    {
        if (_npcInfo.Length == 0)
        {
            return null;
        }

        var target = TargetSystem.Instance()->GetHardTarget();
        if (target == null)
        {
            return null;
        }

        foreach (var npcInfo in _npcInfo)
        {
            if (npcInfo.Id == target->BaseId)
            {
                return npcInfo;
            }
        }

        return null;
    }

    private bool IsVendorShop(string name)
    {
        return _vendor?.ShopName != null && _vendor.ShopName.Split("\n").Contains(name);
    }

    private unsafe void HighlightShopAddon()
    {
        if (_itemInfo == null)
        {
            return;
        }
        var shopAddonPtr = Service.GameGui.GetAddonByName("Shop");
        if (shopAddonPtr == nint.Zero)
        {
            return;
        }


        var shopAddon = (AtkUnitBase*)shopAddonPtr.Address;

        var itemList = (AtkComponentList*)shopAddon->GetComponentByNodeId(16);

        var bestMatchIndex = uint.MaxValue;

        foreach (uint index in Enumerable.Range(0, itemList->ListLength))
        {
            var listItemRenderer = itemList->ItemRendererList[index].AtkComponentListItemRenderer;

            if (listItemRenderer == null)
            {
                continue;
            }
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(3);
            if (text == null)
            {
                continue;
            }
            var itemName = ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText();
            // I use a partial matching because I guess item names can be concatenated. I don't think what I came up with
            // is foolproof, but it's good enough for now. I'm trying to figure out if I can use the agent for exact name
            // matches, but what I'm seeing doesn't quite match up with what I see in CS. So until I figure that out, I'm
            // going with this.
            if (string.Equals(_itemInfo.Name, itemName))
            {
                // if we ever find an exact match, that must be it, so highlight it and return.
                text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
                text->SetText(itemName);
                return;
            }
            else if (itemName.EndsWith("..."))
            {
                if (_itemInfo.Name.StartsWith(itemName.TrimEnd('.')))
                {
                    bestMatchIndex = index;
                }
            }
        }

        if (bestMatchIndex != uint.MaxValue)
        {
            var listItemRenderer = itemList->ItemRendererList[bestMatchIndex].AtkComponentListItemRenderer;
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(3);
            var itemName = ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText();
            text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
            // strangely, it doesn't seem like the list gets its color updated until we set the text below
            text->SetText(itemName);
        }
    }

    private unsafe void HighlightSelectIconStringAddon()
    {
        var selectIconStringAddonPtr = Service.GameGui.GetAddonByName("SelectIconString");

        if (selectIconStringAddonPtr == nint.Zero)
        {
            return;
        }

        var selectIconStringAddon = (AtkUnitBase*)selectIconStringAddonPtr.Address;

        var componentList = selectIconStringAddon->GetComponentListById(3);

        if (componentList == null)
        {
            return;
        }

        foreach (uint index in Enumerable.Range(0, componentList->ListLength))
        {
            var listItemRenderer = componentList->ItemRendererList[index].AtkComponentListItemRenderer;
            if (listItemRenderer == null)
            {
                continue;
            }
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(2);
            if (text == null)
            {
                continue;
            }
            try
            {
                if (IsVendorShop(text->NodeText.ToString()))
                {
                    text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
                    return;
                }
            }
            catch (NullReferenceException)
            {
                continue;
            }
        }
    }

    private unsafe void HighlightSelectStringAddon()
    {
        var selectIconStringAddonPtr = Service.GameGui.GetAddonByName("SelectString");

        if (selectIconStringAddonPtr == nint.Zero)
        {
            return;
        }

        var selectIconStringAddon = (AtkUnitBase*)selectIconStringAddonPtr.Address;

        var componentList = selectIconStringAddon->GetComponentListById(3);

        if (componentList == null)
        {
            return;
        }

        foreach (uint index in Enumerable.Range(0, componentList->ListLength))
        {
            var listItemRenderer = componentList->ItemRendererList[index].AtkComponentListItemRenderer;
            if (listItemRenderer == null)
            {
                continue;
            }
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(2);
            if (text == null)
            {
                continue;
            }
            try
            {
                if (IsVendorShop(((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText()))
                {
                    text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
                    return;
                }
            }
            catch (NullReferenceException)
            {
                continue;
            }
        }
    }

    private unsafe void HighlightInclusionShopAddon(bool highlight)
    {
        var inclusionShopAddonPtr = Service.GameGui.GetAddonByName("InclusionShop");

        if (inclusionShopAddonPtr == nint.Zero)
        {
            _highlightedText.Clear();
            return;
        }

        var inclusionShopAddon = (AtkUnitBase*)inclusionShopAddonPtr.Address;

        var category = (AtkComponentDropDownList*)inclusionShopAddon->GetComponentByNodeId(7);
        var subcategory = (AtkComponentDropDownList*)inclusionShopAddon->GetComponentByNodeId(9);
        var itemList = (AtkComponentTreeList*)inclusionShopAddon->GetComponentByNodeId(19);

        if (category == null || subcategory == null)
        {
            return;
        }

        HighlightShopNames(category->List, highlight);
        HighlightShopNames(subcategory->List, highlight);

        if (itemList == null)
        {
            return;
        }

        foreach (var item in itemList->Items)
        {
            var listItemRenderer = item.Value->Renderer;
            if (listItemRenderer == null)
            {
                continue;
            }
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(5);
            if (text == null)
            {
                continue;
            }
            var itemName = ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText();
            var isTarget = highlight && itemName == _itemInfo?.Name;
            var changed = SetHighlighted(text, isTarget);
            // A restored row is only refreshed while it still shows the text we set
            if (isTarget || (changed && text->NodeText.ToString() == itemName))
            {
                // strangely, it doesn't seem like the list gets its color updated until we set the text below
                text->SetText(itemName);
            }
        }
    }

    private unsafe void HighlightShopNames(AtkComponentList* list, bool highlight)
    {
        foreach (uint index in Enumerable.Range(0, list->ListLength))
        {
            var listItemRenderer = list->ItemRendererList[index].AtkComponentListItemRenderer;
            if (listItemRenderer == null)
            {
                continue;
            }
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(4);
            if (text == null)
            {
                continue;
            }
            var textValue = ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText();
            _ = SetHighlighted(text, highlight && IsVendorShop(textValue));
        }
    }

    // Returns true when the node's color changed
    private unsafe bool SetHighlighted(AtkTextNode* text, bool highlighted)
    {
        var key = (nint)text;
        var isOurs = _highlightedText.TryGetValue(key, out var saved) && text->TextColor.RGBA == saved.Highlight;
        if (!highlighted)
        {
            if (!_highlightedText.Remove(key) || !isOurs)
            {
                return false;
            }

            text->TextColor.RGBA = saved.Original;
            return true;
        }

        var highlight = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor).RGBA;
        if (text->TextColor.RGBA == highlight)
        {
            return false;
        }

        _highlightedText[key] = (isOurs ? saved.Original : text->TextColor.RGBA, highlight);
        text->TextColor.RGBA = highlight;
        return true;
    }

    private unsafe void HighlightShopExchangeCurrencyAddon()
    {
        var shopExchangeCurrencyAddonPtr = Service.GameGui.GetAddonByName("ShopExchangeCurrency");

        if (shopExchangeCurrencyAddonPtr == nint.Zero)
        {
            return;
        }

        var shopExchangeCurrencyAddon = (AtkUnitBase*)shopExchangeCurrencyAddonPtr.Address;


        // highlight tab
        var tabs = (AtkResNode*)shopExchangeCurrencyAddon->GetNodeById(7);

        if (tabs != null)
        {
            AtkResNode* othersTab = tabs->ChildNode;
            AtkResNode* accessoriesTab = othersTab->PrevSiblingNode;
            AtkResNode* armorTab = accessoriesTab->PrevSiblingNode;
            AtkResNode* weaponsTab = armorTab->PrevSiblingNode;
            if (othersTab != null && _itemInfo?.SpecialShopCategory == 4)
            {
                othersTab->GetAsAtkComponentRadioButton()->GetTextNodeById(2)->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
            }
            if (accessoriesTab != null && _itemInfo?.SpecialShopCategory == 3)
            {
                accessoriesTab->GetAsAtkComponentRadioButton()->GetTextNodeById(2)->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
            }
            if (armorTab != null && _itemInfo?.SpecialShopCategory == 2)
            {
                armorTab->GetAsAtkComponentRadioButton()->GetTextNodeById(2)->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
            }
            if (weaponsTab != null && _itemInfo?.SpecialShopCategory == 1)
            {
                weaponsTab->GetAsAtkComponentRadioButton()->GetTextNodeById(2)->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
            }
        }

        // highlight item in list
        var itemList = (AtkComponentTreeList*)shopExchangeCurrencyAddon->GetComponentByNodeId(19);

        if (itemList == null)
        {
            itemList = (AtkComponentTreeList*)shopExchangeCurrencyAddon->GetComponentByNodeId(20);
        }

        if (itemList == null)
        {
            return;
        }

        foreach (var item in itemList->Items)
        {
            var listItemRenderer = item.Value->Renderer;
            if (listItemRenderer == null)
            {
                continue;
            }
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(3);
            if (text == null)
            {
                text = (AtkTextNode*)listItemRenderer->GetTextNodeById(8);
            }
            if (text == null)
            {
                continue;
            }
            var itemName = ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText();
            if (itemName == _itemInfo?.Name)
            {
                text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
                // strangely, it doesn't seem like the list gets its color updated until we set the text below
                text->SetText(itemName);
                return;
            }
        }
    }

    private unsafe void HighlightShopExchangeItemAddon()
    {
        var shopExchangeItemAddonPtr = Service.GameGui.GetAddonByName("ShopExchangeItem");

        if (shopExchangeItemAddonPtr == nint.Zero)
        {
            return;
        }

        var shopExchangeItemAddon = (AtkUnitBase*)shopExchangeItemAddonPtr.Address;

        var itemList = (AtkComponentTreeList*)shopExchangeItemAddon->GetComponentByNodeId(20);

        if (itemList == null)
        {
            return;
        }

        foreach (var item in itemList->Items)
        {
            var listItemRenderer = item.Value->Renderer;
            if (listItemRenderer == null)
            {
                continue;
            }
            var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(7);
            if (text == null)
            {
                continue;
            }
            var itemName = ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText();
            if (itemName == _itemInfo?.Name)
            {
                text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
                // strangely, it doesn't seem like the list gets its color updated until we set the text below
                text->SetText(itemName);
                return;
            }
        }
    }

    private unsafe void HighlightCollectablesShopAddon()
    {
        var collectablesShopAddonPtr = Service.GameGui.GetAddonByName("CollectablesShop");

        if (collectablesShopAddonPtr == nint.Zero)
        {
            return;
        }

        var collectablesShopAddon = (AtkUnitBase*)collectablesShopAddonPtr.Address;

        try
        {
            var shop = _vendor;
            if (shop?.ShopName?.Contains("Oddly Specific Materials Exchange") != true)
            {
                return;
            }

            var shopType = shop.ShopName.Split("\n")[1].Split("Oddly Specific Materials Exchange (")[1].Split(")")[0];
            var index = Enum.GetValues<CollectablesShopIconIndex>()[Enum.GetNames<CollectablesShopIconIndex>().ToList().FindIndex(e => e == shopType)];
            var itemCost = shop.Costs[0].Item2.Split(" min ")[0];

            var radioButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId((uint)index);
            radioButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);

            var itemList = (AtkComponentTreeList*)collectablesShopAddon->GetComponentByNodeId(28);

            if (itemList == null)
            {
                return;
            }

            foreach (var item in itemList->Items)
            {
                var listItemRenderer = item.Value->Renderer;
                if (listItemRenderer == null)
                {
                    continue;
                }
                var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(4);
                if (text == null)
                {
                    continue;
                }
                var itemName = ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText().Split(" ")[0];
                if (itemName == itemCost)
                {
                    text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
                    // strangely, it doesn't seem like the list gets its color updated until we set the text below
                    text->SetText(((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText());
                    return;
                }
            }
        }
        catch (InvalidOperationException)
        {
            return;
        }

        //var carpenterButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(3);
        //carpenterButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var blacksmithButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(4);
        //blacksmithButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var armorerButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(5);
        //armorerButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var goldsmithButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(6);
        //goldsmithButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var leatherworkerButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(7);
        //leatherworkerButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var weaverButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(8);
        //weaverButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var alchemistButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(9);
        //alchemistButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var culinarianButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(10);
        //culinarianButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var minerButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(11);
        //minerButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var botanistButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(12);
        //botanistButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //var fisherButton = (AtkComponentRadioButton*)collectablesShopAddon->GetComponentByNodeId(13);
        //fisherButton->ButtonBGNode->Color = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);


        //var itemList = (AtkComponentTreeList*)collectablesShopAddon->GetComponentByNodeId(28);

        //if (itemList == null)
        //{
        //    return;
        //}

        //foreach (var item in itemList->Items)
        //{
        //    var listItemRenderer = item.Value->Renderer;
        //    if (listItemRenderer == null)
        //    {
        //        continue;
        //    }
        //    var text = (AtkTextNode*)listItemRenderer->GetTextNodeById(7);
        //    if (text == null)
        //    {
        //        continue;
        //    }
        //    var itemName = SeString.Parse(text->GetText()).TextValue;
        //    if (itemName == _itemName)
        //    {
        //        text->TextColor = Dalamud.Utility.Numerics.VectorExtensions.ToByteColor(Service.Configuration.ShopHighlightColor);
        //        // strangely, it doesn't seem like the list gets its color updated until we set the text below
        //        text->SetText(SeString.Parse(text->GetText()).TextValue);
        //    }
        //}
    }

    public void SetItemInfo(ItemInfo item)
    {
        _itemInfo = item;
        // Every vendor of the item, the results filters drop npcs that share a name and location
        var vendors = Service.Plugin.ItemLookup.GetItemInfo(item.Id)?.NpcInfos ?? item.NpcInfos;
        _npcInfo = vendors?.ToArray() ?? [];
    }

    public void ClearAllInfo()
    {
        _npcInfo = [];
        _itemInfo = null;
    }

    public void Dispose()
    {
        Service.Framework.Update -= Framework_OnUpdate;
    }
}