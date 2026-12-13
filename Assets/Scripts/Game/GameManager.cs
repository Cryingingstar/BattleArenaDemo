using BattleArena.ECS;
using System.Collections;
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

public enum GameState
{
    Menu,
    Playing,
    Paused,
    Backpack,
    Victory,
    Defeat
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public static bool InputEnabled => Instance == null || Instance.State == GameState.Playing;

    [SerializeField] private float victoryDuration = 300f;
    [SerializeField] private PlayerController player;
    [SerializeField] private EnemyViewPool enemyViews;
    [SerializeField] private ProjectileViewPool projectileViews;
    [SerializeField] private DropViewPool dropViews;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private BackpackUI backpack;

    public GameState State { get; private set; } = GameState.Menu;
    public float RemainingTime { get; private set; }
    public float VictoryDuration => victoryDuration;
    public int Kills => entityManager.Exists(statsEntity) ? entityManager.GetComponentData<RunStats>(statsEntity).Kills : 0;
    public bool StressMode => stressMode;
    public int StressTarget => stressTarget;

    private EntityManager entityManager;
    private Entity statsEntity;
    private bool stressMode;
    private int stressTarget;

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 0f;
        RemainingTime = victoryDuration;

        entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
        EntityQuery statsQuery = entityManager.CreateEntityQuery(typeof(RunStats));
        statsEntity = statsQuery.IsEmptyIgnoreFilter ? entityManager.CreateEntity(typeof(RunStats)) : statsQuery.GetSingletonEntity();

        SetStressConfig(false, 0);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (State == GameState.Playing && Input.GetKeyDown(KeyCode.B))
        {
            OpenBackpack();
            return;
        }
        if (State == GameState.Backpack && Input.GetKeyDown(KeyCode.B))
        {
            CloseBackpack();
            return;
        }

        if (State == GameState.Playing)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Pause();
                return;
            }

            if (!stressMode)
            {
                if (player != null && !player.IsAlive)
                {
                    Defeat();
                    return;
                }

                RemainingTime -= Time.deltaTime;
                if (RemainingTime <= 0f)
                {
                    RemainingTime = 0f;
                    Victory();
                }
            }
        }
        else if (State == GameState.Paused && Input.GetKeyDown(KeyCode.Escape))
        {
            Resume();
        }
    }

    public void OpenBackpack()
    {
        if (State != GameState.Playing) return;
        State = GameState.Backpack;
        Time.timeScale = 0f;
        backpack.SetOpen(true);
    }

    public void CloseBackpack()
    {
        if (State != GameState.Backpack) return;
        State = GameState.Playing;
        Time.timeScale = 1f;
        backpack.SetOpen(false);
    }

    public void Pause()
    {
        if (State != GameState.Playing) return;
        State = GameState.Paused;
        Time.timeScale = 0f;
    }

    public void Resume()
    {
        if (State != GameState.Paused) return;
        State = GameState.Playing;
        Time.timeScale = 1f;
    }

    public void Victory()
    {
        if (State != GameState.Playing) return;
        State = GameState.Victory;
        Time.timeScale = 0f;
    }

    public void Defeat()
    {
        if (State != GameState.Playing) return;
        State = GameState.Defeat;
        Time.timeScale = 0f;
    }

    public void StartGame()
    {
        stressMode = false;
        stressTarget = 0;
        SetStressConfig(false, 0);
        if (player != null) player.ForceInvulnerable = false;
        BeginRun();
    }

    public void Restart()
    {
        if (stressMode)
        {
            StartStressRun(stressTarget);
            return;
        }
        BeginRun();
    }

    public void ReturnToMenu()
    {
        stressMode = false;
        stressTarget = 0;
        SetStressConfig(false, 0);
        if (player != null) player.ForceInvulnerable = false;
        ResetRun();
        State = GameState.Menu;
        Time.timeScale = 0f;
    }

    public void StartStressRun(int target)
    {
        stressMode = true;
        stressTarget = target;
        BeginRun();
        SetStressConfig(true, target);
        if (player != null) player.ForceInvulnerable = true;
    }

    private void SetStressConfig(bool enabled, int target)
    {
        EntityQuery query = entityManager.CreateEntityQuery(typeof(StressConfig));
        Entity entity = query.IsEmptyIgnoreFilter ? entityManager.CreateEntity(typeof(StressConfig)) : query.GetSingletonEntity();
        entityManager.SetComponentData(entity, new StressConfig { Enabled = enabled, Target = target, BatchSize = 10 });
    }

    private void BeginRun()
    {
        ResetRun();
        State = GameState.Playing;
        Time.timeScale = 1f;
    }

    private void ResetRun()
    {
        if (enemyViews != null) enemyViews.ReleaseAll();
        if (projectileViews != null) projectileViews.ReleaseAll();
        if (dropViews != null) dropViews.ReleaseAll();

        DestroyAll<EnemyTag>();
        DestroyAll<Projectile>();
        DestroyAll<DropItem>();

        ResetSpawnState();
        if (entityManager.Exists(statsEntity)) entityManager.SetComponentData(statsEntity, new RunStats());
        if (player != null) player.ResetForNewRun();
        RemainingTime = victoryDuration;
        if (cameraFollow != null) cameraFollow.SnapToTarget();
        if (backpack != null) backpack.SetOpen(false);
    }

    private void DestroyAll<T>() where T : struct, IComponentData
    {
        EntityQuery query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
        entityManager.DestroyEntity(query);
    }

    private void ResetSpawnState()
    {
        EntityQuery configQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SpawnConfig>());
        EntityQuery stateQuery = entityManager.CreateEntityQuery(typeof(SpawnState));
        if (configQuery.IsEmptyIgnoreFilter || stateQuery.IsEmptyIgnoreFilter) return;

        SpawnConfig config = configQuery.GetSingleton<SpawnConfig>();
        entityManager.SetComponentData(stateQuery.GetSingletonEntity(), new SpawnState { Timer = config.FirstDelay, Spawned = false, NextKind = 0, Seed = 12345 });
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
