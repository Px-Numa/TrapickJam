using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.Collections;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DG.Tweening;

public class GameClearEvent : MonoBehaviour
{
    [SerializeField] private AudioClip _clearBgm;
    [SerializeField] private UIWindowManager _uiManager;
    [SerializeField] private ResultWindow _resultWindow;
    [SerializeField] private Volume _volume;
    [SerializeField] private UISlideHider _hider;
    [SerializeField] private AudioSource _effect; //ゲームクリア効果音を流すスピーカー
    [SerializeField] private AudioClip _ping; //ピコーン
    [SerializeField] private AudioClip _cheers; //歓声
    [SerializeField] private AudioClip _applause; //拍手
    [SerializeField] private RectTransform _gameClearText;

    DepthOfField dof;
    private IDisposable _gameplayLockToken;
    private void Start()
    {
        _volume.profile.TryGet(out dof);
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
            StartCoroutine(GameClear());
        }
    }

    private IEnumerator GameClear()
    {
        Debug.Log("ゲームクリア演出発動");

        //キャラクターの動きを停止
        _gameplayLockToken = GameplayLock.Acquire();

        //BGMをフェードアウト
        yield return BGMManager.Instance?.FadeOutAsync(1.0f);
        Debug.Log("フェードアウト完了");

        //HUDのUIを隠す
        _hider.HideAllChildren();

        //間を発生
        yield return new WaitForSecondsRealtime(2.0f);
        Debug.Log("無音完了");

        //クリア効果音とBGMを流す
        _gameClearText.DOScale(new Vector3(1, 1, 1), 0.5f)
            .SetEase(Ease.OutBack);
        _effect.PlayOneShot(_ping);
        _effect.PlayOneShot(_cheers);
        _effect.PlayOneShot(_applause);
        yield return new WaitForSecondsRealtime(3.0f);
        _gameClearText.DOScale(new Vector3(0, 0, 0), 0.5f)
            .SetEase(Ease.InOutBack);
        yield return BGMManager.Instance?.FadeInAsync(_clearBgm, 0.0f);

        //間を発生
        yield return new WaitForSecondsRealtime(2.0f);
        Debug.Log("無音完了");

        //3D空間をぼかす
        EnableBlur();

        //リザルト画面を開く
        OpenResultWindow();

        yield return null;
    }

    private void OpenResultWindow()
    {
        if (!_resultWindow.IsOpen)
        {
            _uiManager.OpenWindow(_resultWindow);
        }else
        {
            Debug.LogError("リザルト画面が既に開いています。意図していない挙動が発生している可能性があります。");
        }
    }

    private void EnableBlur()
    {
        dof.active = true;
        dof.gaussianStart.value = 0f;
        dof.gaussianEnd.value = 2.0f;
        dof.gaussianMaxRadius.value = 2.0f;
    }

    private void DisableBlur()
    {
        dof.active = false;
    }
}
