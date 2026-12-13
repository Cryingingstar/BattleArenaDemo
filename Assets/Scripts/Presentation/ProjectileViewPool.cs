using BattleArena.ECS;
using GameFramework.ObjectPool;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityGameFramework.Runtime;
using Entity = Unity.Entities.Entity;

public class ProjectileViewPool : MonoBehaviour
{
    [SerializeField] private GameObject playerBulletPrefab;
    [SerializeField] private GameObject enemyBulletPrefab;

    private ObjectPoolComponent objectPool;
    private IObjectPool<ProjectileViewObject> playerBulletPool;
    private IObjectPool<ProjectileViewObject> enemyBulletPool;
    private readonly Dictionary<Entity, ProjectileViewObject> views = new Dictionary<Entity, ProjectileViewObject>();
    private readonly List<Entity> stale = new List<Entity>();

    private void Start()
    {
        objectPool = GameEntry.GetComponent<ObjectPoolComponent>();
        playerBulletPool = GetOrCreatePool("ProjectileView_Player");
        enemyBulletPool = GetOrCreatePool("ProjectileView_Enemy");
    }

    private IObjectPool<ProjectileViewObject> GetOrCreatePool(string name)
    {
        if (objectPool.HasObjectPool<ProjectileViewObject>(name)) return objectPool.GetObjectPool<ProjectileViewObject>(name);
        return objectPool.CreateSingleSpawnObjectPool<ProjectileViewObject>(name);
    }

    private void LateUpdate()
    {
        if (playerBulletPool == null) return;
        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
        EntityQuery query = em.CreateEntityQuery(typeof(Projectile), typeof(LocalTransform));
        NativeArray<Entity> entities = query.ToEntityArray(Allocator.Temp);
        foreach (Entity entity in entities)
        {
            if (!views.TryGetValue(entity, out ProjectileViewObject view))
            {
                view = Acquire(em.GetComponentData<Projectile>(entity).Kind);
                view.Bind(entity);
                views.Add(entity, view);
            }
            LocalTransform transform = em.GetComponentData<LocalTransform>(entity);
            view.View.transform.SetPositionAndRotation(new Vector3(transform.Position.x, transform.Position.y, 0f), transform.Rotation);
        }
        entities.Dispose();

        stale.Clear();
        foreach (KeyValuePair<Entity, ProjectileViewObject> pair in views)
        {
            if (!em.Exists(pair.Key)) stale.Add(pair.Key);
        }
        foreach (Entity entity in stale)
        {
            ReleaseView(views[entity]);
            views.Remove(entity);
        }
    }

    private ProjectileViewObject Acquire(ProjectileKind kind)
    {
        IObjectPool<ProjectileViewObject> pool = kind == ProjectileKind.PlayerBullet ? playerBulletPool : enemyBulletPool;
        if (pool.CanSpawn(ProjectileViewObject.ObjectName)) return pool.Spawn(ProjectileViewObject.ObjectName);

        GameObject instance = Instantiate(kind == ProjectileKind.PlayerBullet ? playerBulletPrefab : enemyBulletPrefab);
        instance.transform.SetParent(transform, true);
        ProjectileViewObject view = new ProjectileViewObject();
        view.Initialize(instance, kind);
        pool.Register(view, false);
        return pool.Spawn(ProjectileViewObject.ObjectName);
    }

    private void ReleaseView(ProjectileViewObject view)
    {
        if (view.EntityRef == Entity.Null) return;
        view.Unbind();
        IObjectPool<ProjectileViewObject> pool = view.Kind == ProjectileKind.PlayerBullet ? playerBulletPool : enemyBulletPool;
        pool.Unspawn(view);
    }

    public void ReleaseAll()
    {
        if (playerBulletPool == null) return;
        foreach (KeyValuePair<Entity, ProjectileViewObject> pair in views) ReleaseView(pair.Value);
        views.Clear();
    }

    private void OnDestroy()
    {
        views.Clear();
    }
}
