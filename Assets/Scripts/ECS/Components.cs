using Unity.Entities;
using Unity.Mathematics;

namespace BattleArena.ECS
{
    public struct ArenaConfig : IComponentData
    {
        public float CellSize;
        public float2 Min;
        public float2 Max;
        public int WallMask;
    }

    public struct PlayerPosition : IComponentData
    {
        public float2 Value;
    }

    public struct FlowField : IComponentData { }

    [InternalBufferCapacity(0)]
    public struct FlowCell : IBufferElementData
    {
        public byte Blocked;
        public ushort Distance;
        public sbyte DirX;
        public sbyte DirY;
    }

    public enum EnemyKind : byte
    {
        Melee = 0,
        Ranged = 1
    }

    public struct SpawnConfig : IComponentData
    {
        public float FirstDelay;
        public float Interval;
        public int MaxAlive;
        public float SafeRadius;
    }

    public struct SpawnState : IComponentData
    {
        public float Timer;
        public bool Spawned;
        public int NextKind;
        public uint Seed;
    }

    public struct EnemyTag : IComponentData { }

    public struct EnemyKindData : IComponentData
    {
        public EnemyKind Value;
    }

    public struct EnemyHealth : IComponentData
    {
        public float Value;
        public float Max;
    }

    public struct EnemyMove : IComponentData
    {
        public float Speed;
        public float2 Velocity;
    }

    public enum ProjectileKind : byte
    {
        PlayerBullet = 0,
        EnemyBullet = 1
    }

    public struct Projectile : IComponentData
    {
        public ProjectileKind Kind;
        public float2 Velocity;
        public float Damage;
        public float Radius;
        public float MaxDistance;
        public float Travelled;
    }

    public struct EnemyDead : IComponentData
    {
        public float Timer;
    }

    public struct EnemyHitFlash : IComponentData
    {
        public float Timer;
    }

    public struct PlayerStatus : IComponentData
    {
        public bool Invulnerable;
        public bool Alive;
    }

    public struct PlayerDamage : IComponentData
    {
        public float Amount;
    }

    public struct EnemyState : IComponentData
    {
        public byte State;
        public float Timer;
    }

    public struct EnemyAttack : IComponentData
    {
        public float Damage;
        public float Range;
        public float Windup;
        public float Interval;
        public float ProjectileSpeed;
    }

    public struct DropChance : IComponentData
    {
        public float Melee;
        public float Ranged;
    }

    public struct DropRandomState : IComponentData
    {
        public uint Seed;
    }

    public struct DropItem : IComponentData
    {
        public byte ItemIndex;
        public int Quantity;
    }

    public struct DropRolled : IComponentData { }

    [InternalBufferCapacity(8)]
    public struct DropWeightEntry : IBufferElementData
    {
        public byte EnemyKind;
        public byte ItemIndex;
        public int Weight;
        public int MinQuantity;
        public int MaxQuantity;
    }

    public struct RunStats : IComponentData
    {
        public int Kills;
    }

    public struct StressConfig : IComponentData
    {
        public bool Enabled;
        public int Target;
        public int BatchSize;
    }
}
