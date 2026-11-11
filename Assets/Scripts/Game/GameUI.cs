using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class GameUI : MonoBehaviour
{
    private readonly Color ActiveColor = new Color32(126, 191, 243, 255);
    private readonly Color InActiveColor = Color.white;

    [SerializeField]
    private UIWeapon[] _weaponsBtns;

    [SerializeField]
    private UISetting _settingPage;

    [SerializeField]
    private UIMonitor _monitorPage;
    

    [SerializeField]
    private CButton _playButton;
    private Image _playButtonBg;

    [SerializeField]
    private CButton _settingButton;

    [SerializeField]
    private CButton _monitorButton;
    [SerializeField]
    private Image _monitorButtonArrow;

    [SerializeField]
    private Text _scoreText;

    private Image PlayButtonBg
    {
        get
        {
            if(_playButtonBg == null)
            {
                _playButtonBg = FindBg(_playButton.transform);
            }
            return _playButtonBg;
        }
    }

    [SerializeField]
    private CButton _pauseButton;
    private Image _pauseButtonBg;
    private Image PauseButtonBg
    {
        get
        {
            if (_pauseButtonBg == null)
            {
                _pauseButtonBg = FindBg(_pauseButton.transform);
            }
            return _pauseButtonBg;
        }
    }

    [SerializeField]
    private CButton _restartButton;

    private Coroutine _runningCoroutine;

    public void Init(Action playGameCallback, Action pauseGameCallback, Action restartGameCallback)
    {
        if (GameData.Player == null) return;
        var weapons = GameData.Player.Weapons;
        if (weapons == null)
        {
            foreach (var uiWeapon in _weaponsBtns)
            {
                uiWeapon.gameObject.SetActive(false);
            }
        }
        else
        {
            for (int i = 0; i < _weaponsBtns.Length; i++)
            {
                if (i >= weapons.Length)
                {
                    _weaponsBtns[i].gameObject.SetActive(false);
                }
                else
                {
                    _weaponsBtns[i].gameObject.SetActive(true);
                    _weaponsBtns[i].Bind(weapons[i]);
                }
            }
        }
        _playButton.Bind(playGameCallback);
        _pauseButton.Bind(pauseGameCallback);
        _restartButton.Bind(restartGameCallback);
        _settingButton.Bind(OpenSetting);
        _monitorButton.Bind(OpenMonitor);

        UpdateUI();

        if (_runningCoroutine != null)
            StopCoroutine(_runningCoroutine);
        _runningCoroutine = StartCoroutine(UpdateScoreCoroutine());

        _settingPage.Init();
    }

    public void UpdateUI()
    {
        if (GameSetting.IsPause)
        {
            PlayButtonBg.color = InActiveColor;
            PauseButtonBg.color = ActiveColor;
            _playButton.Interactable = true;
            _pauseButton.Interactable = false;
        }
        else
        {
            PlayButtonBg.color = ActiveColor;
            PauseButtonBg.color = InActiveColor;
            _playButton.Interactable = false;
            _pauseButton.Interactable = true;
        }
        UpdateScore();
    }

    public void UpdateScore()
    {
        _scoreText.text = "分数: " + GameData.Score;
    }

    private static Image FindBg(Transform parent)
    {
        if (parent == null) return null;
        var bg = parent.Find("Bg");
        if (bg == null) return null;
        return bg.gameObject.GetComponent<Image>();
    }

    private readonly WaitForSeconds scoreUpdateInterval = new WaitForSeconds(0.5f);
    public IEnumerator UpdateScoreCoroutine()
    {
        while (true)
        {
            UpdateScore();
            yield return scoreUpdateInterval;
        }
    }

    private void OpenSetting() 
    {
        _settingPage.gameObject.SetActive(!_settingPage.gameObject.activeSelf);
    }

    private void OpenMonitor()
    {
        if (_monitorPage.IsOpening)
        {
            _monitorPage.CloseView();
            _monitorButtonArrow.transform.eulerAngles = new Vector3(0, 0, -90);
        }
        else
        {
            _monitorPage.OpenView();
            _monitorButtonArrow.transform.eulerAngles = new Vector3(0, 0, 90);
        }
    }
}

