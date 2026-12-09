using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using ItemVendorLocation.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace ItemVendorLocation.GUI;
public class ItemSearchWindow : ThemedWindow
{
    private string searchName = "";
    private int selectedItem = -1;
    // The lookup's item set allItems was sorted from, a different one while vendors are excluded
    private Dictionary<uint, ItemInfo>? lookupItems;
    private ItemInfo[] allItems = [];
    // What the list shows, and the search text it was built for
    private string? listedSearch;
    private ItemInfo[] listedItems = [];
    private string[] listedNames = [];

    public ItemSearchWindow() : base("Item Vendor Search")
    {
        RespectCloseHotkey = true;

        SizeCondition = ImGuiCond.FirstUseEver;
        Size = new Vector2(740, 400);
    }

    protected override void DrawContent()
    {
        ImGui.SetNextItemWidth(-1);
        _ = ImGui.InputTextWithHint("##ItemNameSearchFilter", "Search", ref searchName, 60);
        var items = Service.Plugin.ItemLookup.GetItems();
        if (lookupItems != items)
        {
            lookupItems = items;
            allItems = items.Values.OrderBy(i => i.Name).ToArray();
            listedSearch = null;
        }

        if (listedSearch != searchName)
        {
            listedSearch = searchName;
            listedItems = allItems.Where(i => i.Name != null && i.Name.Contains(searchName, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            listedNames = listedItems.Select(i => i.Name!).ToArray();
            selectedItem = -1;
        }

        ImGui.SetNextItemWidth(-1);
        var rows = (int)(((ImGui.GetContentRegionAvail().Y - (ImGui.GetStyle().FramePadding.Y * 2)) / ImGui.GetTextLineHeightWithSpacing()) - 0.25f);
        if (ImGui.ListBox("##ItemSearchList", ref selectedItem, listedNames, Math.Max(rows, 1)))
        {
            EntryPoint.OpenVendorResults(listedItems[selectedItem]);
        }
    }
}
