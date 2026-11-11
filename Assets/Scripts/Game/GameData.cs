using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class GameData
{
    public static int Score { get; set; } = 0;
    public static short PlayerHorizontalInputDir { get; set; }
    public static short PlayerVerticalInputDir { get; set; }

    private static Vector3 _playerPosition;
    public static Vector3 PlayerPosition {
        get { return _playerPosition; }
        set 
        { 
            _playerPosition = value;
        } 
    }
    public static Vector3 PlayerFacingDirection { get; set; } = GameSetting.DefaultDirection;

    private static Player _player;
    public static Player Player 
    { 
        get 
        { 
            return _player; 
        } 
        set 
        {
            if (_player == null || value == null) _player = value;
            else Debug.LogError("Player Over Set");
        } 
    }
}
