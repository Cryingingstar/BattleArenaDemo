using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PickupFeedback : MonoBehaviour
{
    [SerializeField] private Text message;
    [SerializeField] private float duration = 1.5f;

    private float timer;

    private void Awake()
    {
        message.text = string.Empty;
    }

    private void Update()
    {
        if (timer <= 0f) return;

        timer -= Time.deltaTime;
        if (timer <= 0f) message.text = string.Empty;
    }

    public void Show(string text)
    {
        message.text = text;
        timer = duration;
    }
}
