using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameMain : MonoBehaviour
{
    void Start()
    {
        StartNewGame();
    }

    private GameBaseComponent[] _managers;
    private GameUI _gameUI;
    public void StartNewGame()
    {
        var managers = GetComponentsInChildren<GameBaseComponent>();
        foreach (var manager in managers) manager.Init();

        var player = GetComponentInChildren<Player>();
        player.transform.position = Vector3.zero;
        // 重新触发OnEnable函数。
        player.gameObject.SetActive(false);
        player.gameObject.SetActive(true);
        player.Init();

        GameData.Score = 0;
        GameData.Player = player;

        var gameUI = GetComponentInChildren<GameUI>();
        gameUI.Init(StartGame, PauseGame, RestartGame);

        _managers = managers;
        _gameUI = gameUI;
    }

    public void StartGame()
    {
        GameSetting.IsPause = false;
        _gameUI?.UpdateUI();
    }

    public void PauseGame()
    {
        GameSetting.IsPause = true;
        _gameUI?.UpdateUI();
    }

    public void RestartGame()
    {
        StopAllCoroutines();
        StartCoroutine(RestartGameIEnumberator());
    }

    private readonly WaitForSeconds waitForSecond = new WaitForSeconds(1f);
    public IEnumerator RestartGameIEnumberator()
    {
        GameData.Player?.UnInit();
        foreach (var manager in _managers) manager.UnInit();
        GameData.Player = null;
        yield return waitForSecond;
        StartNewGame();
    }
}