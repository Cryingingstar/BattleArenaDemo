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
    public partial class EnemyAttackSystem : SystemBase
    {
        private EntityQuery arenaQuery;
        private EntityQuery playerQuery;
        private EntityQuery statusQuery;
        private EntityQuery damageQuery;
        private EntityQuery enemyQuery;

        protected override void OnCreate()
        {
            arenaQuery = GetEntityQuery(ComponentType.ReadOnly<ArenaConfig>());
            playerQuery = GetEntityQuery(ComponentType.ReadOnly<PlayerPosition>());
            statusQuery = GetEntityQuery(ComponentType.ReadOnly<PlayerStatus>());
            damageQuery = GetEntityQuery(typeof(PlayerDamage));
            enemyQuery = GetEntityQuery(
                ComponentType.ReadOnly<EnemyTag>(),
                ComponentType.ReadOnly<EnemyKindData>(),
                ComponentType.ReadOnly<EnemyAttack>(),
                ComponentType.ReadWrite<EnemyState>(),
                ComponentType.ReadOnly<LocalTransform>());
        }

        protected override void OnUpdate()
        {
            if (arenaQuery.IsEmptyIgnoreFilter || playerQuery.IsEmptyIgnoreFilter || statusQuery.IsEmptyIgnoreFilter || damageQuery.IsEmptyIgnoreFilter || enemyQuery.IsEmptyIgnoreFilter) return;

            ArenaConfig arena = arenaQuery.GetSingleton<ArenaConfig>();
            float2 player = playerQuery.GetSingleton<PlayerPosition>().Value;
            PlayerStatus status = statusQuery.GetSingleton<PlayerStatus>();
            Entity damageEntity = damageQuery.GetSingletonEntity();
            PlayerDamage damage = EntityManager.GetComponentData<PlayerDamage>(damageEntity);
            float dt = World.Time.DeltaTime;

            NativeArray<Entity> entities = enemyQuery.ToEntityArray(Allocator.Temp);
            NativeArray<EnemyKindData> kinds = enemyQuery.ToComponentDataArray<EnemyKindData>(Allocator.Temp);
            NativeArray<EnemyAttack> attacks = enemyQuery.ToComponentDataArray<EnemyAttack>(Allocator.Temp);
            NativeArray<EnemyState> states = enemyQuery.ToComponentDataArray<EnemyState>(Allocator.Temp);
            NativeArray<LocalTransform> transforms = enemyQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                if (EntityManager.HasComponent<EnemyDead>(entities[i])) continue;

                EnemyAttack attack = attacks[i];
                EnemyState state = states[i];
                float2 position = transforms[i].Position.xy;
                float distance = math.distance(position, player);

                if (state.State == 0)
                {
                    if (status.Alive && distance <= attack.Range && LineOfSight(position, player, arena.WallMask))
                    {
                        state.State = 1;
                        state.Timer = attack.Windup;
                    }
                }
                else if (state.State == 1)
                {
                    state.Timer -= dt;
                    if (state.Timer <= 0f)
                    {
                        bool connected = status.Alive && !status.Invulnerable && distance <= attack.Range && LineOfSight(position, player, arena.WallMask);
                        if (connected)
                        {
                            if (kinds[i].Value == EnemyKind.Melee)
                            {
                                if (!status.Invulnerable) damage.Amount += attack.Damage;
                            }
                            else
                            {
                                SpawnProjectile(position, player, attack);
                            }
                        }
                        state.State = 2;
                        state.Timer = attack.Interval;
                    }
                }
                else
                {
                    state.Timer -= dt;
                    if (state.Timer <= 0f) state.State = 0;
                }

                EntityManager.SetComponentData(entities[i], state);
            }

            entities.Dispose();
            kinds.Dispose();
            attacks.Dispose();
            states.Dispose();
            transforms.Dispose();
            EntityManager.SetComponentData(damageEntity, damage);
        }

        private bool LineOfSight(float2 from, float2 to, int wallMask)
        {
            return Physics2D.Linecast(from, to, wallMask).collider == null;
        }

        private void SpawnProjectile(float2 from, float2 to, EnemyAttack attack)
        {
            float2 direction = math.normalize(to - from);
            float2 muzzle = from + direction * 0.4f;

            Entity bullet = EntityManager.CreateEntity(typeof(Projectile), typeof(LocalTransform));
            EntityManager.SetComponentData(bullet, new Projectile
            {
                Kind = ProjectileKind.EnemyBullet,
                Velocity = direction * attack.ProjectileSpeed,
                Damage = attack.Damage,
                Radius = 0.15f,
                MaxDistance = 20f,
                Travelled = 0f
            });
            EntityManager.SetComponentData(bullet, LocalTransform.FromPositionRotation(new float3(muzzle, 0f), quaternion.RotateZ(math.atan2(direction.y, direction.x))));
        }
    }
}
