using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InventoryManager : MonoBehaviour
{
    public event Action Changed;

    private InventoryModel model;
    private InventoryDatabase database;

    public InventorySlot[] Slots => model.Slots;

    private void Awake()
    {
        model = new InventoryModel();
        database = new InventoryDatabase();
        if (database.Open()) database.LoadOrInitialize(model.Slots);
    }

    private void OnDestroy()
    {
        database.Close();
    }

    public bool TryAddItem(ItemDefinition item, int quantity)
    {
        InventorySlot[] snapshot;
        if (!model.TryAdd(item, quantity, out snapshot)) return false;
        if (!database.Save(snapshot)) return false;

        model.Apply(snapshot);
        Changed?.Invoke();
        return true;
    }
}
