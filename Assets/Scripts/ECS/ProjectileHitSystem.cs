using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace BattleArena.ECS
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(ProjectileMoveSystem))]
    public partial class ProjectileHitSystem : SystemBase
    {
        private const float EnemyRadius = 0.35f;
        private const float PlayerRadius = 0.3f;
        private const float MeleeDeathDuration = 1f;
        private const float RangedDeathDuration = 2.34f;

        private EntityQuery projectileQuery;
        private EntityQuery enemyQuery;
        private EntityQuery playerQuery;
        private EntityQuery statusQuery;
        private EntityQuery damageQuery;
        private EntityQuery statsQuery;

        protected override void OnCreate()
        {
            projectileQuery = GetEntityQuery(ComponentType.ReadOnly<Projectile>(), ComponentType.ReadOnly<LocalTransform>());
            enemyQuery = GetEntityQuery(ComponentType.ReadOnly<EnemyTag>(), ComponentType.ReadOnly<EnemyKindData>(), ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadWrite<EnemyHealth>());
            playerQuery = GetEntityQuery(ComponentType.ReadOnly<PlayerPosition>());
            statusQuery = GetEntityQuery(ComponentType.ReadOnly<PlayerStatus>());
            damageQuery = GetEntityQuery(typeof(PlayerDamage));
            statsQuery = GetEntityQuery(typeof(RunStats));
        }

        protected override void OnUpdate()
        {
            if (projectileQuery.IsEmptyIgnoreFilter) return;
            if (playerQuery.IsEmptyIgnoreFilter || statusQuery.IsEmptyIgnoreFilter || damageQuery.IsEmptyIgnoreFilter) return;

            float2 player = playerQuery.GetSingleton<PlayerPosition>().Value;
            PlayerStatus status = statusQuery.GetSingleton<PlayerStatus>();
            Entity damageEntity = damageQuery.GetSingletonEntity();
            PlayerDamage damage = EntityManager.GetComponentData<PlayerDamage>(damageEntity);

            NativeArray<Entity> projectiles = projectileQuery.ToEntityArray(Allocator.Temp);
            NativeArray<Projectile> projectileData = projectileQuery.ToComponentDataArray<Projectile>(Allocator.Temp);
            NativeArray<LocalTransform> projectileTransforms = projectileQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

            if (!enemyQuery.IsEmptyIgnoreFilter)
            {
                NativeArray<Entity> enemies = enemyQuery.ToEntityArray(Allocator.Temp);
                NativeArray<EnemyKindData> kinds = enemyQuery.ToComponentDataArray<EnemyKindData>(Allocator.Temp);
                NativeArray<EnemyHealth> healths = enemyQuery.ToComponentDataArray<EnemyHealth>(Allocator.Temp);
                NativeArray<LocalTransform> enemyTransforms = enemyQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

                for (int i = 0; i < projectiles.Length; i++)
                {
                    Projectile projectile = projectileData[i];
                    if (projectile.Kind != ProjectileKind.PlayerBullet) continue;

                    float2 position = projectileTransforms[i].Position.xy;
                    for (int j = 0; j < enemies.Length; j++)
                    {
                        Entity enemy = enemies[j];
                        if (EntityManager.HasComponent<EnemyDead>(enemy)) continue;
                        if (math.distance(position, enemyTransforms[j].Position.xy) > EnemyRadius + projectile.Radius) continue;

                        EnemyHealth health = healths[j];
                        health.Value -= projectile.Damage;
                        healths[j] = health;
                        EntityManager.SetComponentData(enemy, health);

                        if (EntityManager.HasComponent<EnemyHitFlash>(enemy)) EntityManager.SetComponentData(enemy, new EnemyHitFlash { Timer = 0.12f });
                        else EntityManager.AddComponentData(enemy, new EnemyHitFlash { Timer = 0.12f });

                        if (health.Value <= 0f)
                        {
                            float duration = kinds[j].Value == EnemyKind.Melee ? MeleeDeathDuration : RangedDeathDuration;
                            EntityManager.AddComponentData(enemy, new EnemyDead { Timer = duration });

                            if (!statsQuery.IsEmptyIgnoreFilter)
                            {
                                Entity statsEntity = statsQuery.GetSingletonEntity();
                                RunStats stats = EntityManager.GetComponentData<RunStats>(statsEntity);
                                stats.Kills++;
                                EntityManager.SetComponentData(statsEntity, stats);
                            }
                        }

                        EntityManager.DestroyEntity(projectiles[i]);
                        break;
                    }
                }

                enemies.Dispose();
                kinds.Dispose();
                healths.Dispose();
                enemyTransforms.Dispose();
            }

            for (int i = 0; i < projectiles.Length; i++)
            {
                Projectile projectile = projectileData[i];
                if (projectile.Kind != ProjectileKind.EnemyBullet) continue;
                if (math.distance(projectileTransforms[i].Position.xy, player) > PlayerRadius + projectile.Radius) continue;

                if (status.Alive && !status.Invulnerable) damage.Amount += projectile.Damage;
                EntityManager.DestroyEntity(projectiles[i]);
            }

            EntityManager.SetComponentData(damageEntity, damage);

            projectiles.Dispose();
            projectileData.Dispose();
            projectileTransforms.Dispose();
        }
    }
}
