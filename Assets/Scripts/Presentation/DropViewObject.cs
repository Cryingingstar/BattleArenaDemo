using GameFramework.ObjectPool;
using System.Collections;
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

public class DropViewObject : ObjectBase
{
    public const string ObjectName = "DropView";

    private SpriteRenderer spriteRenderer;

    public Entity EntityRef { get; private set; }
    public GameObject View => (GameObject)Target;

    public void Initialize(GameObject view)
    {
        base.Initialize(ObjectName, view);
        spriteRenderer = view.GetComponent<SpriteRenderer>();
    }

    public void Bind(Entity entity, Sprite sprite, float worldSize)
    {
        EntityRef = entity;
        spriteRenderer.sprite = sprite;

        float size = sprite != null ? Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y) : 1f;
        View.transform.localScale = Vector3.one * (size > 0.0001f ? worldSize / size : 1f);
        View.SetActive(true);
    }

    public void Unbind()
    {
        EntityRef = Entity.Null;
        View.SetActive(false);
    }

    protected override void OnSpawn()
    {
        View.SetActive(true);
    }

    protected override void OnUnspawn()
    {
        View.SetActive(false);
    }

    protected override void Release(bool isShutdown)
    {
        Object.Destroy(View);
    }
}
