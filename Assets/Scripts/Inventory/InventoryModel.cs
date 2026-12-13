using System;

[Serializable]
public class InventorySlot
{
    public string ItemId;
    public int Quantity;
}

public class InventoryModel
{
    public const int SlotCount = 30;

    public InventorySlot[] Slots { get; } = new InventorySlot[SlotCount];

    public InventoryModel()
    {
        for (int i = 0; i < SlotCount; i++) Slots[i] = new InventorySlot();
    }

    public bool TryAdd(ItemDefinition item, int quantity, out InventorySlot[] result)
    {
        result = null;
        if (item == null || quantity <= 0) return false;

        InventorySlot[] next = new InventorySlot[SlotCount];
        for (int i = 0; i < SlotCount; i++) next[i] = new InventorySlot { ItemId = Slots[i].ItemId, Quantity = Slots[i].Quantity };

        int remaining = quantity;
        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (next[i].ItemId != item.Id) continue;
            int space = item.MaxStack - next[i].Quantity;
            if (space <= 0) continue;
            int add = Math.Min(space, remaining);
            next[i].Quantity += add;
            remaining -= add;
        }

        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (!string.IsNullOrEmpty(next[i].ItemId)) continue;
            int add = Math.Min(item.MaxStack, remaining);
            next[i].ItemId = item.Id;
            next[i].Quantity = add;
            remaining -= add;
        }

        if (remaining > 0) return false;

        result = next;
        return true;
    }

    public void Apply(InventorySlot[] snapshot)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            Slots[i].ItemId = snapshot[i].ItemId;
            Slots[i].Quantity = snapshot[i].Quantity;
        }
    }
}