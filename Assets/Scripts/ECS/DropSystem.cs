using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace BattleArena.ECS
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class DropSystem : SystemBase
    {
        private EntityQuery rulesQuery;
        private EntityQuery randomQuery;
        private EntityQuery enemyQuery;

        protected override void OnCreate()
        {
            rulesQuery = GetEntityQuery(ComponentType.ReadOnly<DropChance>());
            randomQuery = GetEntityQuery(typeof(DropRandomState));
            enemyQuery = GetEntityQuery(
                ComponentType.ReadOnly<EnemyTag>(),
                ComponentType.ReadOnly<EnemyKindData>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<EnemyDead>(),
                ComponentType.Exclude<DropRolled>());
        }

        protected override void OnUpdate()
        {
            if (rulesQuery.IsEmptyIgnoreFilter || randomQuery.IsEmptyIgnoreFilter || enemyQuery.IsEmptyIgnoreFilter) return;

            DropChance chance = rulesQuery.GetSingleton<DropChance>();
            DynamicBuffer<DropWeightEntry> weightBuffer = EntityManager.GetBuffer<DropWeightEntry>(rulesQuery.GetSingletonEntity(), true);
            NativeArray<DropWeightEntry> weights = new NativeArray<DropWeightEntry>(weightBuffer.Length, Allocator.Temp);
            for (int i = 0; i < weightBuffer.Length; i++) weights[i] = weightBuffer[i];
            Entity randomEntity = randomQuery.GetSingletonEntity();
            Random random = new Random(EntityManager.GetComponentData<DropRandomState>(randomEntity).Seed);

            NativeArray<Entity> enemies = enemyQuery.ToEntityArray(Allocator.Temp);
            NativeArray<EnemyKindData> kinds = enemyQuery.ToComponentDataArray<EnemyKindData>(Allocator.Temp);
            NativeArray<LocalTransform> transforms = enemyQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

            for (int i = 0; i < enemies.Length; i++)
            {
                Entity enemy = enemies[i];
                EntityManager.AddComponent<DropRolled>(enemy);

                float dropChance = kinds[i].Value == EnemyKind.Melee ? chance.Melee : chance.Ranged;
                if (random.NextFloat() >= dropChance) continue;

                int totalWeight = 0;
                for (int w = 0; w < weights.Length; w++)
                {
                    if (weights[w].EnemyKind == (byte)kinds[i].Value) totalWeight += weights[w].Weight;
                }
                if (totalWeight <= 0) continue;

                int roll = random.NextInt(0, totalWeight);
                bool found = false;
                DropWeightEntry chosen = default;
                for (int w = 0; w < weights.Length; w++)
                {
                    if (weights[w].EnemyKind != (byte)kinds[i].Value) continue;
                    roll -= weights[w].Weight;
                    if (roll < 0)
                    {
                        chosen = weights[w];
                        found = true;
                        break;
                    }
                }
                if (!found) continue;

                int quantity = random.NextInt(chosen.MinQuantity, chosen.MaxQuantity + 1);
                Entity drop = EntityManager.CreateEntity(typeof(DropItem), typeof(LocalTransform));
                EntityManager.SetComponentData(drop, new DropItem { ItemIndex = chosen.ItemIndex, Quantity = quantity });
                EntityManager.SetComponentData(drop, LocalTransform.FromPosition(transforms[i].Position));
            }

            enemies.Dispose();
            kinds.Dispose();
            transforms.Dispose();
            weights.Dispose();

            EntityManager.SetComponentData(randomEntity, new DropRandomState { Seed = random.state });
        }
    }
}
