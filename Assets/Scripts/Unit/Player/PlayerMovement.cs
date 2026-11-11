using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class PlayerMovement : UnitComponent
{
    public override ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.PlayerMove; } }

    [SerializeField]
    private Camera _mainCamera;

    private short _horizontal;
    private short _vertical;

    private static readonly KeyCode[] UpInput = { KeyCode.W, KeyCode.UpArrow};
    private static readonly KeyCode[] DownInput = { KeyCode.S, KeyCode.DownArrow };
    private static readonly KeyCode[] LeftInput = { KeyCode.A, KeyCode.LeftArrow };
    private static readonly KeyCode[] RightInput = { KeyCode.D, KeyCode.RightArrow };

    protected override void Init()
    {
        _horizontal = 0;
        _vertical = 0;
    }

    public override void OnUpdate(float deltaTime)
    {
        _horizontal = CheckKeyPressed(LeftInput, RightInput);
        _vertical = CheckKeyPressed(DownInput, UpInput);
        GameData.PlayerHorizontalInputDir = _horizontal;
        GameData.PlayerVerticalInputDir = _vertical;
    }

    public override void OnFixedUpdate(float fixedDeltaTime)
    {
        DoMove(fixedDeltaTime);
    }

    private void DoMove(float fixedDeltaTime)
    {
        var origin = transform.position;
        var target = origin;
        float baseSpeed = 1f;
        // 斜向移动时，速度降低。速度=1/1.414
        if (Math.Abs(_horizontal * _vertical) == 1) baseSpeed = 0.7f;

        var moveSpeed = Unit.Config.MoveSpeed * fixedDeltaTime;
        target.x += _horizontal * moveSpeed * baseSpeed;
        target.y += _vertical * moveSpeed * baseSpeed;
        transform.position = target;
        // 摄像机跟随人物移动
        var cameraPosition = _mainCamera.transform.position;
        cameraPosition.x = transform.position.x;
        cameraPosition.y = transform.position.y;
        _mainCamera.transform.position = cameraPosition;
        GameData.PlayerPosition = target;
        if ((target - origin).sqrMagnitude >= 0.001f)
        {
            GameData.PlayerFacingDirection = (target - origin).normalized;
        }
    }


    private static short CheckKeyPressed(KeyCode[] cathode, KeyCode[] anode)
    {
        short result = 0;
        foreach(var key in cathode)
        {
            if (Input.GetKey(key))
            {
                result--;
                break;
            }
        }

        foreach (var key in anode)
        {
            if (Input.GetKey(key))
            {
                result++;
                break;
            }
        }
        result = Math.Clamp(result, (short)-1, (short)1);
        return result;
    }

}
