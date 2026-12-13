using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace BattleArena.ECS
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class EnemyStatusSystem : SystemBase
    {
        protected override void OnUpdate()
        {
            float dt = World.Time.DeltaTime;

            EntityQuery flashQuery = GetEntityQuery(typeof(EnemyHitFlash));
            NativeArray<Entity> flashEntities = flashQuery.ToEntityArray(Allocator.Temp);
            foreach (Entity entity in flashEntities)
            {
                EnemyHitFlash flash = EntityManager.GetComponentData<EnemyHitFlash>(entity);
                flash.Timer -= dt;
                EntityManager.SetComponentData(entity, flash);
            }
            flashEntities.Dispose();

            EntityQuery deadQuery = GetEntityQuery(typeof(EnemyDead));
            NativeArray<Entity> deadEntities = deadQuery.ToEntityArray(Allocator.Temp);
            foreach (Entity entity in deadEntities)
            {
                EnemyDead dead = EntityManager.GetComponentData<EnemyDead>(entity);
                dead.Timer -= dt;
                if (dead.Timer <= 0f)
                {
                    EntityManager.DestroyEntity(entity);
                    continue;
                }
                EntityManager.SetComponentData(entity, dead);
            }
            deadEntities.Dispose();
        }
    }
}
