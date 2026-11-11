using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Bullet : MonoBehaviour
{
    [SerializeField]
    private Image _image;

    private bool _isDestory;
    public bool IsDestory {
        private set
        {
            if(value == true && value != _isDestory)
            {
                OnDestory0();
            }
            _isDestory = value;
        }
        get 
        {
            return _isDestory;
        }
    }

    private Weapon _weapon;
    private Vector3 _spawnPositionOffset;
    private Vector3 _moveDirection;
    private Vector3 _centerPosition;
    private int _baseAttack;
    private float _age;
    private float _delay;
    private float _lifeTime;
    private float _extraLifeTime;
    private bool _checkHit;
    private float _initAngle;
    private bool _firstHit;
    private Dictionary<int, float> _hitRecords = new();
    private List<EnemyCellData> _tempEnemyList = new();

    public void Init(Weapon weapon, Vector3 faceDiretion, int baseAttack, float delay, float extraLifeTime = 0)
    {
        _weapon = weapon;
        _age = 0;
        _baseAttack = baseAttack;
        _hitRecords.Clear();
        _image.sprite = weapon.Config.Sprite;
        _image.rectTransform.localScale = Vector3.one * weapon.Config.EffectRadius * 2f;
        _image.color = weapon.Config.Color;
        _delay = delay;
        _lifeTime = weapon.Config.ProjectileLifetime;
        // 大于0表示持续时间有限。
        if (_lifeTime > 0) _lifeTime += _delay;
        _extraLifeTime = extraLifeTime;
        IsDestory = false;
        _firstHit = false;
        Spawn(faceDiretion);
    }

    public void OnUpdate(float fixedDeltaTime)
    {
        if (IsDestory) return;

        Move(fixedDeltaTime);
        HitCheck(fixedDeltaTime);
        LifeCheck(fixedDeltaTime);
    }

    private void Spawn(Vector3 faceDiretion)
    {
        var center = _weapon.transform.position;
        var spawnPositionOffset = Vector3.zero;
        float angle = 0f;
        Vector3 moveDirection = faceDiretion;
        bool checkHit = true;

        switch (_weapon.Config.Mode)
        {
            case WeaponMode.SingleShot:
            case WeaponMode.Shotgun:
                angle = (float)(Math.Atan2(moveDirection.y, moveDirection.x) * 180.0 / Math.PI);
                break;
            case WeaponMode.LightningStrike:
                angle = -90f;
                checkHit = false;
                spawnPositionOffset.y += _weapon.Config.ProjectileSpeed * _weapon.Config.ProjectileLifetime;
                var randomOffset = UnityEngine.Random.insideUnitCircle * _weapon.Config.EffectRadius * 2f;
                spawnPositionOffset.x += randomOffset.x;
                spawnPositionOffset.y += randomOffset.y;
                break;
            case WeaponMode.Radiation:
            case WeaponMode.MagicBall:
                angle = 45f;
                break;
            case WeaponMode.Sweep:
                angle = (float)(Math.Atan2(moveDirection.y, moveDirection.x) * 180.0 / Math.PI);
                break;
        }

        _moveDirection = moveDirection;
        _spawnPositionOffset = spawnPositionOffset;
        _centerPosition = spawnPositionOffset + center;
        transform.position = _centerPosition;
        _checkHit = checkHit;
        _initAngle = angle;

        _image.transform.eulerAngles = new Vector3(0, 0, angle - 45);
        gameObject.SetActive(true);
    }

    private void Move(float fixedDeltaTime)
    {
        if (IsDestory) return;
        Vector3 curPosition;
        if (_age < _delay)
        {
            curPosition = _weapon.transform.position + _spawnPositionOffset;
        }
        else
        {
            curPosition = transform.position;
            switch (_weapon.Config.Mode)
            {
                case WeaponMode.SingleShot:
                case WeaponMode.Shotgun:
                    curPosition += _moveDirection * _weapon.Config.ProjectileSpeed * fixedDeltaTime;
                    break;
                case WeaponMode.MagicBall:
                    {
                        curPosition += _moveDirection * _weapon.Config.ProjectileSpeed * fixedDeltaTime;
                        var angle = -360 * Mathf.Clamp01((_age - _delay) / (_lifeTime - _delay)) + _initAngle;
                        _image.transform.eulerAngles = new Vector3(0, 0, angle - 45);
                    }
                    break;
                case WeaponMode.LightningStrike:
                    if (_age < _lifeTime)
                    {
                        curPosition += _moveDirection * _weapon.Config.ProjectileSpeed * fixedDeltaTime;
                    }
                    else
                    {
                        // 大于生命周期以后，子弹不再移动, 同时开启攻击判定
                        _checkHit = true;
                    }
                    break;
                case WeaponMode.Radiation:
                    curPosition = _weapon.transform.position;
                    break;
                case WeaponMode.Sweep:
                    {
                        var angle = 360 * Mathf.Clamp01((_age - _delay) / (_lifeTime - _delay)) + _initAngle;
                        float rad = angle * Mathf.Deg2Rad;
                        Vector3 offset = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * _weapon.Config.EffectRadius;
                        curPosition = _weapon.transform.position + offset;
                        _image.transform.eulerAngles = new Vector3(0, 0, angle - 45);
                    }
                    break;
            }
        }
        transform.position = curPosition;
        _centerPosition = curPosition;
    }

    private void HitCheck(float fixedDeltaTime)
    {
        if (IsDestory) return;
        if (_age < _delay) return;
        if (!_checkHit) return;

        EnemySpaceManager.GetCellSetByRidus(ref _tempEnemyList, _centerPosition, _weapon.Config.EffectRadius);
        float curTime = Time.realtimeSinceStartup;
        bool hitAny = false;
        foreach (var enemyData in _tempEnemyList)
        {
            Vector3 enemyPosition = enemyData.position;
            if ((enemyPosition - _centerPosition).sqrMagnitude <= _weapon.Config.EffectRadius * _weapon.Config.EffectRadius)
            {
                // 子弹判定条件：子弹未击中过该名敌人，或子弹上一次击中该敌人的时间超过了间隔
                if (!_hitRecords.ContainsKey(enemyData.id) || (_weapon.Config.HitInterval > 0 && curTime - _hitRecords[enemyData.id] >= _weapon.Config.HitInterval))
                {
                    var hitUnit = enemyData.unit;
                    if(hitUnit != null)
                    {
                        _hitRecords[enemyData.id] = curTime;
                        var damage = Mathf.RoundToInt(_baseAttack * _weapon.Config.DamageMultiplier);
                        hitUnit.OnHit(damage);
                        FloatNumberManager.AddFloatNumber(enemyPosition, damage);
                        hitAny = true;
                    }
                }
            }
            if(_weapon.Config.PierceCount >= 0 && _hitRecords.Count >= _weapon.Config.PierceCount + 1)
            {
                break;
            }
        }
        // 一次 HitCheck 可能命中上万个敌人，但一帧只需要一声。
        if (hitAny)
        {
            if (!_firstHit)
            {
                SoundEffectManager.Play(_weapon.Config.FirstHitSound);
            }
            SoundEffectManager.Play(_weapon.Config.HitSound);
            _firstHit = true;
        }
    }

    private void LifeCheck(float fixedDeltaTime) 
    {
        if (IsDestory) return;

        // 子弹无法再穿透敌人，子弹消失
        if (_weapon.Config.PierceCount >= 0 && _hitRecords.Count >= _weapon.Config.PierceCount + 1)
        {
            IsDestory = true;
            return;
        }

        if (_weapon.Config.ProjectileLifetime < 0)
        {
            return;
        }

        // 子弹生命周期结束，子弹消失
        _age += fixedDeltaTime;
        if (_age >= _lifeTime + _extraLifeTime)
        {
            IsDestory = true;
        }
    }

    public void DestorySelf()
    {
        IsDestory = true;
    }

    private void OnDestory0()
    {
        _image.sprite = null;
        gameObject.SetActive(false);
    }
}
