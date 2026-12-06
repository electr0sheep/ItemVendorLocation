using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Ipc;
using ItemVendorLocation.Models;

namespace ItemVendorLocation.IPC;

// Names and signatures are documented in the README, add a new name instead of changing one
public class ItemVendorLocationIpc : IDisposable
{
    private readonly ICallGateProvider<uint, bool, HashSet<(uint npcId, uint territory, (float x, float y))>?> _getItemInfoProvider;
    private readonly ICallGateProvider<uint, object?> _openUiWithItemId;
    private readonly ICallGateProvider<uint, (uint territory, (float x, float y))?> _getVendorLocation;
    private readonly ICallGateProvider<uint, bool> _hasVendors;
    private readonly ICallGateProvider<uint, List<uint>?> _getVendorItems;
    private readonly ICallGateProvider<uint, List<(uint npcId, uint territory, uint map, float x, float y, bool playerHousing)>?> _getItemVendorsV2;
    private readonly ICallGateProvider<uint, (uint territory, uint map, float x, float y, bool playerHousing)?> _getVendorLocationV2;

    public ItemVendorLocationIpc()
    {
        _getItemInfoProvider = Service.Interface.GetIpcProvider<uint, bool, HashSet<(uint npcId, uint territory, (float x, float y))>?>("ItemVendorLocation.GetItemVendors");
        _openUiWithItemId = Service.Interface.GetIpcProvider<uint, object?>("ItemVendorLocation.OpenVendorResults");
        _getVendorLocation = Service.Interface.GetIpcProvider<uint, (uint territory, (float x, float y))?>("ItemVendorLocation.GetVendorLocation");
        _hasVendors = Service.Interface.GetIpcProvider<uint, bool>("ItemVendorLocation.HasVendors");
        _getVendorItems = Service.Interface.GetIpcProvider<uint, List<uint>?>("ItemVendorLocation.GetVendorItems");
        _getItemVendorsV2 = Service.Interface.GetIpcProvider<uint, List<(uint npcId, uint territory, uint map, float x, float y, bool playerHousing)>?>("ItemVendorLocation.GetItemVendors.V2");
        _getVendorLocationV2 = Service.Interface.GetIpcProvider<uint, (uint territory, uint map, float x, float y, bool playerHousing)?>("ItemVendorLocation.GetVendorLocation.V2");

        RegisterFunctions();
    }

    public void Dispose()
    {
        _getItemInfoProvider.UnregisterFunc();
        _openUiWithItemId.UnregisterFunc();
        _getVendorLocation.UnregisterFunc();
        _hasVendors.UnregisterFunc();
        _getVendorItems.UnregisterFunc();
        _getItemVendorsV2.UnregisterFunc();
        _getVendorLocationV2.UnregisterFunc();
    }

    private void RegisterFunctions()
    {
        _getItemInfoProvider.RegisterFunc(GetItemVendors);
        _openUiWithItemId.RegisterFunc(OpenVendorResult);
        _getVendorLocation.RegisterFunc(GetVendorLocation);
        _hasVendors.RegisterFunc(HasVendors);
        _getVendorItems.RegisterFunc(GetVendorItems);
        _getItemVendorsV2.RegisterFunc(GetItemVendorsV2);
        _getVendorLocationV2.RegisterFunc(GetVendorLocationV2);
    }

    /// <summary>
    /// Allows other plugins to open the IVL results window for a specific item, filtered and highlighted like the context menu entry does.
    /// </summary>
    /// <param name="itemId">Item ID the window will show results for.</param>
    /// <returns>null</returns>
    private object? OpenVendorResult(uint itemId)
    {
        var itemInfo = Service.Plugin.ItemLookup.GetItemInfo(itemId);
        if (itemInfo == null)
            return null;

        EntryPoint.OpenVendorResults(itemInfo);

        return null;
    }

    /// <summary>
    /// Allows other plugins to check whether any vendor is known for an item.
    /// </summary>
    private static bool HasVendors(uint itemId)
    {
        return Service.Plugin.ItemLookup.GetItemInfo(itemId) != null;
    }

    /// <summary>
    /// Allows other plugins to request the items an npc sells.
    /// </summary>
    /// <returns>Item IDs, or null if the npc is not a known vendor.</returns>
    private static List<uint>? GetVendorItems(uint npcId)
    {
        return Service.Plugin.ItemLookup.GetNpcItems(npcId)?.ToList();
    }

    /// <summary>
    /// Allows other plugins to request the vendors of an item, with the map each one is on.
    /// </summary>
    /// <returns>One row per vendor, or null if the item has none. x, y are map coordinates on that map. Territory 0 means no fixed location.</returns>
    private static List<(uint npcId, uint territory, uint map, float x, float y, bool playerHousing)>? GetItemVendorsV2(uint itemId)
    {
        var itemInfo = Service.Plugin.ItemLookup.GetItemInfo(itemId);
        if (itemInfo?.NpcInfos == null)
            return null;

        var vendors = new List<(uint npcId, uint territory, uint map, float x, float y, bool playerHousing)>();

        foreach (var npcInfo in itemInfo.NpcInfos)
        {
            var (territory, map, x, y, playerHousing) = Describe(npcInfo.Location);
            vendors.Add((npcInfo.Id, territory, map, x, y, playerHousing));
        }

        return vendors;
    }

    /// <summary>
    /// Allows other plugins to get the location of an npc, with the map it is on.
    /// </summary>
    /// <returns>Null if the npc has no known location. x, y are map coordinates on that map. Territory 0 means no fixed location.</returns>
    private static (uint territory, uint map, float x, float y, bool playerHousing)? GetVendorLocationV2(uint npcId)
    {
        var npcLocation = Service.Plugin.ItemLookup.GetNpcLocation(npcId);
        if (npcLocation == null)
            return null;

        return Describe(npcLocation);
    }

    private static (uint territory, uint map, float x, float y, bool playerHousing) Describe(NpcLocation? location)
    {
        if (location == null)
            return default;

        if (location.IsPlayerHousing)
            return (0, 0, 0, 0, true);

        return (location.TerritoryType, location.MapId, location.MapX, location.MapY, false);
    }

    /// <summary>
    /// Allows other plugins to request vendor locations for an item.
    /// </summary>
    /// <param name="itemId">Item ID to get vendor locations for.</param>
    /// <param name="filterNoLocation">If true, will not return vendors that don't have a location.</param>
    /// <returns>HashSet where each row contains an npc ID, the territory ID of where that npc is, and the x, y map coordinates where the npc can be found.</returns>
    private static HashSet<(uint npcId, uint territory, (float x, float y))>? GetItemVendors(uint itemId, bool filterNoLocation)
    {
        var itemInfo = Service.Plugin.ItemLookup.GetItemInfo(itemId);
        if (itemInfo == null)
            return null;

        var vendors = new HashSet<(uint npcId, uint territory, (float x, float y))>();

        foreach (var npcInfo in itemInfo.NpcInfos)
        {
            if (npcInfo.Location != null)
            {
                var location = npcInfo.Location;
                vendors.Add((npcInfo.Id, location.TerritoryType, (location.MapX, location.MapY)));
            }
            else if(!filterNoLocation)
            {
                vendors.Add((npcInfo.Id, 0, (0, 0)));
            }
        }

        return vendors;
    }

    /// <summary>
    /// Allows other plugins to get the location of an npc.
    /// </summary>
    /// <param name="npcId">npc ID to get a location for.</param>
    /// <returns>The territory and x, y map coordinates of the NPC if location exists. Null otherwise.</returns>
    private static (uint territory, (float x, float y))? GetVendorLocation(uint npcId)
    {
        var npcLocation = Service.Plugin.ItemLookup.GetNpcLocation(npcId);
        if (npcLocation == null)
            return null;

        return (npcLocation.TerritoryType, (npcLocation.MapX, npcLocation.MapY));
    }
}
