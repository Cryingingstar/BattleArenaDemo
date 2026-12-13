using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ItemDefinition
{
    public string Id;
    public string Name;
    public string IconKey;
    public Sprite Icon;
    public int MaxStack;
}

[Serializable]
public class EnemyDefinition
{
    public string Id;
    public float DropChance;
}

[Serializable]
public class DropEntry
{
    public string EnemyId;
    public string ItemId;
    public int Weight;
    public int MinQuantity;
    public int MaxQuantity;
}

[CreateAssetMenu(menuName = "BattleArena/Game Config", fileName = "GameConfig")]
public class GameConfig : ScriptableObject
{
    public List<ItemDefinition> Items = new List<ItemDefinition>();
    public List<EnemyDefinition> Enemies = new List<EnemyDefinition>();
    public List<DropEntry> Drops = new List<DropEntry>();

    public ItemDefinition FindItem(string id)
    {
        return Items.Find(item => item.Id == id);
    }

    public EnemyDefinition FindEnemy(string id)
    {
        return Enemies.Find(enemy => enemy.Id == id);
    }
}
