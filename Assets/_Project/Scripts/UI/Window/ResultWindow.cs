using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DG.Tweening;
using TMPro;

/// <summary>
/// リザルト画面を管理するクラス。
/// </summary>
public class ResultWindow : UIWindowBase
{
    [SerializeField] private ConfirmDialogWindow _confirmDialogWindow; //タイトルに戻る確認ダイアログ
    [SerializeField] private CanvasGroup _resultDisplay; //リザルト画面
    [SerializeField] private CanvasGroup _mouseGuide;

    [SerializeField] private Volume _volume;
    [SerializeField] private UISlideHider _hider;
    [SerializeField] private AudioClip _clearBgm;
    [SerializeField] private AudioSource _effect; //ゲームクリア効果音を流すスピーカー
    [SerializeField] private AudioClip _ping; //ピコーン
    [SerializeField] private AudioClip _cheers; //歓声
    [SerializeField] private AudioClip _applause; //拍手
    [SerializeField] private RectTransform _gameClearText;
    [Header("リザルト項目")]
    [SerializeField] private TMP_Text _score;
    [SerializeField] private TMP_Text _maxConbo;
    [SerializeField] private TMP_Text _nDefeatedEnemies;
    [SerializeField] private TMP_Text _clearTime;

    DepthOfField dof;
    private IDisposable _gameplayLockToken;
    private bool _enabled = false; //確認ダイアログが開けるか
    private void Start()
    {
        _volume.profile.TryGet(out dof);
    }

    private void OnDestroy()
    {
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
    }

    /// <summary>
    /// 毎フレーム入力を監視する。
    /// </summary>
    private void Update()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null) return;
        if (!_enabled) return;

        OpenConfirmDialog(mouse);
    }
    public override bool Open()
    {
        if(base.Open())
        {
            StartCoroutine(GameClear());

            return true;
        }
        else return false;
    }

    private void OpenConfirmDialog(Mouse mouse)
    {
        if (!mouse.leftButton.wasPressedThisFrame) return;

        if (!_confirmDialogWindow.IsOpen)
        {
            _uiManager.OpenWindow(_confirmDialogWindow);
        }
    }

    private IEnumerator GameClear()
    {
        //リザルト情報を格納
        GameplayResultSnapshot result = GameplayResultTracker.Instance.CurrentResult;
        _score.text = result.TotalScore.ToString();
        _maxConbo.text = result.MaxCombo.ToString();
        _nDefeatedEnemies.text = result.DefeatedEnemyCount.ToString();
        float clearTime = result.ClearTime; //タイマーストップ
        TimeSpan ts = TimeSpan.FromSeconds(clearTime);
        float fractional = clearTime - Mathf.Floor(clearTime);
        int fractional2Digits = Mathf.FloorToInt(fractional * 100f);
        _clearTime.text = $"{ts.Hours:00}:{ts.Minutes:00}:{ts.Seconds:00}:{fractional2Digits:00}";
        
        //キャラクターの動きを停止
        _gameplayLockToken = GameplayLock.Acquire();

        //BGMをフェードアウト
        yield return BGMManager.Instance?.FadeOutAsync(1.0f);

        //HUDのUIを隠す
        _hider.HideAllChildren();

        //間を発生
        yield return new WaitForSecondsRealtime(3.0f);

        //クリア効果音とBGMを流す
        yield return BGMManager.Instance?.FadeInAsync(_clearBgm, 0.0f);
        _gameClearText.DOScale(new Vector3(1, 1, 1), 0.5f)
            .SetEase(Ease.OutBack);
        _effect.PlayOneShot(_ping);
        _effect.PlayOneShot(_cheers);
        _effect.PlayOneShot(_applause);

        yield return new WaitForSecondsRealtime(3.0f);
        _gameClearText.DOScale(new Vector3(0, 0, 0), 0.5f)
            .SetEase(Ease.InOutBack);

        //間を発生
        yield return new WaitForSecondsRealtime(2.0f);

        //3D空間をぼかす
        EnableBlur();

        
        //リザルト画面を開く
        TimeController.Pause();
        _resultDisplay.DOFade(1, 1.0f)
                        .SetEase(Ease.OutQuart)
                        .SetUpdate(true);
        _resultDisplay.transform.DOLocalMove(new Vector3(0, 0, 0), 1.0f)
                                .SetEase(Ease.OutQuart)
                                .SetUpdate(true);
        
        yield return new WaitForSecondsRealtime(2.0f);
        _mouseGuide.DOFade(1, 2.0f)
                        .SetEase(Ease.OutQuart)
                        .SetUpdate(true);

        _enabled = true;

        yield return null;
    }

    private void EnableBlur()
    {
        dof.active = true;
        dof.gaussianStart.value = 0f;
        dof.gaussianEnd.value = 2.0f;
        dof.gaussianMaxRadius.value = 2.0f;
    }
}
