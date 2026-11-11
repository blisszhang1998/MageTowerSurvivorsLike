using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player : Unit
{
    private Weapon[] weapons;
    public Weapon[] Weapons { get { return weapons; } }
    public void Init()
    {
        Init(Config, null);
    }

    protected override void InitWeapon()
    {
        var ownWeapons = gameObject.GetComponents<Weapon>();
        foreach (var weapon in ownWeapons)
        {
            weapon.SetActive(false);
        }

        weapons = new Weapon[Config.Weapons.Length];

        for (int i = 0; i < Config.Weapons.Length; i++)
        {
            Weapon weapon = null;
            if (ownWeapons != null && ownWeapons.Length > i)
            {
                weapon = ownWeapons[i];
            }

            var config = Config.Weapons[i];
            if (weapon == null)
            {
                weapon = gameObject.AddComponent<Weapon>();
            }
            weapon.Init(config, this);
            weapons[i] = weapon;
        }
    }

    public void UnInit()
    {
        foreach (var weapon in weapons)
        {
            weapon.UnInit();
        }
    }
}
