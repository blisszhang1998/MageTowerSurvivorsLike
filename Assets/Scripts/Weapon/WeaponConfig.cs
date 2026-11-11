using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Weapon", menuName = "Config/WeaponConfig", order = 2)]
public class WeaponConfig : ScriptableObject
{
    [SerializeField]
    private Sprite _sprite;
    public Sprite Sprite
    {
        get { return _sprite; } 
        set { _sprite = value; }
    }

    [SerializeField]
    private WeaponMode _mode;
    public WeaponMode Mode
    {
        get { return _mode; }
        set { _mode = value; }
    }

    [SerializeField]
    private float _projectileSpeed; // 飞行速度
    public float ProjectileSpeed
    {
        get { return _projectileSpeed; }
        set { _projectileSpeed = value; }
    }

    [SerializeField]
    private float _projectileLifetime; // 子弹持续时间
    public float ProjectileLifetime
    {
        get { return _projectileLifetime; }
        set { _projectileLifetime = value; }
    }

    [SerializeField]
    private float _projectileCount; // 单发子弹数量
    public float ProjectileCount
    {
        get { return _projectileCount; }
        set { _projectileCount = value; }
    }

    [SerializeField]
    private float _effectRadius; // 作用范围
    public float EffectRadius
    {
        get { return _effectRadius; }
        set { _effectRadius = value; }
    }

    [SerializeField]
    private float _damageMultiplier; // 伤害倍率
    public float DamageMultiplier
    {
        get { return _damageMultiplier; }
        set { _damageMultiplier = value; }
    }

    [SerializeField]
    private float _cooldown;    // 冷却时间
    public float Cooldown
    {
        get { return _cooldown; }
        set { _cooldown = value; }
    }

    [SerializeField]
    private int _pierceCount;    // 穿透次数
    public int PierceCount
    {
        get { return _pierceCount; }
        set { _pierceCount = value; }
    }

    [SerializeField]
    private float _hitInterval;    // 命中间隔(小于等于0时表示子弹只会对同一个敌人造成最多一次伤害)
    public float HitInterval
    {
        get { return _hitInterval; }
        set { _hitInterval = value; }
    }

    [SerializeField]
    private Color _color = Color.white;
    public Color Color
    {
        get { return _color; }
        set { _color = value; }
    }

    [SerializeField]
    private SoundEffectData _shotSound = SoundEffectData.CreateDefault();   // 发射音效
    public SoundEffectData ShotSound
    {
        get { return _shotSound; }
        set { _shotSound = value; }
    }

    [SerializeField]
    private SoundEffectData _hitSound = SoundEffectData.CreateDefault();    // 命中音效
    public SoundEffectData HitSound
    {
        get { return _hitSound; }
        set { _hitSound = value; }
    }

    [SerializeField]
    private SoundEffectData _firstHitSound = SoundEffectData.CreateDefault();    // 子弹首次命中音效
    public SoundEffectData FirstHitSound
    {
        get { return _firstHitSound; }
        set { _firstHitSound = value; }
    }
}

public enum WeaponMode
{
    SingleShot, // 单发子弹
    Shotgun, // 霰弹
    LightningStrike, // 落雷
    Radiation, // 辐射
    MagicBall, // 魔法球
    Sweep, // 横扫 
}