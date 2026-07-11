using UnityEngine;
using DG.Tweening;

/// <summary>
/// ボタンのアニメーションを担当するモジュール。
/// UIButtonBase(またはその派生クラス)のInspector上でイベントハンドラを登録する。
/// </summary>
public class UIButtonAnimation : MonoBehaviour
{
    [SerializeField]
    private float _hoverScale = 1.05f; // ホバー時の拡大率

    [SerializeField]
    private float _pressedScale = 0.9f; // 押下時の縮小率

    [SerializeField]
    private float _duration = 0.1f; // アニメーション時間

    private Vector3 _defaultScale; //標準のスケールを記憶

    private void Awake()
    {
        _defaultScale = transform.localScale;
    }

    /// <summary>
    /// ホバー時のアニメーション。
    /// </summary>
    public void PlayHover()
    {
        transform.DOKill();
        DOScaleUnscaled(_defaultScale * _hoverScale, _duration);
    }

    /// <summary>
    /// 押下時のアニメーション。
    /// </summary>
    public void PlayPressed()
    {
        transform.DOKill();
        DOScaleUnscaled(_defaultScale * _pressedScale, _duration);
    }

    /// <summary>
    /// 通常状態に戻すアニメーション。
    /// </summary>
    public void PlayNormal()
    {
        transform.DOKill();
        DOScaleUnscaled(_defaultScale, _duration);
    }

    /// <summary>
    /// Time.timeScaleに依存せずにDOScaleを実行するためのラッパーメソッド
    /// </summary>
    private Tween DOScaleUnscaled(Vector3 scale, float duration)
    {
        return transform.DOScale(scale, duration).SetUpdate(true);
    }

}

