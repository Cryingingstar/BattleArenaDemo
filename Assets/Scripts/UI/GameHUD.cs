using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class GameHUD : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerController player;
    [SerializeField] private Text healthText;
    [SerializeField] private Text killsText;
    [SerializeField] private Text timeText;
    [SerializeField] private Image rollFill;

    private void Update()
    {
        healthText.text = $"生命 {Mathf.CeilToInt(player.Health)} / {Mathf.CeilToInt(player.MaxHealth)}";
        killsText.text = $"击败 {gameManager.Kills}";

        if (gameManager.StressMode)
        {
            timeText.text = $"压力 {gameManager.StressTarget}";
        }
        else
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt(gameManager.RemainingTime));
            timeText.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        rollFill.fillAmount = player.RollCooldown > 0f ? Mathf.Clamp01(player.RollCooldownRemaining / player.RollCooldown) : 0f;
    }
}
