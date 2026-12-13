using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class GameConfigProvider
{
    private const string ResourcePath = "Config/GameConfig";
    private static GameConfig config;

    public static GameConfig Config
    {
        get
        {
            if (config == null) config = Resources.Load<GameConfig>(ResourcePath);
            return config;
        }
    }
}
