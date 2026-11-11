using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class GameSetting
{
    #region 动态数据

    public static GameMode Mode { get; set; } = GameMode.Mono;
    public static bool IsPause { get; set; } = false;
    public static int MaxEnemyCount { get; set; } = 300;
    public static readonly int[] MaxEnemyCountRange = { 10, 2000, 10000 };
    public static readonly int MaxEnemySettingStep = 10;
    public static float EnemyRingPadding = 5f;

    public static int EnemyGenerateCountPerWave { 
        get 
        {
            float genCount = MaxEnemyCount * 0.1f;
            genCount = Mathf.Clamp(genCount, 5, 100);
            return Mathf.RoundToInt(genCount);
        } 
    }
    public static float EnemyGenerateInterval { get; set; }  = 0.5f;
    public static float CameraSize { get; set; }  = 7f;
    public static readonly float[] CameraSizeRange = { 3f, 15f };
    public static readonly float CameraSizeSettingStep = 0.5f;

    public static float ViewLength
    {
        get
        {
            if(Screen.width >= Screen.height)
            {
                return CameraSize * 2 * Screen.width / Screen.height;
            }
            return CameraSize * 2f;
        }
    }

    public static bool IsShowDamageNumber { get; set; } = true;

    public static float SoundEffectVolume { get; set; } = 0.8f;
    #endregion

    #region 静态数据
    public static readonly Vector3 DefaultDirection = Vector3.down;

    #endregion
}

public enum GameMode
{
    Mono = 0,
    DOT = 1,
}