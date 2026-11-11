using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UISetting : MonoBehaviour
{
    [SerializeField]
    private CButton _closeBtn;
    [SerializeField]
    private Slider _cameraSlider;
    [SerializeField]
    private Text _cameraSliderNum;
    [SerializeField]
    private Slider _enemyCountSlider;
    [SerializeField]
    private Text _enemyCountSliderNum;
    [SerializeField]
    private Slider _soundEffectsSlider;
    [SerializeField]
    private Text _soundEffectsSliderNum;
    [SerializeField]
    private Toggle _damageShowToggle;
    [SerializeField]
    private Text _damageShowToggleText;
    public void Init()
    {
        _closeBtn.Bind(CloseView);

        _cameraSlider.onValueChanged.RemoveAllListeners();
        _enemyCountSlider.onValueChanged.RemoveAllListeners();
        _soundEffectsSlider.onValueChanged.RemoveAllListeners();
        _cameraSlider.onValueChanged.AddListener(OnCameraSliderChanged);
        _enemyCountSlider.onValueChanged.AddListener(OnEnemyCountChanged);
        _soundEffectsSlider.onValueChanged.AddListener(OnSoundEffectsChanged);
        _damageShowToggle.onValueChanged.RemoveAllListeners();
        _damageShowToggle.onValueChanged.AddListener(OnShowDamageNumberChanged);

        GameSetting.CameraSize = Camera.main.orthographicSize;
        _cameraSlider.SetValueWithoutNotify((GameSetting.CameraSize - GameSetting.CameraSizeRange[0])/ (float)(GameSetting.CameraSizeRange[1] - GameSetting.CameraSizeRange[0]));
        _cameraSliderNum.text = GameSetting.CameraSize.ToString("0.0");

        _enemyCountSliderNum.text = GameSetting.MaxEnemyCount.ToString("0");
        int rangeIndex = (int)GameSetting.Mode + 1;
        _enemyCountSlider.SetValueWithoutNotify((GameSetting.MaxEnemyCount - GameSetting.MaxEnemyCountRange[0]) / (float)(GameSetting.MaxEnemyCountRange[rangeIndex] - GameSetting.MaxEnemyCountRange[0]));

        _soundEffectsSlider.SetValueWithoutNotify(GameSetting.SoundEffectVolume);
        UpdateSoundEffectsText(GameSetting.SoundEffectVolume);

        _damageShowToggle.isOn = GameSetting.IsShowDamageNumber;
        _damageShowToggleText.text = GameSetting.IsShowDamageNumber ? "开启中" : "关闭中";
    }

    private void CloseView()
    {
        gameObject.SetActive(false);
    }
    private void OnCameraSliderChanged(float value) {
        float curValue = GameSetting.CameraSizeRange[0] + (GameSetting.CameraSizeRange[1] - GameSetting.CameraSizeRange[0]) * value;
        curValue = GameSetting.CameraSizeSettingStep * Mathf.RoundToInt(curValue / GameSetting.CameraSizeSettingStep);
        GameSetting.CameraSize = curValue;
        _cameraSliderNum.text = curValue.ToString("0.0");
        Camera.main.orthographicSize = curValue;
    }

    private void OnEnemyCountChanged(float value)
    {
        int rangeIndex = (int)GameSetting.Mode + 1;
        float curValue = GameSetting.MaxEnemyCountRange[0] + (GameSetting.MaxEnemyCountRange[rangeIndex] - GameSetting.MaxEnemyCountRange[0]) * value;
        curValue = GameSetting.MaxEnemySettingStep * Mathf.RoundToInt(curValue / GameSetting.MaxEnemySettingStep);
        int roundValue = Mathf.RoundToInt(curValue);
        GameSetting.MaxEnemyCount = roundValue;
        _enemyCountSliderNum.text = roundValue.ToString("0");
    }

    private void OnSoundEffectsChanged(float value)
    {
        GameSetting.SoundEffectVolume = value;
        UpdateSoundEffectsText(value);
    }

    private void UpdateSoundEffectsText(float value)
    {
        _soundEffectsSliderNum.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private void OnShowDamageNumberChanged(bool value)
    {
        GameSetting.IsShowDamageNumber = value;
        _damageShowToggleText.text = GameSetting.IsShowDamageNumber ? "开启中" : "关闭中";
    }
}
