using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Weapon : MonoBehaviour, IUpdatableComponent
{
    public ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.BulletCheck; } }
    private WeaponConfig _config;
    public WeaponConfig Config
    {
        get { return _config; }
        set { _config = value; }
    }

    [SerializeField]
    private bool _isActive;
    public bool IsActive { get { return _isActive; } }

    private float _time;

    private List<Bullet> bullets = new();
    private Unit _owner;

    public float Cooldown 
    { 
        get 
        { 
            if(Config.Cooldown > 0)
                return Mathf.Clamp01(_time / Config.Cooldown);
            return 0;
        } 
    }

    public void Init(WeaponConfig config, Unit owner)
    {
        _isActive = true;
        _time = 0;
        _config = config;
        _owner = owner;
        foreach (var bullet in bullets)
        {
            bullet.DestorySelf();
            BulletFactory.RecycleBullet(bullet);
        }
        bullets.Clear();
        UpdatableComponentManager.Register(this);
    }

    public void UnInit()
    {
        _isActive = false;
        _time = 0;
        foreach (var bullet in bullets)
        {
            bullet.DestorySelf();
            BulletFactory.RecycleBullet(bullet);
        }
        bullets.Clear();
        UpdatableComponentManager.Unregister(this);
    }

    public void SetActive(bool active)
    {
        _isActive = active;
    }

    public void OnFixedUpdate(float fixedDeltaTime) 
    {
        if (_isActive)
        {
            _time += fixedDeltaTime;
            while (_time >= _config.Cooldown && _config.Cooldown > 0)
            {
                _time -= _config.Cooldown;
                Shot(fixedDeltaTime);
            }
        }
        UpdateBullet(fixedDeltaTime);
    }

    private void UpdateBullet(float fixedDeltaTime)
    {
        foreach(var bullet in bullets)
        {
            bullet.OnUpdate(fixedDeltaTime);
        }

        int keep = 0;
        for (int i = 0; i < bullets.Count; i++)
        {
            var bullet = bullets[i];

            if (bullet.IsDestory)
            {
                BulletFactory.RecycleBullet(bullet);
            }
            else
            {
                bullets[keep++] = bullet;
            }
        }

        if (keep < bullets.Count)
        {
            bullets.RemoveRange(keep, bullets.Count - keep);
        }
    }

    private const float ShotGunDeviationAngle = 10f;
    private const float LightningStrikeExtraLifeTime = 1.5f;

    private void Shot(float fixedDeltaTime)
    {
        switch (Config.Mode)
        {
            case WeaponMode.SingleShot:
            case WeaponMode.MagicBall:
                {
                    int spawnCount = 0;
                    while(spawnCount++ < Config.ProjectileCount)
                    {
                        var bullet = BulletFactory.SpawnBullet();
                        var bulletDir = GameData.PlayerFacingDirection;
                        bullet.Init(this, bulletDir, _owner.Config.Attack, 0.05f * (spawnCount - 1));
                        bullets.Add(bullet);
                    }
                }
                break;
            case WeaponMode.Shotgun:
                {
                    int spawnCount = 0;
                    int deviation = -Mathf.FloorToInt(Config.ProjectileCount / 2);
                    while (spawnCount++ < Config.ProjectileCount)
                    {
                        var bullet = BulletFactory.SpawnBullet();
                        var bulletDir = Quaternion.Euler(0, 0, (deviation + spawnCount - 1) * ShotGunDeviationAngle) * GameData.PlayerFacingDirection; 
                        bullet.Init(this, bulletDir, _owner.Config.Attack, 0f);
                        bullets.Add(bullet);
                    }
                }
                break;
            case WeaponMode.LightningStrike:
                {
                    int spawnCount = 0;
                    while (spawnCount++ < Config.ProjectileCount)
                    {
                        var bullet = BulletFactory.SpawnBullet();
                        var bulletDir = Vector3.down;
                        bullet.Init(this, bulletDir, _owner.Config.Attack, 0.3f * (spawnCount - 1), LightningStrikeExtraLifeTime);
                        bullets.Add(bullet);
                    }
                }
                break;
            case WeaponMode.Radiation:
                {
                    int spawnCount = 0;
                    while (spawnCount++ < Config.ProjectileCount)
                    {
                        var bullet = BulletFactory.SpawnBullet();
                        var bulletDir = Vector3.down;
                        bullet.Init(this, bulletDir, _owner.Config.Attack, 0.3f * (spawnCount - 1));
                        bullets.Add(bullet);
                    }
                }
                break;
            case WeaponMode.Sweep:
                {
                    int spawnCount = 0;
                    while (spawnCount++ < Config.ProjectileCount)
                    {
                        var bullet = BulletFactory.SpawnBullet();
                        var bulletDir = GameData.PlayerFacingDirection;
                        bullet.Init(this, bulletDir, _owner.Config.Attack, 0.3f * (spawnCount - 1));
                        bullets.Add(bullet);
                    }
                }
                break;
        }
        // 一次 Shot() 只发一声。
        SoundEffectManager.Play(Config.ShotSound);
    }
}