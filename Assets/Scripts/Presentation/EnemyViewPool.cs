using BattleArena.ECS;
using GameFramework.ObjectPool;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityGameFramework.Runtime;
using Entity = Unity.Entities.Entity;

public class EnemyViewPool : MonoBehaviour
{
    [SerializeField] private GameObject meleePrefab;
    [SerializeField] private GameObject rangedPrefab;

    private ObjectPoolComponent objectPool;
    private IObjectPool<EnemyViewObject> meleePool;
    private IObjectPool<EnemyViewObject> rangedPool;
    private readonly Dictionary<Entity, EnemyViewObject> views = new Dictionary<Entity, EnemyViewObject>();
    private readonly List<Entity> stale = new List<Entity>();

    private void Start()
    {
        objectPool = GameEntry.GetComponent<ObjectPoolComponent>();
        meleePool = GetOrCreatePool("EnemyView_Melee");
        rangedPool = GetOrCreatePool("EnemyView_Ranged");
    }

    private void LateUpdate()
    {
        if (meleePool == null) return;
        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;

        EntityQuery query = em.CreateEntityQuery(typeof(EnemyTag), typeof(EnemyKindData), typeof(LocalTransform));
        NativeArray<Entity> entities = query.ToEntityArray(Allocator.Temp);
        foreach (Entity entity in entities)
        {
            if (!views.TryGetValue(entity, out EnemyViewObject view))
            {
                view = Acquire(em.GetComponentData<EnemyKindData>(entity).Value);
                view.Bind(entity);
                views.Add(entity, view);
            }
            LocalTransform transform = em.GetComponentData<LocalTransform>(entity);
            view.SetTransform(new Vector3(transform.Position.x, transform.Position.y, 0f), transform.Rotation);

            byte state = em.HasComponent<EnemyState>(entity) ? em.GetComponentData<EnemyState>(entity).State : (byte)0;
            bool dead = em.HasComponent<EnemyDead>(entity);
            view.SetDead(dead);
            bool flashing = !dead && em.HasComponent<EnemyHitFlash>(entity) && em.GetComponentData<EnemyHitFlash>(entity).Timer > 0f;
            view.SetHitFlash(flashing);
            view.SetWindup(!dead && state == 1);
            view.SetAttackState(state);
            
            view.RefreshColors();
        }
        entities.Dispose();

        stale.Clear();
        foreach (KeyValuePair<Entity, EnemyViewObject> pair in views)
        {
            if (!em.Exists(pair.Key)) stale.Add(pair.Key);
        }
        foreach (Entity entity in stale)
        {
            ReleaseView(views[entity]);
            views.Remove(entity);
        }
    }

    private IObjectPool<EnemyViewObject> GetOrCreatePool(string name)
    {
        if (objectPool.HasObjectPool<EnemyViewObject>(name)) return objectPool.GetObjectPool<EnemyViewObject>(name);
        return objectPool.CreateSingleSpawnObjectPool<EnemyViewObject>(name);
    }

    private EnemyViewObject Acquire(EnemyKind kind)
    {
        IObjectPool<EnemyViewObject> pool = kind == EnemyKind.Melee ? meleePool : rangedPool;
        if (pool.CanSpawn(EnemyViewObject.ObjectName)) return pool.Spawn(EnemyViewObject.ObjectName);

        GameObject instance = Instantiate(kind == EnemyKind.Melee ? meleePrefab : rangedPrefab);

        instance.AddComponent<AnimationEventReceiver>();

        instance.transform.SetParent(transform, true);
        EnemyViewObject view = new EnemyViewObject();
        view.Initialize(instance, kind);
        pool.Register(view, false);
        return pool.Spawn(EnemyViewObject.ObjectName);
    }

    private void ReleaseView(EnemyViewObject view)
    {
        if (view.EntityRef == Entity.Null) return;
        view.Unbind();
        IObjectPool<EnemyViewObject> pool = view.Kind == EnemyKind.Melee ? meleePool : rangedPool;
        pool.Unspawn(view);
    }

    public void ReleaseAll()
    {
        if (meleePool == null) return;
        foreach (KeyValuePair<Entity, EnemyViewObject> pair in views) ReleaseView(pair.Value);
        views.Clear();
    }

    private void OnDestroy()
    {
        views.Clear();
    }
}
