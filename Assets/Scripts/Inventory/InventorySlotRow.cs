using SQLite;

public class InventorySlotRow
{
    [PrimaryKey]
    public int SlotIndex { get; set; }
    public string ItemId { get; set; }
    public int Quantity { get; set; }
}