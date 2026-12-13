using SQLite;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class InventoryDatabase
{
    private const string FileName = "inventory.db";

    private readonly string path = Path.Combine(Application.persistentDataPath, FileName);
    private SQLiteConnection connection;

    public bool Open()
    {
        try
        {
            connection = new SQLiteConnection(path);
            connection.CreateTable<InventorySlotRow>();
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"打开背包数据库失败：{exception}");
            connection = null;
            return false;
        }
    }

    public bool LoadOrInitialize(InventorySlot[] slots)
    {
        if (connection == null) return false;

        try
        {
            if (connection.Table<InventorySlotRow>().Count() == 0)
            {
                return Save(slots);
            }

            List<InventorySlotRow> rows = connection.Table<InventorySlotRow>().OrderBy(row => row.SlotIndex).ToList();
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].ItemId = null;
                slots[i].Quantity = 0;
            }
            foreach (InventorySlotRow row in rows)
            {
                if (row.SlotIndex < 0 || row.SlotIndex >= slots.Length) continue;
                slots[row.SlotIndex].ItemId = string.IsNullOrEmpty(row.ItemId) ? null : row.ItemId;
                slots[row.SlotIndex].Quantity = Math.Max(0, row.Quantity);
            }
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"读取背包数据库失败：{exception}");
            return false;
        }
    }

    public bool Save(InventorySlot[] slots)
    {
        if (connection == null) return false;

        try
        {
            connection.RunInTransaction(() =>
            {
                connection.DeleteAll<InventorySlotRow>();
                List<InventorySlotRow> rows = new List<InventorySlotRow>(slots.Length);
                for (int i = 0; i < slots.Length; i++)
                {
                    rows.Add(new InventorySlotRow
                    {
                        SlotIndex = i,
                        ItemId = slots[i].ItemId ?? string.Empty,
                        Quantity = slots[i].Quantity
                    });
                }
                connection.InsertAll(rows);
            });
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"保存背包数据库失败：{exception}");
            return false;
        }
    }

    public void Close()
    {
        if (connection == null) return;
        connection.Close();
        connection = null;
    }
}
