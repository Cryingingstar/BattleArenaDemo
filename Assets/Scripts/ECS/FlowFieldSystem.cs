using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace BattleArena.ECS
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class FlowFieldSystem : SystemBase
    {
        private EntityQuery configQuery;
        private EntityQuery playerQuery;
        private Entity fieldEntity;
        private int2 gridSize;
        private int2 lastPlayerCell;
        private bool hasField;
        private bool hasSeed;

        private static readonly int2[] NeighborOffsets =
        {
            new int2(1, 0), new int2(-1, 0), new int2(0, 1), new int2(0, -1),
            new int2(1, 1), new int2(1, -1), new int2(-1, 1), new int2(-1, -1)
        };

        protected override void OnCreate()
        {
            configQuery = GetEntityQuery(ComponentType.ReadOnly<ArenaConfig>());
            playerQuery = GetEntityQuery(ComponentType.ReadOnly<PlayerPosition>());
        }

        protected override void OnUpdate()
        {
            if (configQuery.IsEmptyIgnoreFilter || playerQuery.IsEmptyIgnoreFilter) return;

            ArenaConfig config = configQuery.GetSingleton<ArenaConfig>();
            int2 size = new int2(
                (int)math.ceil((config.Max.x - config.Min.x) / config.CellSize),
                (int)math.ceil((config.Max.y - config.Min.y) / config.CellSize));

            if (!hasField || size.x != gridSize.x || size.y != gridSize.y)
            {
                CreateField(size);
                BakeBlocked(config);
                hasField = true;
                hasSeed = false;
            }

            float2 player = playerQuery.GetSingleton<PlayerPosition>().Value;
            int2 playerCell = WorldToCell(player, config);
            if (hasSeed && playerCell.x == lastPlayerCell.x && playerCell.y == lastPlayerCell.y) return;

            if (!TryFindSeed(config, playerCell, player, out int2 seed))
            {
                hasSeed = false;
                return;
            }

            BuildField(seed);
            lastPlayerCell = playerCell;
            hasSeed = true;
        }

        private void CreateField(int2 size)
        {
            if (fieldEntity != Entity.Null && EntityManager.Exists(fieldEntity)) EntityManager.DestroyEntity(fieldEntity);
            fieldEntity = EntityManager.CreateEntity(typeof(FlowField));
            DynamicBuffer<FlowCell> cells = EntityManager.AddBuffer<FlowCell>(fieldEntity);
            cells.ResizeUninitialized(size.x * size.y);
            gridSize = size;
        }

        private void BakeBlocked(ArenaConfig config)
        {
            Physics2D.SyncTransforms();
            DynamicBuffer<FlowCell> cells = EntityManager.GetBuffer<FlowCell>(fieldEntity);
            for (int y = 0; y < gridSize.y; y++)
            {
                for (int x = 0; x < gridSize.x; x++)
                {
                    float2 center = config.Min + (new float2(x + 0.5f, y + 0.5f) * config.CellSize);
                    bool outside = center.x < config.Min.x || center.y < config.Min.y || center.x > config.Max.x || center.y > config.Max.y;
                    byte blocked = outside || Physics2D.OverlapBox(center, Vector2.one * config.CellSize, 0f, config.WallMask) ? (byte)1 : (byte)0;
                    cells[y * gridSize.x + x] = new FlowCell { Blocked = blocked, Distance = ushort.MaxValue, DirX = 0, DirY = 0 };
                }
            }
        }

        private int2 WorldToCell(float2 position, ArenaConfig config)
        {
            int2 cell = (int2)math.floor((position - config.Min) / config.CellSize);
            cell.x = math.clamp(cell.x, 0, gridSize.x - 1);
            cell.y = math.clamp(cell.y, 0, gridSize.y - 1);
            return cell;
        }

        private bool TryFindSeed(ArenaConfig config, int2 playerCell, float2 player, out int2 seed)
        {
            seed = int2.zero;
            DynamicBuffer<FlowCell> cells = EntityManager.GetBuffer<FlowCell>(fieldEntity);
            if (cells[playerCell.y * gridSize.x + playerCell.x].Blocked == 0)
            {
                seed = playerCell;
                return true;
            }

            float best = float.MaxValue;
            for (int r = 1; r <= 3; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (math.abs(dx) != r && math.abs(dy) != r) continue;
                        int2 candidate = playerCell + new int2(dx, dy);
                        if (candidate.x < 0 || candidate.y < 0 || candidate.x >= gridSize.x || candidate.y >= gridSize.y) continue;
                        if (cells[candidate.y * gridSize.x + candidate.x].Blocked != 0) continue;
                        float2 center = config.Min + (new float2(candidate.x + 0.5f, candidate.y + 0.5f) * config.CellSize);
                        float distance = math.distancesq(center, player);
                        if (distance < best)
                        {
                            best = distance;
                            seed = candidate;
                        }
                    }
                }
            }
            return best < float.MaxValue;
        }

        private void BuildField(int2 seed)
        {
            DynamicBuffer<FlowCell> cells = EntityManager.GetBuffer<FlowCell>(fieldEntity);
            for (int i = 0; i < cells.Length; i++)
            {
                FlowCell cell = cells[i];
                cell.Distance = ushort.MaxValue;
                cell.DirX = 0;
                cell.DirY = 0;
                cells[i] = cell;
            }

            var queue = new NativeQueue<int>(Allocator.Temp);
            int seedIndex = seed.y * gridSize.x + seed.x;
            FlowCell seedCell = cells[seedIndex];
            seedCell.Distance = 0;
            cells[seedIndex] = seedCell;
            queue.Enqueue(seedIndex);

            while (queue.TryDequeue(out int index))
            {
                int x = index % gridSize.x;
                int y = index / gridSize.x;
                ushort distance = (ushort)(cells[index].Distance + 1);
                for (int dir = 0; dir < NeighborOffsets.Length; dir++)
                {
                    int2 offset = NeighborOffsets[dir];
                    int2 neighbor = new int2(x, y) + offset;
                    if (neighbor.x < 0 || neighbor.y < 0 || neighbor.x >= gridSize.x || neighbor.y >= gridSize.y) continue;
                    if (offset.x != 0 && offset.y != 0 && (!IsFreeCell(x + offset.x, y, cells) || !IsFreeCell(x, y + offset.y, cells))) continue;

                    int neighborIndex = neighbor.y * gridSize.x + neighbor.x;
                    FlowCell neighborCell = cells[neighborIndex];
                    if (neighborCell.Blocked != 0 || neighborCell.Distance != ushort.MaxValue) continue;
                    neighborCell.Distance = distance;
                    neighborCell.DirX = (sbyte)-offset.x;
                    neighborCell.DirY = (sbyte)-offset.y;
                    cells[neighborIndex] = neighborCell;
                    queue.Enqueue(neighborIndex);
                }
            }

            queue.Dispose();
        }

        private bool IsFreeCell(int x, int y, DynamicBuffer<FlowCell> cells)
        {
            return cells[y * gridSize.x + x].Blocked == 0;
        }
    }
}
