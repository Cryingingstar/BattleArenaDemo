using BattleArena.ECS;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

public class PickupController : MonoBehaviour
{
    [SerializeField] private float pickupRange = 1.5f;
    [SerializeField] private InventoryManager inventory;
    [SerializeField] private PickupFeedback feedback;

    private EntityQuery dropQuery;
    private EntityQuery statusQuery;

    private void Start()
    {
        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
        dropQuery = em.CreateEntityQuery(ComponentType.ReadOnly<DropItem>(), ComponentType.ReadOnly<LocalTransform>());
        statusQuery = em.CreateEntityQuery(ComponentType.ReadOnly<PlayerStatus>());
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.E)) return;
        if (!GameManager.InputEnabled) return;
        if (statusQuery.IsEmptyIgnoreFilter || !statusQuery.GetSingleton<PlayerStatus>().Alive) return;

        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
        NativeArray<Entity> entities = dropQuery.ToEntityArray(Allocator.Temp);
        NativeArray<DropItem> drops = dropQuery.ToComponentDataArray<DropItem>(Allocator.Temp);
        NativeArray<LocalTransform> transforms = dropQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

        Vector2 playerPosition = transform.position;
        int nearest = -1;
        float nearestDistance = pickupRange;

        for (int i = 0; i < entities.Length; i++)
        {
            float distance = Vector2.Distance(playerPosition, transforms[i].Position.xy);
            if (distance > nearestDistance) continue;
            nearest = i;
            nearestDistance = distance;
        }

        if (nearest < 0)
        {
            entities.Dispose();
            drops.Dispose();
            transforms.Dispose();
            return;
        }

        Entity dropEntity = entities[nearest];
        int itemIndex = drops[nearest].ItemIndex;
        int quantity = drops[nearest].Quantity;

        entities.Dispose();
        drops.Dispose();
        transforms.Dispose();

        GameConfig config = GameConfigProvider.Config;
        ItemDefinition item = config != null && itemIndex < config.Items.Count ? config.Items[itemIndex] : null;
        if (item == null) return;

        if (inventory.TryAddItem(item, quantity))
        {
            em.DestroyEntity(dropEntity);
            feedback.Show($"拾取 {item.Name} x{quantity}");
        }
        else
        {
            feedback.Show("背包已满");
        }
    }
}
