using BattleArena.ECS;
using System.Collections;
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

public class DropConfigBridge : MonoBehaviour
{
    private void Start()
    {
        GameConfig config = GameConfigProvider.Config;
        if (config == null) return;

        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;

        EntityQuery rulesQuery = em.CreateEntityQuery(typeof(DropChance));
        Entity rules;
        if (rulesQuery.IsEmptyIgnoreFilter)
        {
            rules = em.CreateEntity(typeof(DropChance));
            em.AddBuffer<DropWeightEntry>(rules);
        }
        else
        {
            rules = rulesQuery.GetSingletonEntity();
        }

        em.SetComponentData(rules, new DropChance
        {
            Melee = FindChance(config, "melee"),
            Ranged = FindChance(config, "ranged")
        });

        DynamicBuffer<DropWeightEntry> weights = em.GetBuffer<DropWeightEntry>(rules);
        weights.Clear();
        foreach (DropEntry drop in config.Drops)
        {
            int itemIndex = config.Items.FindIndex(item => item.Id == drop.ItemId);
            if (itemIndex < 0) continue;
            weights.Add(new DropWeightEntry
            {
                EnemyKind = drop.EnemyId == "melee" ? (byte)EnemyKind.Melee : (byte)EnemyKind.Ranged,
                ItemIndex = (byte)itemIndex,
                Weight = drop.Weight,
                MinQuantity = drop.MinQuantity,
                MaxQuantity = drop.MaxQuantity
            });
        }

        EntityQuery randomQuery = em.CreateEntityQuery(typeof(DropRandomState));
        if (randomQuery.IsEmptyIgnoreFilter)
        {
            Entity random = em.CreateEntity(typeof(DropRandomState));
            em.SetComponentData(random, new DropRandomState { Seed = 12345u });
        }
    }

    private static float FindChance(GameConfig config, string enemyId)
    {
        EnemyDefinition enemy = config.FindEnemy(enemyId);
        return enemy != null ? enemy.DropChance : 0f;
    }
}
