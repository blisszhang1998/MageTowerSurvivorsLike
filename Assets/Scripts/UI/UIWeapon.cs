using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UIWeapon : CButton
{
    [SerializeField]
    private Image _weaponImage;
    [SerializeField]
    private Image _cooldownImage;
    [SerializeField]
    private Image _pauseImage;

    private Weapon _weapon;

    public void Bind(Weapon weapon)
    {
        _weapon = weapon;
        _weaponImage.sprite = _weapon.Config.Sprite;
        _pauseImage.gameObject.SetActive(!_weapon.IsActive);
    }

    protected override void OnClick()
    {
        if(_weapon != null)
        {
            _weapon.SetActive(!_weapon.IsActive);
            _pauseImage.gameObject.SetActive(!_weapon.IsActive);
        }
    }

    private void Update()
    {
        if (_weapon == null) return;
        _cooldownImage.fillAmount = 1 - _weapon.Cooldown;
    }
}
