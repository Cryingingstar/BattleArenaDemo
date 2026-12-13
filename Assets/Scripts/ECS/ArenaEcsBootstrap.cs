using System.Collections;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace BattleArena.ECS
{
    public class ArenaEcsBootstrap : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private float cellSize = 0.5f;
        [SerializeField] private Vector2 arenaMin = new Vector2(-18.2f, -9.2f);
        [SerializeField] private Vector2 arenaMax = new Vector2(18.2f, 9.2f);
        [SerializeField] private int wallLayer = 8;
        [SerializeField] private float firstSpawnDelay = 2f;
        [SerializeField] private float spawnInterval = 2f;
        [SerializeField] private int maxAlive = 20;
        [SerializeField] private float safeRadius = 3f;

        private Entity playerEntity;

        private void Start()
        {
            EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
            if (em.CreateEntityQuery(typeof(ArenaConfig)).IsEmptyIgnoreFilter)
            {
                Entity config = em.CreateEntity(typeof(ArenaConfig));
                em.SetComponentData(config, new ArenaConfig
                {
                    CellSize = cellSize,
                    Min = (float2)arenaMin,
                    Max = (float2)arenaMax,
                    WallMask = 1 << wallLayer
                });
            }

            EntityQuery playerQuery = em.CreateEntityQuery(typeof(PlayerPosition));
            playerEntity = playerQuery.IsEmptyIgnoreFilter ? em.CreateEntity(typeof(PlayerPosition)) : playerQuery.GetSingletonEntity();

            if (em.CreateEntityQuery(typeof(SpawnConfig)).IsEmptyIgnoreFilter)
            {
                Entity spawnConfig = em.CreateEntity(typeof(SpawnConfig));
                em.SetComponentData(spawnConfig, new SpawnConfig
                {
                    FirstDelay = firstSpawnDelay,
                    Interval = spawnInterval,
                    MaxAlive = maxAlive,
                    SafeRadius = safeRadius
                });
            }

            if (em.CreateEntityQuery(typeof(SpawnState)).IsEmptyIgnoreFilter)
            {
                Entity spawnState = em.CreateEntity(typeof(SpawnState));
                em.SetComponentData(spawnState, new SpawnState { Timer = 0f, Spawned = false, NextKind = 0, Seed = 12345u });
            }
        }

        private void Update()
        {
            EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
            em.SetComponentData(playerEntity, new PlayerPosition { Value = (float2)((Vector2)player.position) });
        }
    }
}
