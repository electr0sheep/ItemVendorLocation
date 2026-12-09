using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Dalamud.Utility.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Graphics;
using FFXIVClientStructs.FFXIV.Client.System.Memory;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using ItemVendorLocation.Models;
using Lumina.Text.ReadOnly;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ItemVendorLocation;
internal unsafe class HighlightMenus : IDisposable
{
    // Any id the game and other plugins do not use
    private const uint HighlightNodeId = 0x49564C48;
    // The game's row highlight is mostly see-through already, tab and button backgrounds are solid
    private const byte RowOpacity = 255;
    private const byte ButtonOpacity = 110;
    // The Shop window's values hold one item id per list entry, starting here
    private const int ShopItemIdValues = 441;
    // The texture the game draws the bar of a hovered or selected list row from
    private const string HoverBarTexture = "ListItemA";
    private const string OddlySpecificExchange = "Oddly Specific Materials Exchange (";

    private static readonly string[] AddonNames =
    [
        "Shop",
        "SelectIconString",
        "SelectString",
        "InclusionShop",
        "ShopExchangeCurrency",
        "ShopExchangeItem",
        "CollectablesShop",
    ];

    private NpcInfo[] _npcInfo = [];
    private ItemInfo? _itemInfo = null;
    // The npc being talked to, when it sells the item
    private NpcInfo? _vendor = null;
    private bool _useRows = true;
    private bool _highlightsShown = false;
    private bool _nodesRejected = false;
    private readonly HashSet<string> _addonsWithoutBackground = [];
    // Colors we changed, by their address: the window they are in, what they were and what we set
    private readonly Dictionary<nint, (nint Addon, uint Original, uint Highlight)> _recolored = [];

    public HighlightMenus()
    {
        Service.Framework.Update += Framework_OnUpdate;
        Service.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, AddonNames, OnAddonPreFinalize);
    }

    private void Framework_OnUpdate(IFramework framework)
    {
        _vendor = Service.Configuration.HighlightMenuSelections ? GetTargetedVendor() : null;
        // Without a vendor, one more pass hides what is still shown
        if (_vendor != null || _highlightsShown)
        {
            UpdateHighlights();
        }
    }

    private void UpdateHighlights()
    {
        // The text color also stands in when the game does not take our nodes
        _useRows = Service.Configuration.MenuHighlightStyle == MenuHighlightStyle.Row && !_nodesRejected;
        _highlightsShown = false;
        HighlightShopAddon();
        HighlightSelectStringAddon("SelectIconString");
        HighlightSelectStringAddon("SelectString");
        HighlightInclusionShopAddon();
        HighlightShopExchangeCurrencyAddon();
        HighlightShopExchangeItemAddon();
        HighlightCollectablesShopAddon();
    }

    private NpcInfo? GetTargetedVendor()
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

    private bool IsVendorShop(string? name)
    {
        return name != null && _vendor?.ShopName != null && _vendor.ShopName.Split("\n").Contains(name);
    }

    private bool IsSearchedItem(string? name)
    {
        return _vendor != null && name != null && name == _itemInfo?.Name;
    }

    private static AtkUnitBase* GetAddon(string name)
    {
        var addon = Service.GameGui.GetAddonByName<AtkUnitBase>(name);
        return addon != null && addon->IsReady ? addon : null;
    }

    // A cast to the wrong kind of component reads another struct's memory, so the kind is checked first
    private static AtkComponentList* AsList(AtkComponentBase* component)
    {
        // A tree list is a list with more on top
        var isList = component != null && component->GetComponentType() is ComponentType.List or ComponentType.TreeList;
        return isList ? (AtkComponentList*)component : null;
    }

    private static AtkComponentTreeList* AsTreeList(AtkComponentBase* component)
    {
        var isTreeList = component != null && component->GetComponentType() == ComponentType.TreeList;
        return isTreeList ? (AtkComponentTreeList*)component : null;
    }

    private static AtkComponentDropDownList* AsDropDownList(AtkComponentBase* component)
    {
        var isDropDownList = component != null && component->GetComponentType() == ComponentType.DropDownList;
        return isDropDownList ? (AtkComponentDropDownList*)component : null;
    }

    private static AtkComponentButton* AsButton(AtkComponentBase* component)
    {
        // Check boxes, radio buttons and tabs are buttons with more on top
        var isButton = component != null && component->GetComponentType() is ComponentType.Button or ComponentType.CheckBox or ComponentType.RadioButton or ComponentType.Tab;
        return isButton ? (AtkComponentButton*)component : null;
    }

    // The first of the given text nodes that the row has
    private static AtkTextNode* GetTextNode(AtkComponentListItemRenderer* row, ReadOnlySpan<uint> textNodeIds)
    {
        if (row == null)
        {
            return null;
        }

        foreach (var textNodeId in textNodeIds)
        {
            var text = row->GetTextNodeById(textNodeId);
            if (text != null)
            {
                return text;
            }
        }

        return null;
    }

    private static string? GetText(AtkComponentListItemRenderer* row, ReadOnlySpan<uint> textNodeIds)
    {
        var text = GetTextNode(row, textNodeIds);
        return text == null ? null : GetText(text);
    }

    private static string GetText(AtkTextNode* text)
    {
        return ((ReadOnlySeStringSpan)text->NodeText.AsSpan()).ExtractText();
    }

    private void HighlightShopAddon()
    {
        var addon = GetAddon("Shop");
        if (addon == null)
        {
            return;
        }

        var itemList = AsList(addon->GetComponentByNodeId(16));
        if (itemList == null || itemList->ItemRendererList == null)
        {
            return;
        }

        // The list reuses its rows while scrolling, so each row is asked which entry it shows
        for (var index = 0; index < itemList->ListLength; index++)
        {
            var row = itemList->ItemRendererList[index].AtkComponentListItemRenderer;
            SetRowHighlighted(row, [3], IsSearchedShopItem(addon, row), refreshText: true);
        }
    }

    // Names in the list can be cut off, the item ids in the window's values cannot
    private bool IsSearchedShopItem(AtkUnitBase* addon, AtkComponentListItemRenderer* row)
    {
        if (_vendor == null || _itemInfo == null || row == null)
        {
            return false;
        }

        var valueIndex = ShopItemIdValues + row->ListItemIndex;
        if (row->ListItemIndex < 0 || valueIndex >= addon->AtkValuesCount)
        {
            return false;
        }

        return addon->AtkValues[valueIndex].UInt == _itemInfo.Id;
    }

    private void HighlightSelectStringAddon(string name)
    {
        var addon = GetAddon(name);
        if (addon == null)
        {
            return;
        }

        HighlightShopNames(AsList(addon->GetComponentByNodeId(3)), 2);
    }

    private void HighlightInclusionShopAddon()
    {
        var addon = GetAddon("InclusionShop");
        if (addon == null)
        {
            return;
        }

        var category = AsDropDownList(addon->GetComponentByNodeId(7));
        var subcategory = AsDropDownList(addon->GetComponentByNodeId(9));
        if (category == null || subcategory == null)
        {
            return;
        }

        HighlightShopNames(category->List, 4);
        HighlightShopNames(subcategory->List, 4);
        HighlightItems(AsTreeList(addon->GetComponentByNodeId(19)), [5]);
    }

    private void HighlightShopExchangeCurrencyAddon()
    {
        var addon = GetAddon("ShopExchangeCurrency");
        if (addon == null)
        {
            return;
        }

        // The tabs are linked last to first: others, accessories, armor, weapons
        var tabs = addon->GetNodeById(7);
        AtkResNode* tab = tabs == null ? null : tabs->ChildNode;
        for (var category = 4u; category >= 1 && tab != null; category--)
        {
            SetButtonHighlighted((AtkComponentButton*)tab->GetAsAtkComponentRadioButton(), _vendor != null && _itemInfo?.SpecialShopCategory == category, hasLabel: true);
            tab = tab->PrevSiblingNode;
        }

        var itemList = AsTreeList(addon->GetComponentByNodeId(19));
        if (itemList == null)
        {
            itemList = AsTreeList(addon->GetComponentByNodeId(20));
        }

        HighlightItems(itemList, [3, 8]);
    }

    private void HighlightShopExchangeItemAddon()
    {
        var addon = GetAddon("ShopExchangeItem");
        if (addon == null)
        {
            return;
        }

        HighlightItems(AsTreeList(addon->GetComponentByNodeId(20)), [7]);
    }

    private void HighlightCollectablesShopAddon()
    {
        var addon = GetAddon("CollectablesShop");
        if (addon == null)
        {
            return;
        }

        var hasTarget = TryGetCollectablesTarget(out var jobButtonId, out var turnIn);
        for (var buttonId = (uint)CollectablesShopIconIndex.Carpentry; buttonId <= (uint)CollectablesShopIconIndex.Fisher; buttonId++)
        {
            SetButtonHighlighted(AsButton(addon->GetComponentByNodeId(buttonId)), hasTarget && buttonId == jobButtonId, hasLabel: false);
        }

        var itemList = AsTreeList(addon->GetComponentByNodeId(28));
        if (itemList == null)
        {
            return;
        }

        AtkComponentListItemRenderer* turnInRow = null;
        foreach (var item in itemList->Items)
        {
            var row = item.Value->Renderer;
            if (hasTarget && turnInRow == null && GetText(row, [4])?.Split(" ")[0] == turnIn)
            {
                turnInRow = row;
            }
        }

        foreach (var item in itemList->Items)
        {
            var row = item.Value->Renderer;
            SetRowHighlighted(row, [4], turnInRow != null && row == turnInRow, refreshText: true);
        }
    }

    // The job button is named by the exchange, e.g. "Oddly Specific Materials Exchange (Carpentry)"
    private bool TryGetCollectablesTarget(out uint jobButtonId, out string turnIn)
    {
        jobButtonId = 0;
        turnIn = string.Empty;

        var costs = _vendor?.Costs;
        var shopNames = _vendor?.ShopName?.Split("\n");
        if (costs == null || costs.Count == 0 || shopNames == null || shopNames.Length < 2)
        {
            return false;
        }

        var start = shopNames[1].IndexOf(OddlySpecificExchange, StringComparison.Ordinal);
        if (start < 0)
        {
            return false;
        }

        var job = shopNames[1][(start + OddlySpecificExchange.Length)..].Split(")")[0];
        if (!Enum.TryParse(job, out CollectablesShopIconIndex jobButton))
        {
            return false;
        }

        jobButtonId = (uint)jobButton;
        turnIn = costs[0].Name.Split(" min ")[0];
        return true;
    }

    private void HighlightShopNames(AtkComponentList* list, uint textNodeId)
    {
        if (list == null || list->ItemRendererList == null)
        {
            return;
        }

        for (var index = 0; index < list->ListLength; index++)
        {
            var row = list->ItemRendererList[index].AtkComponentListItemRenderer;
            SetRowHighlighted(row, [textNodeId], IsVendorShop(GetText(row, [textNodeId])), refreshText: false);
        }
    }

    private void HighlightItems(AtkComponentTreeList* itemList, ReadOnlySpan<uint> textNodeIds)
    {
        if (itemList == null)
        {
            return;
        }

        foreach (var item in itemList->Items)
        {
            var row = item.Value->Renderer;
            SetRowHighlighted(row, textNodeIds, IsSearchedItem(GetText(row, textNodeIds)), refreshText: true);
        }
    }

    private void SetRowHighlighted(AtkComponentListItemRenderer* row, ReadOnlySpan<uint> textNodeIds, bool highlighted, bool refreshText)
    {
        SetNodeHighlighted((AtkComponentBase*)row, highlighted && _useRows, RowOpacity);
        SetTextHighlighted(GetTextNode(row, textNodeIds), highlighted && !_useRows, refreshText);
    }

    // As text, a tab gets its label colored and a job button, which has none, its background
    private void SetButtonHighlighted(AtkComponentButton* button, bool highlighted, bool hasLabel)
    {
        if (button == null)
        {
            return;
        }

        var background = button->ButtonBGNode;
        SetNodeHighlighted((AtkComponentBase*)button, highlighted && _useRows, ButtonOpacity, background);
        if (hasLabel)
        {
            SetTextHighlighted(button->GetTextNodeById(2), highlighted && !_useRows, refreshText: false);
        }
        else if (background != null)
        {
            _ = SetColorHighlighted(background, &background->Color, highlighted && !_useRows);
        }
    }

    // An item name only shows a new color once its text is set again
    private void SetTextHighlighted(AtkTextNode* text, bool highlighted, bool refreshText)
    {
        if (text == null)
        {
            return;
        }

        var changed = SetColorHighlighted((AtkResNode*)text, &text->TextColor, highlighted);
        if (!refreshText || (!highlighted && !changed))
        {
            return;
        }

        // A name that got its color back is left alone once the game has written the row again
        var plainText = GetText(text);
        if (highlighted || text->NodeText.ToString() == plainText)
        {
            text->SetText(plainText);
        }
    }

    // Returns true when the color changed
    private bool SetColorHighlighted(AtkResNode* node, ByteColor* color, bool highlighted)
    {
        var key = (nint)color;
        var isOurs = _recolored.TryGetValue(key, out var saved) && color->RGBA == saved.Highlight;
        if (!highlighted)
        {
            if (!_recolored.Remove(key) || !isOurs)
            {
                return false;
            }

            color->RGBA = saved.Original;
            return true;
        }

        _highlightsShown = true;
        var highlight = Service.Configuration.ShopHighlightColor.ToByteColor().RGBA;
        if (color->RGBA == highlight)
        {
            return false;
        }

        var addon = (nint)RaptureAtkUnitManager.Instance()->GetAddonByNode(node);
        _recolored[key] = (addon, isOurs ? saved.Original : color->RGBA, highlight);
        color->RGBA = highlight;
        return true;
    }

    // A row highlight is a node of our own, so nothing of the game's has to be changed and put back
    private void SetNodeHighlighted(AtkComponentBase* component, bool highlighted, byte opacity, AtkResNode* background = null)
    {
        if (component == null || component->UldManager.NodeList == null)
        {
            return;
        }

        var highlight = FindHighlight(component);
        if (!highlighted)
        {
            if (highlight != null && highlight->NodeFlags.HasFlag(NodeFlags.Visible))
            {
                highlight->ToggleVisibility(false);
            }

            return;
        }

        if (highlight == null)
        {
            highlight = CreateHighlight(component, IsDrawable(background) ? background : FindBackground(component), opacity);
            if (highlight == null)
            {
                return;
            }
        }

        UpdateHighlight(highlight);
        _highlightsShown = true;
    }

    private static AtkResNode* FindHighlight(AtkComponentBase* component)
    {
        for (var index = 0; index < component->UldManager.NodeListCount; index++)
        {
            var node = component->UldManager.NodeList[index];
            if (node != null && node->NodeId == HighlightNodeId)
            {
                return node;
            }
        }

        return null;
    }

    // A row's hover bar when it has one, else the largest nine grid, which is a button's background
    private static AtkResNode* FindBackground(AtkComponentBase* component)
    {
        AtkResNode* background = null;
        for (var index = 0; index < component->UldManager.NodeListCount; index++)
        {
            var node = component->UldManager.NodeList[index];
            if (IsDrawable(node) && node->NodeId != HighlightNodeId && (background == null || Rank(node).CompareTo(Rank(background)) > 0))
            {
                background = node;
            }
        }

        return background;
    }

    private static (bool IsHoverBar, bool IsNineGrid, int Area) Rank(AtkResNode* node)
    {
        return (UsesHoverBarTexture(node), node->Type == NodeType.NineGrid, node->Width * node->Height);
    }

    // Rows hold other nine grids of the same size, such as a separator line
    private static bool UsesHoverBarTexture(AtkResNode* node)
    {
        if (node->Type != NodeType.NineGrid)
        {
            return false;
        }

        var nineGrid = (AtkNineGridNode*)node;
        var parts = nineGrid->PartsList;
        if (parts == null || parts->Parts == null || nineGrid->PartId >= parts->PartCount)
        {
            return false;
        }

        var asset = parts->Parts[nineGrid->PartId].UldAsset;
        if (asset == null || asset->AtkTexture.TextureType != TextureType.Resource)
        {
            return false;
        }

        var texture = asset->AtkTexture.Resource;
        if (texture == null || texture->TexFileResourceHandle == null)
        {
            return false;
        }

        var path = texture->TexFileResourceHandle->ResourceHandle.FileName.ToString();
        return path.Contains(HoverBarTexture, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDrawable(AtkResNode* node)
    {
        if (node == null)
        {
            return false;
        }

        return node->Type switch
        {
            NodeType.NineGrid => ((AtkNineGridNode*)node)->PartsList != null,
            NodeType.Image => ((AtkImageNode*)node)->PartsList != null,
            _ => false,
        };
    }

    private AtkResNode* CreateHighlight(AtkComponentBase* component, AtkResNode* background, byte opacity)
    {
        if (background == null)
        {
            ReportMissingBackground(component);
            return null;
        }

        var highlight = background->Type == NodeType.NineGrid
            ? (AtkResNode*)IMemorySpace.GetUISpace()->Create<AtkNineGridNode>()
            : (AtkResNode*)IMemorySpace.GetUISpace()->Create<AtkImageNode>();
        if (highlight == null)
        {
            return null;
        }

        highlight->Type = background->Type;
        highlight->NodeId = HighlightNodeId;
        highlight->NodeFlags = NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Enabled;
        // Black plus an add color draws the texture's shape in exactly that color
        highlight->Color = new ByteColor { A = opacity };
        MatchBackground(highlight, background);

        // The previous sibling is drawn next, which puts this right on top of the background
        highlight->ParentNode = background->ParentNode;
        highlight->NextSiblingNode = background;
        highlight->PrevSiblingNode = background->PrevSiblingNode;
        if (background->PrevSiblingNode != null)
        {
            background->PrevSiblingNode->NextSiblingNode = highlight;
        }

        background->PrevSiblingNode = highlight;
        if (CountsChildren(highlight->ParentNode))
        {
            highlight->ParentNode->ChildCount++;
        }

        highlight->IsDirty = true;
        component->UldManager.UpdateDrawNodeList();
        if (FindHighlight(component) == highlight)
        {
            return highlight;
        }

        // Never seen, but a node the game does not pick up would be created again every frame
        RemoveHighlight(component, highlight);
        _nodesRejected = true;
        Service.PluginLog.Error("The game did not take the menu highlight node, menu highlights use the text color until the plugin is reloaded");
        return null;
    }

    private static void UpdateHighlight(AtkResNode* highlight)
    {
        var background = highlight->NextSiblingNode;
        if (IsDrawable(background) && background->Type == highlight->Type)
        {
            MatchBackground(highlight, background);
        }

        var color = Service.Configuration.ShopHighlightColor;
        highlight->AddRed = (short)(color.X * 255);
        highlight->AddGreen = (short)(color.Y * 255);
        highlight->AddBlue = (short)(color.Z * 255);
        if (!highlight->NodeFlags.HasFlag(NodeFlags.Visible))
        {
            highlight->ToggleVisibility(true);
        }
    }

    private static void MatchBackground(AtkResNode* highlight, AtkResNode* background)
    {
        if (highlight->X != background->X || highlight->Y != background->Y)
        {
            highlight->SetPositionFloat(background->X, background->Y);
        }

        if (highlight->Width != background->Width)
        {
            highlight->SetWidth(background->Width);
        }

        if (highlight->Height != background->Height)
        {
            highlight->SetHeight(background->Height);
        }

        if (highlight->ScaleX != background->ScaleX || highlight->ScaleY != background->ScaleY)
        {
            highlight->SetScale(background->ScaleX, background->ScaleY);
        }

        if (highlight->OriginX != background->OriginX || highlight->OriginY != background->OriginY)
        {
            highlight->SetOrigin(background->OriginX, background->OriginY);
        }

        if (background->Type == NodeType.NineGrid)
        {
            var from = (AtkNineGridNode*)background;
            var to = (AtkNineGridNode*)highlight;
            to->PartsList = from->PartsList;
            to->PartId = from->PartId;
            to->TopOffset = from->TopOffset;
            to->BottomOffset = from->BottomOffset;
            to->LeftOffset = from->LeftOffset;
            to->RightOffset = from->RightOffset;
            to->BlendMode = from->BlendMode;
            to->PartsTypeRenderType = from->PartsTypeRenderType;
        }
        else
        {
            var from = (AtkImageNode*)background;
            var to = (AtkImageNode*)highlight;
            to->PartsList = from->PartsList;
            to->PartId = from->PartId;
            to->WrapMode = from->WrapMode;
            to->Flags = from->Flags;
        }
    }

    private static void RemoveHighlight(AtkComponentBase* component, AtkResNode* highlight)
    {
        if (highlight->PrevSiblingNode != null)
        {
            highlight->PrevSiblingNode->NextSiblingNode = highlight->NextSiblingNode;
        }

        if (highlight->NextSiblingNode != null)
        {
            highlight->NextSiblingNode->PrevSiblingNode = highlight->PrevSiblingNode;
        }

        if (CountsChildren(highlight->ParentNode))
        {
            highlight->ParentNode->ChildCount--;
        }

        component->UldManager.UpdateDrawNodeList();

        // The parts list is the component's, the node must not take it along
        if (highlight->Type == NodeType.NineGrid)
        {
            ((AtkNineGridNode*)highlight)->PartsList = null;
        }
        else
        {
            ((AtkImageNode*)highlight)->PartsList = null;
        }

        highlight->Destroy(true);
    }

    // A component node does not count the nodes of its component as children
    private static bool CountsChildren(AtkResNode* parent)
    {
        return parent != null && (ushort)parent->Type < 1000;
    }

    private static void RemoveHighlights(AtkUnitBase* addon)
    {
        if (addon != null)
        {
            RemoveHighlights(&addon->UldManager);
        }
    }

    // Highlights only ever sit inside components: rows, tabs and buttons
    private static void RemoveHighlights(AtkUldManager* manager)
    {
        if (manager->NodeList == null)
        {
            return;
        }

        for (var index = 0; index < manager->NodeListCount; index++)
        {
            var node = manager->NodeList[index];
            if (node == null || (ushort)node->Type < 1000)
            {
                continue;
            }

            var component = ((AtkComponentNode*)node)->Component;
            if (component == null || component->UldManager.NodeList == null)
            {
                continue;
            }

            RemoveHighlights(&component->UldManager);
            var highlight = FindHighlight(component);
            if (highlight != null)
            {
                RemoveHighlight(component, highlight);
            }
        }
    }

    private void ReportMissingBackground(AtkComponentBase* component)
    {
        var addon = RaptureAtkUnitManager.Instance()->GetAddonByNode((AtkResNode*)component->OwnerNode);
        var name = addon == null ? "an unknown window" : addon->NameString;
        if (_addonsWithoutBackground.Add(name))
        {
            Service.PluginLog.Warning($"Found nothing to build a menu highlight from in {name}");
        }
    }

    private void OnAddonPreFinalize(AddonEvent type, AddonArgs args)
    {
        var addon = args.Addon.Address;
        RemoveHighlights((AtkUnitBase*)addon);

        // The colors go away with the window
        foreach (var color in _recolored.Where(entry => entry.Value.Addon == addon).Select(entry => entry.Key).ToArray())
        {
            _ = _recolored.Remove(color);
        }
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
        Service.AddonLifecycle.UnregisterListener(OnAddonPreFinalize);

        // Dalamud only disposes off the framework thread while it shuts down
        if (!ThreadSafety.IsMainThread)
        {
            return;
        }

        // One pass without a vendor gives the text colors back
        _vendor = null;
        UpdateHighlights();
        foreach (var name in AddonNames)
        {
            RemoveHighlights(Service.GameGui.GetAddonByName<AtkUnitBase>(name));
        }
    }
}