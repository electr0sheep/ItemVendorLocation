# ItemVendorLocation
Adds a context menu to find vendor locations for items that can be purchased from a vendor.
Also adds a chat command that can be used to search for items
`/pvendor` opens the item search window
`/pvendor settings` opens the settings window
`/pvendor ceruleum tank` searches for an item with "ceruleum tank" in the name. This is not case-sensitive and results are limited
to a maximum of 50.

The plugin provides the following indicators to know if an item is sold by a vendor:
1. The game indicates the shop selling price without any plugins

![Alt text](/Images/GilVendor.png?raw=true "Item Sold for Gil")

2. If the plugin determines an item is sold by a GC vendor, the item's popup will show the price in your GC's currency

![Alt text](/Images/GCVendor.png?raw=true "Item Sold for GC Seals")

3. If the plugin determines an item is sold by other vendors, the item's popup will show that it is sold by Special Vendors

![Alt text](/Images//SpecialVendor.png?raw=true "Item Sold for other currency")

4. If the item is not sold by any vendors, the shop selling price will show None

![Alt text](/Images/NoVendors.png?raw=true "Item not sold for any currency")

If the item is sold by a vendor, a new option will be added to the item's context menu. When clicked, this option can display
results in one of two possible formats.

![Alt text](/Images/ContextMenu.png?raw=true "Item Context Menu")

1. The plugin will show a list of all possible vendors in a plugin GUI window

![Alt text](/Images/VendorLocations.png?raw=true "Vendor Locations")

2. It can simply find the first vendor and link the coordinates in the in-game chat

![Alt text](/Images/ChatVendorLocation.png?raw=true "Vendor Location")

In addition, there is a chat command that can be used i.e. `/pvendor bronze chaser hammer`

# IPC

| Name | Arguments | Returns |
| --- | --- | --- |
| `ItemVendorLocation.HasVendors` | `uint itemId` | `bool` |
| `ItemVendorLocation.GetItemVendors.V2` | `uint itemId` | `List<(uint npcId, uint territory, uint map, float x, float y, bool playerHousing)>?` |
| `ItemVendorLocation.GetVendorLocation.V2` | `uint npcId` | `(uint territory, uint map, float x, float y, bool playerHousing)?` |
| `ItemVendorLocation.GetVendorItems` | `uint npcId` | `List<uint>?` |
| `ItemVendorLocation.OpenVendorResults` | `uint itemId` | `object?` |
| `ItemVendorLocation.GetItemVendors` | `uint itemId, bool filterNoLocation` | `HashSet<(uint npcId, uint territory, (float x, float y))>?` |
| `ItemVendorLocation.GetVendorLocation` | `uint npcId` | `(uint territory, (float x, float y))?` |

- `HasVendors` is true when the plugin knows at least one vendor for the item, which is when the context menu option is offered.
- While the user has the Exclude Irregular Tomestone Vendors setting on, none of these calls report the itinerant moogles as
vendors.
- `GetItemVendors.V2` returns one row per vendor, or null if the item has none. `GetVendorLocation.V2` returns null if the
NPC has no known location.
- `x` and `y` are map coordinates, the ones the game shows on the map. In the V2 calls they belong to `map`.
- `territory` 0 means the vendor has no fixed location. If `playerHousing` is also set, the vendor is one of the NPCs
players place in their own house.
- `GetVendorItems` returns the IDs of the items an NPC sells, or null if the NPC is not a known vendor.
- `OpenVendorResults` opens the results window for the item, with the same filters and highlighting as the context menu
option. It always returns null and has to be called with `InvokeFunc`.
- `GetItemVendors` and `GetVendorLocation` are the older forms without the map. They report housing NPCs as territory
282, and `GetItemVendors` returns vendors without a location as territory 0 unless `filterNoLocation` is true.

```csharp
var getItemVendors = pluginInterface.GetIpcSubscriber<uint, List<(uint npcId, uint territory, uint map, float x, float y, bool playerHousing)>?>("ItemVendorLocation.GetItemVendors.V2");
var vendors = getItemVendors.InvokeFunc(itemId);
```

# Contributors
I appreciate everyone who has contributed, visible over there to the right.

It would be remiss of me to not give special mention to [Nuko](https://github.com/Nukoooo) for a near complete rewrite.
They reworked the plugin to completly remove Garland Tools as the data source. This must have taken a ton of work, and is
much appreciated! In addition to this, Nuko continues to maintain and add features to the plugin regularly. Thanks a ton Nuko!

Also, I've realized I should have added this line years ago when I first created the plugin. The plugin used many of the
existing community plugins and tools as inspiration. I have tried to make those sources obvious, but I'm sure I've missed many.
Thank you to all the community devs, without whom this plugin would simply not exist!