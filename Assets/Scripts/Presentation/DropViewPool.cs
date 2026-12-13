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

public class DropViewPool : MonoBehaviour
{
    [SerializeField] private float dropWorldSize = 0.6f;
    [SerializeField] private int sortingOrder = 9;

    private ObjectPoolComponent objectPool;
    private IObjectPool<DropViewObject> pool;
    private EntityQuery dropQuery;
    private GameConfig config;
    private readonly Dictionary<Entity, DropViewObject> views = new Dictionary<Entity, DropViewObject>();
    private readonly List<Entity> stale = new List<Entity>();

    private void Start()
    {
        objectPool = GameEntry.GetComponent<ObjectPoolComponent>();
        pool = objectPool.HasObjectPool<DropViewObject>(DropViewObject.ObjectName)
            ? objectPool.GetObjectPool<DropViewObject>(DropViewObject.ObjectName)
            : objectPool.CreateSingleSpawnObjectPool<DropViewObject>(DropViewObject.ObjectName);

        config = GameConfigProvider.Config;

        dropQuery = World.DefaultGameObjectInjectionWorld.EntityManager.CreateEntityQuery(
            ComponentType.ReadOnly<DropItem>(), ComponentType.ReadOnly<LocalTransform>());
    }

    private void LateUpdate()
    {
        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
        NativeArray<Entity> entities = dropQuery.ToEntityArray(Allocator.Temp);
        NativeArray<DropItem> drops = dropQuery.ToComponentDataArray<DropItem>(Allocator.Temp);
        NativeArray<LocalTransform> transforms = dropQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            DropViewObject view;
            if (!views.TryGetValue(entity, out view))
            {
                view = Acquire();
                view.Bind(entity, ResolveSprite(drops[i].ItemIndex), dropWorldSize);
                views.Add(entity, view);
            }

            view.View.transform.position = new Vector3(transforms[i].Position.x, transforms[i].Position.y, 0f);
        }

        entities.Dispose();
        drops.Dispose();
        transforms.Dispose();

        stale.Clear();
        foreach (KeyValuePair<Entity, DropViewObject> pair in views)
        {
            if (!em.Exists(pair.Key)) stale.Add(pair.Key);
        }
        foreach (Entity entity in stale)
        {
            DropViewObject view = views[entity];
            view.Unbind();
            pool.Unspawn(view);
            views.Remove(entity);
        }
    }

    private DropViewObject Acquire()
    {
        if (pool.CanSpawn(DropViewObject.ObjectName)) return pool.Spawn(DropViewObject.ObjectName);

        GameObject instance = new GameObject("DropView");
        instance.transform.SetParent(transform, false);
        SpriteRenderer renderer = instance.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = sortingOrder;

        DropViewObject view = new DropViewObject();
        view.Initialize(instance);
        pool.Register(view, false);
        return pool.Spawn(DropViewObject.ObjectName);
    }

    public void ReleaseAll()
    {
        if (pool == null) return;
        foreach (KeyValuePair<Entity, DropViewObject> pair in views)
        {
            pair.Value.Unbind();
            pool.Unspawn(pair.Value);
        }
        views.Clear();
    }

    private Sprite ResolveSprite(byte itemIndex)
    {
        if (config == null || itemIndex >= config.Items.Count) return null;
        return config.Items[itemIndex].Icon;
    }
}
