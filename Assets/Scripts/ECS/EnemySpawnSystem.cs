using System.Collections;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace BattleArena.ECS
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(FlowFieldSystem))]
    public partial class EnemySpawnSystem : SystemBase
    {
        private EntityQuery arenaQuery;
        private EntityQuery spawnConfigQuery;
        private EntityQuery spawnStateQuery;
        private EntityQuery playerQuery;
        private EntityQuery enemyQuery;
        private EntityQuery fieldQuery;
        private EntityQuery stressQuery;
        private EntityQuery activeQuery;

        protected override void OnCreate()
        {
            arenaQuery = GetEntityQuery(ComponentType.ReadOnly<ArenaConfig>());
            spawnConfigQuery = GetEntityQuery(ComponentType.ReadOnly<SpawnConfig>());
            spawnStateQuery = GetEntityQuery(typeof(SpawnState));
            playerQuery = GetEntityQuery(ComponentType.ReadOnly<PlayerPosition>());
            enemyQuery = GetEntityQuery(ComponentType.ReadOnly<EnemyTag>());
            fieldQuery = GetEntityQuery(ComponentType.ReadOnly<FlowCell>());
            stressQuery = GetEntityQuery(ComponentType.ReadOnly<StressConfig>());
            activeQuery = GetEntityQuery(ComponentType.ReadOnly<EnemyTag>(), ComponentType.Exclude<EnemyDead>());
        }

        protected override void OnUpdate()
        {
            if (arenaQuery.IsEmptyIgnoreFilter || spawnConfigQuery.IsEmptyIgnoreFilter || spawnStateQuery.IsEmptyIgnoreFilter || playerQuery.IsEmptyIgnoreFilter || fieldQuery.IsEmptyIgnoreFilter) return;

            ArenaConfig arena = arenaQuery.GetSingleton<ArenaConfig>();
            SpawnConfig config = spawnConfigQuery.GetSingleton<SpawnConfig>();
            Entity stateEntity = spawnStateQuery.GetSingletonEntity();
            SpawnState state = EntityManager.GetComponentData<SpawnState>(stateEntity);

            bool stress = !stressQuery.IsEmptyIgnoreFilter && stressQuery.GetSingleton<StressConfig>().Enabled;
            if (stress)
            {
                StressConfig stressConfig = stressQuery.GetSingleton<StressConfig>();
                int active = activeQuery.CalculateEntityCount();
                int deficit = stressConfig.Target - active;
                int spawnCount = math.min(math.max(0, deficit), math.max(1, stressConfig.BatchSize));
                for (int i = 0; i < spawnCount; i++) TrySpawn(arena, config, ref state);
                EntityManager.SetComponentData(stateEntity, state);
                return;
            }

            state.Timer += World.Time.DeltaTime;
            float threshold = state.Spawned ? config.Interval : config.FirstDelay;
            if (state.Timer < threshold)
            {
                EntityManager.SetComponentData(stateEntity, state);
                return;
            }

            state.Timer -= threshold;
            state.Spawned = true;

            if (enemyQuery.CalculateEntityCount() < config.MaxAlive)
            {
                TrySpawn(arena, config, ref state);
            }

            EntityManager.SetComponentData(stateEntity, state);
        }

        private void TrySpawn(ArenaConfig arena, SpawnConfig config, ref SpawnState state)
        {
            DynamicBuffer<FlowCell> cells = EntityManager.GetBuffer<FlowCell>(fieldQuery.GetSingletonEntity(), true);
            int width = (int)math.ceil((arena.Max.x - arena.Min.x) / arena.CellSize);
            int height = (int)math.ceil((arena.Max.y - arena.Min.y) / arena.CellSize);
            float2 player = playerQuery.GetSingleton<PlayerPosition>().Value;
            Unity.Mathematics.Random random = new Random(state.Seed);

            for (int attempt = 0; attempt < 20; attempt++)
            {
                int x = random.NextInt(0, width);
                int y = random.NextInt(0, height);
                if (cells[y * width + x].Blocked != 0) continue;

                float2 point = arena.Min + (new float2(x + 0.5f, y + 0.5f) * arena.CellSize);
                if (math.distance(point, player) < config.SafeRadius) continue;

                EnemyKind kind = state.NextKind == 0 ? EnemyKind.Melee : EnemyKind.Ranged;
                float health = kind == EnemyKind.Melee ? 30f : 20f;
                float speed = kind == EnemyKind.Melee ? 2f : 1.5f;

                Entity enemy = EntityManager.CreateEntity(typeof(EnemyTag), typeof(EnemyKindData),
                    typeof(EnemyHealth), typeof(EnemyMove),
                    typeof(EnemyState), typeof(EnemyAttack),
                    typeof(LocalTransform));
                
                EntityManager.SetComponentData(enemy, new EnemyKindData { Value = kind });
                EntityManager.SetComponentData(enemy, new EnemyHealth { Value = health, Max = health });
                EntityManager.SetComponentData(enemy, new EnemyMove { Speed = speed });
                EntityManager.SetComponentData(enemy, LocalTransform.FromPosition(new float3(point, 0f)));

                EnemyAttack attack = kind == EnemyKind.Melee
                    ? new EnemyAttack { Damage = 15f, Range = 1.2f, Windup = 0.5f, Interval = 1.5f, ProjectileSpeed = 0f }
                    : new EnemyAttack { Damage = 10f, Range = 6f, Windup = 0.6f, Interval = 2f, ProjectileSpeed = 5f };
                EntityManager.SetComponentData(enemy, attack);
                EntityManager.SetComponentData(enemy, new EnemyState { State = 0, Timer = 0f });

                state.NextKind = 1 - state.NextKind;
                state.Seed = random.state;
                return;
            }

            state.Seed = random.state;
        }
    }
}
