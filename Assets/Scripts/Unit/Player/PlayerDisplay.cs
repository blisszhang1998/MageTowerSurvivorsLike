using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PlayerDisplay : UnitDisplay
{
    private int _rate = 0;

    protected override void Init()
    {
        _time = 0;
        _frame = 0;
        _rate = GetRate((int)GameSetting.DefaultDirection.x, (int)GameSetting.DefaultDirection.y, 0);
    }

    public override void OnDraw(float deltaTime)
    {
        if (_image == null) return;
        if (Unit.Config == null) return;
        if (Unit.Config.Sprites == null) return;
        if (Unit.Config.Sprites.Length <= 0) return;

        _time += deltaTime;
        int curRate = GetRate(GameData.PlayerHorizontalInputDir, GameData.PlayerVerticalInputDir, _rate);

        if (_rate != curRate || _time >= UpdateInterval)
        {
            _time = 0;
            _frame++;

            int length = Unit.Config.Sprites.Length / 4;
            if (_frame >= length)
            {
                _frame = 0;
            }
            if(GameData.PlayerHorizontalInputDir == 0 && GameData.PlayerVerticalInputDir == 0)
            {
                _frame = 0;
            }
            _image.sprite = Unit.Config.Sprites[_frame + length * curRate];
        }
        _rate = curRate;
    }

    protected override void Deliver(Unit data)
    {
    }

    private int GetRate(int horizontal, int vertical, int defaultRate)
    {
        int rate = defaultRate;
        if (horizontal == -1) rate = 1;
        else if (horizontal == 1) rate = 2;
        else if (vertical == 1) rate = 3;
        else if (vertical == -1) rate = 0;
        return rate;

    }
}
