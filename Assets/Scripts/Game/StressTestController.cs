using BattleArena.ECS;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

public class StressTestController : MonoBehaviour
{
    private enum Phase
    {
        Spawning,
        Warmup,
        Sampling,
        Done
    }

    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private GameObject tierPanel;
    [SerializeField] private GameObject stressOverlay;
    [SerializeField] private Text tierText;
    [SerializeField] private Text activeText;
    [SerializeField] private Text phaseText;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private Text resultText;

    private EntityQuery activeQuery;
    private Phase phase;
    private float phaseTimer;
    private int frameCount;
    private float sampleTime;
    private float bucketTime;
    private int bucketFrames;
    private float minSecondFps = float.MaxValue;
    private float maxFrameTime;
    private float averageFps;
    private float minimumFps;

    private void Start()
    {
        activeQuery = World.DefaultGameObjectInjectionWorld.EntityManager.CreateEntityQuery(
            ComponentType.ReadOnly<EnemyTag>(), ComponentType.Exclude<EnemyDead>());
        stressOverlay.SetActive(false);
        resultPanel.SetActive(false);
    }

    private void Update()
    {
        bool visible = gameManager.StressMode && gameManager.State != GameState.Menu && phase != Phase.Done;
        if (stressOverlay.activeSelf != visible) stressOverlay.SetActive(visible);
        if (!gameManager.StressMode || gameManager.State != GameState.Playing) return;

        int active = activeQuery.CalculateEntityCount();
        activeText.text = $"活跃 {active}";

        switch (phase)
        {
            case Phase.Spawning:
                phaseText.text = $"生成中… {active} / {gameManager.StressTarget}";
                if (active >= gameManager.StressTarget)
                {
                    phase = Phase.Warmup;
                    phaseTimer = 0f;
                }
                break;

            case Phase.Warmup:
                phaseTimer += Time.unscaledDeltaTime;
                phaseText.text = $"预热 {phaseTimer:0.0} / 10.0 秒";
                if (phaseTimer >= 10f)
                {
                    phase = Phase.Sampling;
                    phaseTimer = 0f;
                    sampleTime = 0f;
                    frameCount = 0;
                    bucketTime = 0f;
                    bucketFrames = 0;
                    minSecondFps = float.MaxValue;
                    maxFrameTime = 0f;
                }
                break;

            case Phase.Sampling:
                float deltaTime = Time.unscaledDeltaTime;
                sampleTime += deltaTime;
                frameCount++;
                bucketTime += deltaTime;
                bucketFrames++;
                maxFrameTime = Mathf.Max(maxFrameTime, deltaTime);
                if (bucketTime >= 1f)
                {
                    float bucketFps = bucketFrames / bucketTime;
                    if (bucketFps < minSecondFps) minSecondFps = bucketFps;
                    bucketTime = 0f;
                    bucketFrames = 0;
                }
                phaseText.text = $"采样 {sampleTime:0.0} / 60.0 秒";
                if (sampleTime >= 60f) FinishSampling();
                break;
        }
    }

    public void ShowTiers()
    {
        menuPanel.SetActive(false);
        tierPanel.SetActive(true);
    }

    public void HideTiers()
    {
        tierPanel.SetActive(false);
        menuPanel.SetActive(true);
    }

    public void Start100()
    {
        StartTier(100);
    }

    public void Start500()
    {
        StartTier(500);
    }

    public void Start1000()
    {
        StartTier(1000);
    }

    public void StopTest()
    {
        tierPanel.SetActive(false);
        resultPanel.SetActive(false);
        gameManager.ReturnToMenu();
        menuPanel.SetActive(true);
    }

    private void StartTier(int target)
    {
        tierPanel.SetActive(false);
        resultPanel.SetActive(false);
        gameManager.StartStressRun(target);

        phase = Phase.Spawning;
        phaseTimer = 0f;
        sampleTime = 0f;
        frameCount = 0;
        bucketTime = 0f;
        bucketFrames = 0;
        minSecondFps = float.MaxValue;
        maxFrameTime = 0f;
        averageFps = 0f;
        minimumFps = 0f;
    }

    private void FinishSampling()
    {
        if (bucketTime > 0.05f)
        {
            float bucketFps = bucketFrames / bucketTime;
            if (bucketFps < minSecondFps) minSecondFps = bucketFps;
        }

        averageFps = sampleTime > 0f ? frameCount / sampleTime : 0f;
        minimumFps = minSecondFps == float.MaxValue ? averageFps : minSecondFps;
        phase = Phase.Done;

        string report = BuildReport();
        resultText.text = report;
        resultPanel.SetActive(true);
        stressOverlay.SetActive(false);

        try
        {
            string path = Path.Combine(Application.persistentDataPath, $"stress_{gameManager.StressTarget}_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(path, report);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"压力测试结果写入失败：{exception.Message}");
        }
    }

    private string BuildReport()
    {
        return $"压力测试 {gameManager.StressTarget}\n" +
               $"平均 FPS：{averageFps:0.0}\n" +
               $"最低 FPS（1 秒窗口）：{minimumFps:0.0}\n" +
               $"最慢帧：{maxFrameTime * 1000f:0.0} ms\n" +
               $"采样：60 秒（预热 10 秒）\n\n" +
               $"操作系统：{SystemInfo.operatingSystem}\n" +
               $"CPU：{SystemInfo.processorType}（{SystemInfo.processorCount} 核）\n" +
               $"GPU：{SystemInfo.graphicsDeviceName}\n" +
               $"内存：{SystemInfo.systemMemorySize} MB\n" +
               $"分辨率：{Screen.currentResolution.width}×{Screen.currentResolution.height}\n" +
               $"Unity：{Application.unityVersion}\n" +
               $"运行环境：{(Application.isEditor ? "Editor" : "Standalone")}\n" +
               $"Quality：{QualitySettings.names[QualitySettings.GetQualityLevel()]}\n" +
               $"VSync：{QualitySettings.vSyncCount}，目标帧率：{Application.targetFrameRate}";
    }
}
