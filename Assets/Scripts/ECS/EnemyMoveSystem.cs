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
    [UpdateAfter(typeof(FlowFieldSystem))]
    public partial class EnemyMoveSystem : SystemBase
    {
        private const float SeparationRadius = 1f;
        private const float SeparationStrength = 4f;
        private const float QueueDistance = 0.7f;
        private const float OverlapDistance = 0.5f;
        private const float OverlapPush = 0.25f;
        private const float TurnSpeed = 720f;
        private const float VelocitySharpness = 12f;

        private EntityQuery arenaQuery;
        private EntityQuery playerQuery;
        private EntityQuery enemyQuery;
        private EntityQuery fieldQuery;

        protected override void OnCreate()
        {
            arenaQuery = GetEntityQuery(ComponentType.ReadOnly<ArenaConfig>());
            playerQuery = GetEntityQuery(ComponentType.ReadOnly<PlayerPosition>());
            enemyQuery = GetEntityQuery(ComponentType.ReadOnly<EnemyTag>(), ComponentType.ReadWrite<LocalTransform>(),
                ComponentType.ReadWrite<EnemyMove>(), ComponentType.ReadOnly<EnemyState>(),
                ComponentType.ReadOnly<EnemyAttack>());
            fieldQuery = GetEntityQuery(ComponentType.ReadOnly<FlowCell>());
        }

        protected override void OnUpdate()
        {
            if (arenaQuery.IsEmptyIgnoreFilter || playerQuery.IsEmptyIgnoreFilter || enemyQuery.IsEmptyIgnoreFilter || fieldQuery.IsEmptyIgnoreFilter) return;

            ArenaConfig arena = arenaQuery.GetSingleton<ArenaConfig>();
            float2 player = playerQuery.GetSingleton<PlayerPosition>().Value;
            DynamicBuffer<FlowCell> cells = EntityManager.GetBuffer<FlowCell>(fieldQuery.GetSingletonEntity(), true);
            int width = (int)math.ceil((arena.Max.x - arena.Min.x) / arena.CellSize);
            int height = (int)math.ceil((arena.Max.y - arena.Min.y) / arena.CellSize);
            float dt = World.Time.DeltaTime;

            NativeArray<Entity> entities = enemyQuery.ToEntityArray(Allocator.Temp);
            NativeArray<LocalTransform> transforms = enemyQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            NativeArray<EnemyMove> moves = enemyQuery.ToComponentDataArray<EnemyMove>(Allocator.Temp);
            NativeArray<EnemyState> states = enemyQuery.ToComponentDataArray<EnemyState>(Allocator.Temp);
            NativeArray<EnemyAttack> attacks = enemyQuery.ToComponentDataArray<EnemyAttack>(Allocator.Temp);
            NativeArray<float2> positions = new NativeArray<float2>(entities.Length, Allocator.Temp);
            NativeArray<float2> facings = new NativeArray<float2>(entities.Length, Allocator.Temp);
            NativeArray<byte> alive = new NativeArray<byte>(entities.Length, Allocator.Temp);

            float cellSize = SeparationRadius;
            int gridWidth = math.max(1, (int)math.ceil((arena.Max.x - arena.Min.x) / cellSize));
            int gridHeight = math.max(1, (int)math.ceil((arena.Max.y - arena.Min.y) / cellSize));
            NativeParallelMultiHashMap<int, int> grid = new NativeParallelMultiHashMap<int, int>(math.max(1, entities.Length), Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                grid.Add(CellKey(transforms[i].Position.xy, arena, cellSize, gridWidth, gridHeight), i);
            }

            for (int i = 0; i < entities.Length; i++)
            {
                float2 position = transforms[i].Position.xy;
                alive[i] = (byte)(EntityManager.HasComponent<EnemyDead>(entities[i]) ? 0 : 1);
                if (alive[i] == 0)
                {
                    positions[i] = position;
                    facings[i] = 0f;
                    continue;
                }

                byte state = states[i].State;
                bool hold = state == 1 || (state == 2 && math.distance(position, player) <= attacks[i].Range);
                if (hold)
                {
                    positions[i] = position;
                    facings[i] = player - position;
                    moves[i] = new EnemyMove { Speed = moves[i].Speed, Velocity = float2.zero };
                    continue;
                }

                float2 flow = FlowDirection(position, cells, arena, width, height);
                float2 desired = math.lengthsq(flow) > 0.0001f ? math.normalize(flow) * moves[i].Speed : float2.zero;

                bool blockedAhead;
                float2 separation = Separation(i, grid, gridWidth, gridHeight, arena, cellSize, transforms, position, desired, out blockedAhead);
                if (blockedAhead) desired = float2.zero;

                float2 targetVelocity = desired + separation * SeparationStrength;
                float2 velocity = math.lerp(moves[i].Velocity, targetVelocity, 1f - math.exp(-VelocitySharpness * dt));
                if (math.lengthsq(velocity) > moves[i].Speed * moves[i].Speed) velocity = math.normalize(velocity) * moves[i].Speed;
                float speed = moves[i].Speed;
                moves[i] = new EnemyMove { Speed = speed, Velocity = velocity };

                float2 next = ClampToArena(position + velocity * dt, arena);
                positions[i] = AllowedPosition(position, next, cells, arena, width, height);
                facings[i] = math.lengthsq(velocity) > 0.01f
                    ? math.normalize(velocity)
                    : (math.lengthsq(flow) > 0.0001f ? math.normalize(flow) : player - position);
            }

            grid.Clear();
            for (int i = 0; i < positions.Length; i++)
            {
                grid.Add(CellKey(positions[i], arena, cellSize, gridWidth, gridHeight), i);
            }

            for (int i = 0; i < positions.Length; i++)
            {
                if (alive[i] == 0) continue;

                int2 cell = ToGridCell(positions[i], arena, cellSize, gridWidth, gridHeight);
                for (int x = cell.x - 1; x <= cell.x + 1; x++)
                {
                    for (int y = cell.y - 1; y <= cell.y + 1; y++)
                    {
                        if (x < 0 || x >= gridWidth || y < 0 || y >= gridHeight) continue;

                        int j;
                        NativeParallelMultiHashMapIterator<int> iterator;
                        if (!grid.TryGetFirstValue(y * gridWidth + x, out j, out iterator)) continue;

                        do
                        {
                            if (j <= i || alive[j] == 0) continue;

                            float2 offset = positions[i] - positions[j];
                            float distanceSq = math.lengthsq(offset);
                            if (distanceSq >= OverlapDistance * OverlapDistance) continue;

                            float2 push = distanceSq <= 0.0001f
                                ? new float2(OverlapDistance * OverlapPush, 0f)
                                : offset * ((OverlapDistance - math.sqrt(distanceSq)) / math.sqrt(distanceSq) * OverlapPush);
                            positions[i] += push;
                            positions[j] -= push;
                        } while (grid.TryGetNextValue(out j, ref iterator));
                    }
                }
            }

            float maxTurn = math.radians(TurnSpeed) * dt;
            for (int i = 0; i < entities.Length; i++)
            {
                if (alive[i] == 0) continue;

                float2 finalPosition = AllowedPosition(transforms[i].Position.xy, ClampToArena(positions[i], arena), cells, arena, width, height);
                float currentAngle = 2f * math.atan2(transforms[i].Rotation.value.z, transforms[i].Rotation.value.w);
                float targetAngle = math.lengthsq(facings[i]) > 0.0001f ? math.atan2(facings[i].y, facings[i].x) : currentAngle;
                float delta = math.atan2(math.sin(targetAngle - currentAngle), math.cos(targetAngle - currentAngle));
                quaternion rotation = quaternion.RotateZ(currentAngle + math.clamp(delta, -maxTurn, maxTurn));

                LocalTransform updated = transforms[i];
                updated.Position = new float3(finalPosition, 0f);
                updated.Rotation = rotation;
                EntityManager.SetComponentData(entities[i], updated);
                EntityManager.SetComponentData(entities[i], moves[i]);
            }

            grid.Dispose();
            entities.Dispose();
            transforms.Dispose();
            moves.Dispose();
            states.Dispose();
            attacks.Dispose();
            positions.Dispose();
            facings.Dispose();
            alive.Dispose();
        }

        private float2 Separation(int index, NativeParallelMultiHashMap<int, int> grid, int gridWidth, int gridHeight, ArenaConfig arena, float cellSize, NativeArray<LocalTransform> transforms, float2 position, float2 forward, out bool blockedAhead)
        {
            blockedAhead = false;
            float2 force = float2.zero;
            bool hasForward = math.lengthsq(forward) > 0.0001f;
            float2 forwardDir = hasForward ? math.normalize(forward) : float2.zero;

            int2 cell = ToGridCell(position, arena, cellSize, gridWidth, gridHeight);
            for (int x = cell.x - 1; x <= cell.x + 1; x++)
            {
                for (int y = cell.y - 1; y <= cell.y + 1; y++)
                {
                    if (x < 0 || x >= gridWidth || y < 0 || y >= gridHeight) continue;

                    int j;
                    NativeParallelMultiHashMapIterator<int> iterator;
                    if (!grid.TryGetFirstValue(y * gridWidth + x, out j, out iterator)) continue;

                    do
                    {
                        if (j == index) continue;

                        float2 offset = position - transforms[j].Position.xy;
                        float distanceSq = math.lengthsq(offset);
                        if (distanceSq <= 0.0001f) continue;
                        float distance = math.sqrt(distanceSq);

                        if (distance < SeparationRadius) force += (offset / distance) * (1f - distance / SeparationRadius);
                        if (hasForward && distance < QueueDistance && math.dot(-offset / distance, forwardDir) > 0.5f) blockedAhead = true;
                    } while (grid.TryGetNextValue(out j, ref iterator));
                }
            }

            return force;
        }

        private static int CellKey(float2 position, ArenaConfig arena, float cellSize, int gridWidth, int gridHeight)
        {
            int2 cell = ToGridCell(position, arena, cellSize, gridWidth, gridHeight);
            return cell.y * gridWidth + cell.x;
        }

        private static int2 ToGridCell(float2 position, ArenaConfig arena, float cellSize, int gridWidth, int gridHeight)
        {
            int2 cell = (int2)math.floor((position - arena.Min) / cellSize);
            cell.x = math.clamp(cell.x, 0, gridWidth - 1);
            cell.y = math.clamp(cell.y, 0, gridHeight - 1);
            return cell;
        }

        private float2 FlowDirection(float2 position, DynamicBuffer<FlowCell> cells, ArenaConfig arena, int width, int height)
        {
            int2 cell = ToCell(position, arena, width, height);
            FlowCell flow = cells[cell.y * width + cell.x];
            return new float2(flow.DirX, flow.DirY);
        }

        private int2 ToCell(float2 position, ArenaConfig arena, int width, int height)
        {
            int2 cell = (int2)math.floor((position - arena.Min) / arena.CellSize);
            cell.x = math.clamp(cell.x, 0, width - 1);
            cell.y = math.clamp(cell.y, 0, height - 1);
            return cell;
        }

        private float2 AllowedPosition(float2 from, float2 to, DynamicBuffer<FlowCell> cells, ArenaConfig arena, int width, int height)
        {
            if (IsFree(ToCell(to, arena, width, height), cells, width)) return to;
            float2 xOnly = new float2(to.x, from.y);
            if (IsFree(ToCell(xOnly, arena, width, height), cells, width)) return xOnly;
            float2 yOnly = new float2(from.x, to.y);
            if (IsFree(ToCell(yOnly, arena, width, height), cells, width)) return yOnly;
            return from;
        }

        private bool IsFree(int2 cell, DynamicBuffer<FlowCell> cells, int width)
        {
            return cells[cell.y * width + cell.x].Blocked == 0;
        }

        private float2 ClampToArena(float2 position, ArenaConfig arena)
        {
            return math.clamp(position, arena.Min, arena.Max);
        }
    }
}
