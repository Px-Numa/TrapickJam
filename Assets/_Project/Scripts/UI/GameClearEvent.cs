using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class GameClearEvent : MonoBehaviour
{
    private IDisposable _gameplayLockToken;
    private void Start()
    {
        
    }

    private void OnDestroy()
    {
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.lKey.wasPressedThisFrame)
        {
            GameClear();
        }
    }

    private void GameClear()
    {
        Debug.Log("ゲームクリア!!!!!!!!!!!!!!!!!!!!!!!!!!!!!");
        _gameplayLockToken = GameplayLock.Acquire();
        return;
    }
}
