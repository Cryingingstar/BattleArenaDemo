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
    public partial class ProjectileMoveSystem : SystemBase
    {
        private EntityQuery arenaQuery;
        private EntityQuery projectileQuery;

        protected override void OnCreate()
        {
            arenaQuery = GetEntityQuery(ComponentType.ReadOnly<ArenaConfig>());
            projectileQuery = GetEntityQuery(ComponentType.ReadOnly<Projectile>(), ComponentType.ReadWrite<LocalTransform>());
        }

        protected override void OnUpdate()
        {
            if (arenaQuery.IsEmptyIgnoreFilter || projectileQuery.IsEmptyIgnoreFilter) return;

            ArenaConfig arena = arenaQuery.GetSingleton<ArenaConfig>();
            float dt = World.Time.DeltaTime;

            NativeArray<Entity> entities = projectileQuery.ToEntityArray(Allocator.Temp);
            NativeArray<Projectile> projectiles = projectileQuery.ToComponentDataArray<Projectile>(Allocator.Temp);
            NativeArray<LocalTransform> transforms = projectileQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                Projectile projectile = projectiles[i];
                if (math.lengthsq(projectile.Velocity) < 0.0001f) continue;

                float2 position = transforms[i].Position.xy;
                float2 step = projectile.Velocity * dt;
                float2 next = position + step;

                bool despawn = next.x < arena.Min.x || next.y < arena.Min.y || next.x > arena.Max.x || next.y > arena.Max.y;
                if (!despawn && Physics2D.Linecast(position, next, arena.WallMask).collider != null) despawn = true;
                if (!despawn)
                {
                    projectile.Travelled += math.length(step);
                    if (projectile.Travelled > projectile.MaxDistance) despawn = true;
                }

                if (despawn)
                {
                    EntityManager.DestroyEntity(entities[i]);
                    continue;
                }

                LocalTransform updated = transforms[i];
                updated.Position = new float3(next, 0f);
                updated.Rotation = quaternion.RotateZ(math.atan2(projectile.Velocity.y, projectile.Velocity.x));
                EntityManager.SetComponentData(entities[i], updated);
                EntityManager.SetComponentData(entities[i], projectile);
            }

            entities.Dispose();
            projectiles.Dispose();
            transforms.Dispose();
        }
    }
}
