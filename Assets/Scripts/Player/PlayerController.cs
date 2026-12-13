using BattleArena.ECS;
using System.Collections;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private Transform visual;
    [SerializeField] private float visualCenterOffset = 0.2f;
    [SerializeField] private float visualAngleOffset = 0f;
    [SerializeField] private float fireInterval = 0.25f;
    [SerializeField] private float projectileDamage = 10f;
    [SerializeField] private float projectileSpeed = 12f;
    [SerializeField] private float muzzleOffset = 0.5f;
    [SerializeField] private float projectileMaxDistance = 30f;
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float hitInvulnerabilityTime = 0.5f;
    [SerializeField] private float hitFlashTime = 0.15f;
    [SerializeField] private float rollDistance = 3f;
    [SerializeField] private float rollDuration = 0.25f;
    [SerializeField] private float rollCooldown = 1.5f;
    [SerializeField] private float rollInvulnerability = 0.2f;

    private Rigidbody2D body;
    private Vector2 moveInput;
    private Camera cam;
    private Vector2 aimDirection = Vector2.right;
    private Animator animator;
    private string currentState;
    private EntityManager entityManager;
    private float fireTimer;
    private enum AttackPhase
    {
        None,
        Pre,
        Do,
        Finish
    }
    private AttackPhase attackPhase;
    private float phaseTimer;
    private float doClipLength = 1f;
    private float avoidClipLength = 0.83f;
    private float segmentTime = 20f / 60f;
    private float health;
    private bool alive = true;
    private float invulnerabilityTimer;
    private float hitFlashTimer;
    private SpriteRenderer[] renderers;
    private Color[] defaultColors;
    private Entity statusEntity;
    private Entity damageEntity;
    private bool rolling;
    private float rollTimer;
    private float rollCooldownTimer;
    private Vector2 rollDirection;
    private Vector3 spawnPosition;

    public bool IsAlive => alive;
    public float Health => health;
    public float MaxHealth => maxHealth;
    public bool IsRollReady => rollCooldownTimer <= 0f && !rolling;
    public float RollCooldownRemaining => rollCooldownTimer;
    public float RollCooldown => rollCooldown;
    public bool ForceInvulnerable { get; set; }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.sleepMode = RigidbodySleepMode2D.NeverSleep;
        spawnPosition = transform.position;
        cam = Camera.main;
        animator = visual.GetComponent<Animator>();

        health = maxHealth;
        renderers = visual.GetComponentsInChildren<SpriteRenderer>(true);
        defaultColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) defaultColors[i] = renderers[i].color;

        if (visual.GetComponent<AnimationEventReceiver>() == null) visual.gameObject.AddComponent<AnimationEventReceiver>();
    }

    private void Start()
    {
        entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip.name == "neo2_attack_do") doClipLength = clip.length;
            else if (clip.name == "neo2_avoid") avoidClipLength = clip.length;
        }
        segmentTime = 20f / 60f;

        PlayState("neo2_idle");
    }

    private void Update()
    {
        if (!GameManager.InputEnabled)
        {
            moveInput = Vector2.zero;
            body.velocity = Vector2.zero;
            return;
        }

        ReadMoveInput();
        UpdateRoll();
        UpdateAnimation();
        UpdateAim();
        UpdateShooting();
        UpdateCombatState();
    }

    private void FixedUpdate()
    {
        if (!alive || !GameManager.InputEnabled)
        {
            body.velocity = Vector2.zero;
            return;
        }
        body.velocity = rolling ? rollDirection * (rollDistance / rollDuration) : moveInput * moveSpeed;
    }

    private void ReadMoveInput()
    {
        moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
    }

    private void PlayState(string stateName)
    {
        if (currentState == stateName) return;
        currentState = stateName;
        animator.Play(stateName);
    }

    private void UpdateAnimation()
    {
        if (!alive) return;
        if (rolling)
        {
            PlayState("neo2_avoid");
            return;
        }
        if (attackPhase != AttackPhase.None) return;
        PlayState(moveInput != Vector2.zero ? "neo2_run" : "neo2_idle");
    }

    private void UpdateAim()
    {
        if (!alive) return;

        Vector2 direction = aimDirection;
        if (rolling)
        {
            direction = rollDirection;
        }
        else
        {
            Vector3 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
            Vector2 toMouse = (Vector2)(mouseWorld - transform.position);
            if (toMouse.sqrMagnitude > 0.0001f) aimDirection = toMouse.normalized;
            direction = aimDirection;
        }

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + visualAngleOffset;
        Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
        visual.localRotation = rotation;
        visual.localPosition = rotation * new Vector3(-visualCenterOffset, 0f, 0f);
    }

    private void UpdateShooting()
    {
        if (!alive || rolling) return;

        if (fireTimer > 0f) fireTimer -= Time.deltaTime;

        if (Input.GetMouseButtonDown(0) && attackPhase != AttackPhase.Pre)
        {
            attackPhase = AttackPhase.Pre;
            phaseTimer = segmentTime;
            animator.speed = 1f;
            animator.Play("neo2_attack_pre", 0, 0f);
            currentState = "neo2_attack_pre";
        }

        switch (attackPhase)
        {
            case AttackPhase.Pre:
                phaseTimer -= Time.deltaTime;
                if (phaseTimer > 0f) return;

                animator.speed = 0f;
                FireBullet();
                if (Input.GetMouseButton(0))
                {
                    attackPhase = AttackPhase.Do;
                    phaseTimer = segmentTime;
                    animator.speed = 1f;
                    animator.Play("neo2_attack_do", 0, 0f);
                    currentState = "neo2_attack_do";
                }
                else
                {
                    StartFinish();
                }
                return;

            case AttackPhase.Do:
                phaseTimer -= Time.deltaTime;
                if (phaseTimer <= 0f) animator.speed = 0f;

                if (Input.GetMouseButton(0) && fireTimer <= 0f)
                {
                    FireBullet();
                    animator.speed = 1f;
                    animator.Play("neo2_attack_do", 0, 0f);
                    phaseTimer = segmentTime;
                    currentState = "neo2_attack_do";
                }
                else if (Input.GetMouseButtonUp(0))
                {
                    StartFinish();
                }
                return;

            case AttackPhase.Finish:
                phaseTimer -= Time.deltaTime;
                if (phaseTimer <= 0f)
                {
                    attackPhase = AttackPhase.None;
                    animator.speed = 1f;
                }
                return;
        }
    }

    private void UpdateRoll()
    {
        if (rollCooldownTimer > 0f) rollCooldownTimer -= Time.deltaTime;
        if (rolling)
        {
            rollTimer -= Time.deltaTime;
            if (rollTimer <= 0f)
            {
                rolling = false;
                animator.speed = 1f;
            }
        }

        if (!alive || rolling || rollCooldownTimer > 0f) return;
        if (!Input.GetKeyDown(KeyCode.Space)) return;

        rollDirection = moveInput != Vector2.zero ? moveInput.normalized : aimDirection;
        rolling = true;
        rollTimer = rollDuration;
        rollCooldownTimer = rollCooldown;
        invulnerabilityTimer = Mathf.Max(invulnerabilityTimer, rollInvulnerability);
        attackPhase = AttackPhase.None;
        animator.speed = rollDuration > 0f ? avoidClipLength / rollDuration : 1f;
    }

    private void StartFinish()
    {
        attackPhase = AttackPhase.Finish;
        phaseTimer = doClipLength;
        animator.speed = 1f;
        animator.Play("neo2_attack_do", 0, 0f);
        currentState = "neo2_attack_do";
    }

    private void FireBullet()
    {
        fireTimer = fireInterval;
        float2 direction = aimDirection;
        float2 muzzle = (float2)(Vector2)transform.position + direction * muzzleOffset;
        Entity bullet = entityManager.CreateEntity(typeof(Projectile), typeof(LocalTransform));
        entityManager.SetComponentData(bullet, new Projectile
        {
            Kind = ProjectileKind.PlayerBullet,
            Velocity = direction * projectileSpeed,
            Damage = projectileDamage,
            Radius = 0.12f,
            MaxDistance = projectileMaxDistance,
            Travelled = 0f
        });
        entityManager.SetComponentData(bullet, LocalTransform.FromPositionRotation(new float3(muzzle, 0f), quaternion.RotateZ(math.atan2(direction.y, direction.x))));
    }

    private void UpdateCombatState()
    {
        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
        if (!em.Exists(statusEntity)) statusEntity = GetOrCreate<PlayerStatus>(em);
        if (!em.Exists(damageEntity)) damageEntity = GetOrCreate<PlayerDamage>(em);

        PlayerDamage damage = em.GetComponentData<PlayerDamage>(damageEntity);
        if (damage.Amount > 0f)
        {
            em.SetComponentData(damageEntity, new PlayerDamage());
            if (alive && !ForceInvulnerable && invulnerabilityTimer <= 0f)
            {
                health -= damage.Amount;
                hitFlashTimer = hitFlashTime;
                invulnerabilityTimer = hitInvulnerabilityTime;
                if (health <= 0f) Die();
            }
        }

        if (invulnerabilityTimer > 0f) invulnerabilityTimer -= Time.deltaTime;
        if (hitFlashTimer > 0f) hitFlashTimer -= Time.deltaTime;

        bool flashing = hitFlashTimer > 0f;
        for (int i = 0; i < renderers.Length; i++) renderers[i].color = flashing ? Color.Lerp(defaultColors[i], Color.red, 0.6f) : defaultColors[i];

        em.SetComponentData(statusEntity, new PlayerStatus { Invulnerable = ForceInvulnerable || invulnerabilityTimer > 0f, Alive = alive });
    }

    private Entity GetOrCreate<T>(EntityManager em) where T : struct, IComponentData
    {
        EntityQuery query = em.CreateEntityQuery(ComponentType.ReadWrite<T>());
        return query.IsEmptyIgnoreFilter ? em.CreateEntity(typeof(T)) : query.GetSingletonEntity();
    }

    private void Die()
    {
        alive = false;
        health = 0f;
        attackPhase = AttackPhase.None;
        if (animator != null)
        {
            animator.speed = 1f;
            animator.Play("neo2_dead", 0, 0f);
            currentState = "neo2_dead";
        }
    }

    public void ResetForNewRun()
    {
        transform.position = spawnPosition;
        body.velocity = Vector2.zero;
        moveInput = Vector2.zero;
        health = maxHealth;
        alive = true;
        invulnerabilityTimer = 0f;
        hitFlashTimer = 0f;
        rolling = false;
        rollTimer = 0f;
        rollCooldownTimer = 0f;
        attackPhase = AttackPhase.None;
        fireTimer = 0f;

        for (int i = 0; i < renderers.Length; i++) renderers[i].color = defaultColors[i];

        if (animator != null)
        {
            animator.speed = 1f;
            currentState = null;
            PlayState("neo2_idle");
        }

        EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
        if (em.Exists(statusEntity)) em.SetComponentData(statusEntity, new PlayerStatus { Invulnerable = false, Alive = true });
        if (em.Exists(damageEntity)) em.SetComponentData(damageEntity, new PlayerDamage());
    }
}
