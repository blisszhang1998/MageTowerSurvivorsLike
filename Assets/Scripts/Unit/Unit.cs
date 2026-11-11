using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class Unit : MonoBehaviour
{
    [SerializeField]
    private UnitConfig _config;
    public UnitConfig Config
    {
        get { return _config; }
        set { _config = value; }
    }

    public int CurHealth { get; set; }
    public int MaxHealth { get;set; }
    public UnitStatus Status { get; private set; } = UnitStatus.Live;

    public bool needPlayHitAnim { get; set; } = false;

    public Material Material { get; private set; }
    public bool IsDead
    {
        get
        {
            return Status == UnitStatus.Dead;
        }
    }

    public int Id
    {
        get
        {
            return this.GetInstanceID();
        }
    }

    public void Init(UnitConfig config, Material material)
    {
        Config = config;
        MaxHealth = CurHealth = config.Health;
        if(CurHealth > 0)
        {
            Status = UnitStatus.Live;
        }
        else
        {
            Status = UnitStatus.Dying;
        }
        Material = material;
        InitWeapon();
    }

    protected virtual void InitWeapon() 
    {
        var ownWeapons = gameObject.GetComponents<Weapon>();
        foreach (var weapon in ownWeapons)
        {
            weapon.SetActive(false);
        }

        for (int i = 0; i < Config.Weapons.Length; i++)
        {
            Weapon weapon = null;
            if(ownWeapons != null && ownWeapons.Length > i)
            {
                weapon = ownWeapons[i];
            }

            var config = Config.Weapons[i];
            if (weapon == null)
            {
                weapon = gameObject.AddComponent<Weapon>();
            }
            weapon.Init(config, this);
        }
    }

    public void OnHit(int damage)
    {
        if (damage <= 0) return;
        if (Status != UnitStatus.Live) return;
        needPlayHitAnim = true;
        
        CurHealth -= damage;
        if (CurHealth <= 0)
        {
            Status = UnitStatus.Dying;
            GameData.Score += Config.Reward.Min;
        }
    }

    public void OnDeadAnimOver()
    {
        Status = UnitStatus.Dead;
    }
}

public enum UnitStatus
{
    Live = 0,
    Dying = 1,
    Dead = 2,
}
