using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BackpackUI : MonoBehaviour
{
    [SerializeField] private InventoryManager inventory;
    [SerializeField] private GameObject root;
    [SerializeField] private Transform content;
    [SerializeField] private GameObject slotPrefab;

    private SlotView[] slots;
    private bool open;

    private void Awake()
    {
        slots = new SlotView[InventoryModel.SlotCount];
        for (int i = 0; i < slots.Length; i++)
        {
            GameObject instance = Instantiate(slotPrefab, content);
            slots[i] = new SlotView(instance);
        }

        inventory.Changed += Refresh;
        SetOpen(false);
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.Changed -= Refresh;
    }

    public void SetOpen(bool value)
    {
        open = value;
        root.SetActive(value);
        if (value) Refresh();
    }

    private void Refresh()
    {
        if (!open) return;

        GameConfig config = GameConfigProvider.Config;
        for (int i = 0; i < slots.Length; i++)
        {
            InventorySlot slot = inventory.Slots[i];
            ItemDefinition item = string.IsNullOrEmpty(slot.ItemId) || config == null ? null : config.FindItem(slot.ItemId);
            slots[i].Bind(item, slot.Quantity);
        }
    }

    private class SlotView
    {
        private readonly Image icon;
        private readonly Text name;
        private readonly Text quantity;

        public SlotView(GameObject instance)
        {
            icon = instance.transform.Find("Icon").GetComponent<Image>();
            name = instance.transform.Find("Name").GetComponent<Text>();
            quantity = instance.transform.Find("Quantity").GetComponent<Text>();
        }

        public void Bind(ItemDefinition item, int count)
        {
            bool hasItem = item != null;
            icon.enabled = hasItem;
            icon.sprite = hasItem ? item.Icon : null;
            name.text = hasItem ? item.Name : string.Empty;
            quantity.text = hasItem ? count.ToString() : string.Empty;
        }
    }
}
