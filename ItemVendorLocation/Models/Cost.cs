using Lumina.Excel.Sheets;

namespace ItemVendorLocation.Models;

// ItemId is only set for an item that can be linked in chat, it stays 0 for currencies
public record Cost(uint Amount, string Name, uint ItemId = 0)
{
    private const uint CurrencySortCategory = 3;

    public Cost(uint amount, Item item)
        : this(amount, item.Name.ExtractText(), item.ItemSortCategory.RowId == CurrencySortCategory ? 0 : item.RowId)
    {
    }
}
