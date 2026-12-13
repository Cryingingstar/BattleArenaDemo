using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class GameUI : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private GameObject hud;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private Text resultText;

    private GameState lastState;

    private void Start()
    {
        lastState = gameManager.State;
        Apply(lastState);
    }

    private void Update()
    {
        if (gameManager.State == lastState) return;
        lastState = gameManager.State;
        Apply(lastState);
    }

    private void Apply(GameState state)
    {
        menuPanel.SetActive(state == GameState.Menu);
        hud.SetActive(state != GameState.Menu);
        pausePanel.SetActive(state == GameState.Paused);
        resultPanel.SetActive(state == GameState.Victory || state == GameState.Defeat);
        resultText.text = state == GameState.Victory ? "胜利" : "失败";
    }
}
