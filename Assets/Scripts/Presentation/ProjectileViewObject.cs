using BattleArena.ECS;
using GameFramework.ObjectPool;
using System.Collections;
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

public class ProjectileViewObject : ObjectBase
{
    public const string ObjectName = "ProjectileView";

    private Animator animator;
    public ProjectileKind Kind { get; private set; }
    public Entity EntityRef { get; private set; }
    public GameObject View => (GameObject)Target;

    public void Initialize(GameObject view, ProjectileKind kind)
    {
        base.Initialize(ObjectName, view);
        Kind = kind;
        animator = view.GetComponent<Animator>();
    }

    public void Bind(Entity entity)
    {
        EntityRef = entity;
        View.transform.localScale = Vector3.one;
        View.SetActive(true);
        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }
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
        UnityEngine.Object.Destroy(View);
    }
}
