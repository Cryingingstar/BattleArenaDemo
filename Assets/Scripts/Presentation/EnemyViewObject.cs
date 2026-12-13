using BattleArena.ECS;
using GameFramework.ObjectPool;
using Unity.Entities;
using UnityEngine;

public class EnemyViewObject : ObjectBase
{
    public const string ObjectName = "EnemyView";

    private Animator animator;
    private SpriteRenderer[] renderers;
    private Color[] defaultColors;
    private string deathState;
    private bool dead;
    private bool flashing;
    private bool windup;
    private string attackStartState;
    private string attackDoState;
    private string idleState;
    private byte lastState;
    private string moveState;
    private bool hasPosition;
    private Vector3 lastPosition;
    private bool moving;

    public EnemyKind Kind { get; private set; }
    public Entity EntityRef { get; private set; }
    public GameObject View => (GameObject)Target;

    public void Initialize(GameObject view, EnemyKind kind)
    {
        base.Initialize(ObjectName, view);
        Kind = kind;
        animator = view.GetComponent<Animator>();
        renderers = view.GetComponentsInChildren<SpriteRenderer>(true);
        defaultColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) defaultColors[i] = renderers[i].color;

        deathState = kind == EnemyKind.Melee ? "jiangshi_dead" : "outuzhe_dead";
        moveState = kind == EnemyKind.Melee ? "jiangshi_walk" : "outuzhe_walk";

        if (kind == EnemyKind.Melee)
        {
            attackStartState = "jiangshi_attack";
            attackDoState = null;
            idleState = "jiangshi_idle";
        }
        else
        {
            attackStartState = "outuzhe_attack_pre";
            attackDoState = "outuzhe_attack_do";
            idleState = "outuzhe_idle";
        }
    }

    public void Bind(Entity entity)
    {
        EntityRef = entity;
        View.transform.localScale = Vector3.one;
        dead = false;
        flashing = false;
        windup = false;

        View.SetActive(true);
        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }
        RefreshColors();

        hasPosition = false;
        moving = false;
        lastState = 0;
        Play(idleState);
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

    public void SetDead(bool value)
    {
        if (dead == value) return;
        dead = value;
        if (!value) return;

        windup = false;
        flashing = false;
        if (animator != null) animator.Play(deathState, 0, 0f);
    }

    public void SetHitFlash(bool value)
    {
        if (dead || flashing == value) return;
        flashing = value;
    }

    public void SetWindup(bool value)
    {
        if (dead || windup == value) return;
        windup = value;
    }

    public void RefreshColors()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            Color color = defaultColors[i];
            if (flashing) color = Color.Lerp(color, Color.red, 0.6f);
            else if (windup) color = Color.Lerp(color, new Color(1f, 0.55f, 0f), 0.5f);
            renderers[i].color = color;
        }
    }

    public void SetAttackState(byte state)
    {
        if (dead)
        {
            lastState = state;
            return;
        }

        if (state != lastState)
        {
            if (state == 1) Play(attackStartState);
            else if (lastState == 1 && attackDoState != null) Play(attackDoState);
            else if (state == 0) Play(moving ? moveState : idleState);
            else if (state == 2 && moving) Play(moveState);
        }
        lastState = state;
    }

    private void Play(string stateName)
    {
        if (animator == null || string.IsNullOrEmpty(stateName)) return;
        animator.Play(stateName, 0, 0f);
    }

    public void SetTransform(Vector3 position, Quaternion rotation)
    {
        bool isMoving = hasPosition && (position - lastPosition).sqrMagnitude > 0.00001f;
        hasPosition = true;
        lastPosition = position;
        View.transform.SetPositionAndRotation(position, rotation);

        if (isMoving != moving)
        {
            moving = isMoving;
            UpdateLocomotion();
        }
    }

    private void UpdateLocomotion()
    {
        if (dead) return;
        if (lastState == 0) Play(moving ? moveState : idleState);
        else if (lastState == 2 && moving) Play(moveState);
    }
}
