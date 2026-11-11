using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class UnitDisplay : UnitComponent
{
    public override ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.Display; } }

    [SerializeField]
    protected Image _image;
    protected int _frame;
    protected float _time;
    protected float _hitAnimPlayTime;
    protected static readonly float UpdateInterval = 0.15f;

    private static readonly float HitAnimDuration = 0.3f;
    private static Color32 OriginColor = new(255, 255, 255, 255);
    private static Color32 HitColor = new(255, 255, 255, 75);

    private CAnimationPlayerHelper _animHelper;

    protected override void Init()
    {
        _time = 0;
        _hitAnimPlayTime = 0;
        _frame = 0;
        _image.color = OriginColor;
        OnDraw(UpdateInterval);
    }

    public override void OnUpdate(float deltaTime)
    {
        OnDraw(deltaTime);
        OnHit();
    }

    public virtual void OnDraw(float deltaTime)
    {
        if (_image == null) return;
        if(_image.sprite == null)
        {
            _image.gameObject.SetActive(false);
        }
        if (Unit.Config == null) return;
        if (Unit.Config.Sprites == null) return;
        if (Unit.Config.Sprites.Length <= 0) return;

        if (Unit.Material != null)
        {
            _image.material = Unit.Material;
        }

        switch (Unit.Status)
        {
            case UnitStatus.Live:
                LiveDraw(deltaTime);
                break;
            case UnitStatus.Dying:
                DyingDraw(deltaTime);
                break;
        }
    }

    private void LiveDraw(float deltaTime)
    {
        _time += deltaTime;
        if (_time >= UpdateInterval)
        {
            _time = 0;
            _frame++;
            if (_frame >= Unit.Config.Sprites.Length)
            {
                _frame = 0;
            }
            _image.sprite = Unit.Config.Sprites[_frame];
            _image.gameObject.SetActive(true);
        }

        if (Unit.needPlayHitAnim)
        {
            _hitAnimPlayTime = 0;
            _image.color = HitColor;
            Unit.needPlayHitAnim = false;
        }

        if (_hitAnimPlayTime >= HitAnimDuration)
        {
            _image.color = OriginColor;
        }
        _hitAnimPlayTime += deltaTime;
    }

    private void DyingDraw(float deltaTime)
    {
        if(_animHelper == null)
        {
            _animHelper = new();
        }
        if (!_animHelper.IsPlaying)
        {
            _animHelper.Play(_image, Unit.Config.DeadAnim);
        }
        else
        {
            _animHelper.Update(deltaTime);
        }

        if (_animHelper.IsOver)
        {
            Unit.OnDeadAnimOver();
        }
    }

    public virtual void OnHit()
    {

    }

    protected override void Deliver(Unit data)
    {
    }
}
