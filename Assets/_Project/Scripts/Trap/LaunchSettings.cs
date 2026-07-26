using UnityEngine;
using UnityEngine.Serialization;

// 吹っ飛ばし系トラップの飛翔パラメータを一元管理するコンポーネント。
// トラップ本体と同じ GameObject にドラッグ＆ドロップで追加するだけで、
// 実際の吹っ飛ばし（BuildLaunchMovement）と設置プレビューの吹っ飛び予告線
// （ILaunchPreviewProvider 実装）の両方に同一パラメータが使われる（予告線＝実挙動の一致保証）。
//
// トラップスクリプト側の使い方（参照実装は ArrowTrap.cs）:
//   1. Awake で GetComponent<LaunchSettings>() をキャッシュ（null なら日本語エラーログ）
//   2. OnTriggerEnter で BuildLaunchMovement() を生成し、
//      enemy.BeginExternalMovement(movement, MinAirTime) に渡す
//
// パラメータは「距離」と「速度」で指定する。減速モデルでは、到達させたい水平距離
// （_launchDistance）と初速（_launchSpeed）から、必要な減速度を内部で逆算する。
// 予告線の距離予測も同じ BuildLaunchMovement() を通るため、設定した距離と必ず一致する。
//
// 注意: RequireComponent でこのコンポーネントへ依存させないこと。
// TrapGhostPreview.StripNonVisualComponents() がプレビュー複製の MonoBehaviour を
// 列挙順に DestroyImmediate するため、依存関係があると破棄順によって Unity が破棄を拒否する。
[DisallowMultipleComponent]
public class LaunchSettings : MonoBehaviour, ILaunchPreviewProvider
{
    // 吹っ飛ばしの物理モデル。
    // Deceleration: 水平にスライドして停止する。到達水平距離（_launchDistance）を直接指定し、
    //               必要な減速度は「速度と距離」から内部計算する（矢などの水平吹っ飛ばし）。
    // Projectile:   角度をつけて打ち上げ、重力で放物線を描いて落下する。到達距離は速度・角度・
    //               重力から決まるため _launchDistance は使わない（爆弾などの打ち上げ）。
    public enum LaunchMode
    {
        Deceleration,
        Projectile
    }

    [SerializeField] private LaunchMode _mode = LaunchMode.Deceleration;

    // 縦方向角度（度）：0=水平、90=真上。
    [SerializeField] private float _launchAngleDeg = 0f;
    // 初速（launchDirection 方向の大きさ）。見た目の吹っ飛ばし速度そのもの。
    [FormerlySerializedAs("_initialSpeed")]
    [SerializeField] [Min(0f)] private float _launchSpeed = 3.9f;
    // 最低滞空時間（秒）。離地直後の isGrounded 誤検知を防ぐ。
    [SerializeField] [Min(0f)] private float _minAirTime = 0f;

    [Header("Deceleration モード専用")]
    // 到達させたい水平距離（m）。減速度はこの距離と速度から内部で逆算されるため、
    // 設置プレビューの吹っ飛び予告線は必ずこの距離と一致する。
    // Projectile モードでは使用しない。
    [SerializeField] [Min(0.01f)] private float _launchDistance = 4.6944f;
    // 終端速度（この速度以下には減速しない）。通常は 0。
    [SerializeField] [Min(0f)] private float _terminalSpeed = 0f;

    // 最低滞空時間（秒）。トラップ側が EnemyController.BeginExternalMovement の引数として渡す。
    // 予告線の距離予測（GetPredictedLaunchDistance）にも同じ値を使い、予測と実挙動を一致させる。
    public float MinAirTime
    {
        get { return _minAirTime; }
    }

    // transform.forward（水平成分）と縦方向角度・速度・（減速モデルなら距離）から、
    // 敵に与える LaunchMovement を生成する。
    // 実発動（各トラップの OnTriggerEnter）と予告線（GetPredictedLaunchDistance）の両方が
    // 必ずここを通るため、「予告線の長さ」と「実際の吹っ飛び距離」が同じパラメータで計算される。
    public LaunchMovement BuildLaunchMovement()
    {
        return BuildLaunchMovement(transform.forward);
    }

    // 見た目のパーツなど、ルート以外が向いている方向へ飛ばすトラップ用。
    public LaunchMovement BuildLaunchMovement(Vector3 forwardDirection)
    {
        Vector3 horizontal = Vector3.ProjectOnPlane(forwardDirection, Vector3.up).normalized;
        if (horizontal.sqrMagnitude < 0.001f)
        {
            horizontal = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        }

        float angleRad = _launchAngleDeg * Mathf.Deg2Rad;
        Vector3 launchDirection = Mathf.Cos(angleRad) * horizontal + Mathf.Sin(angleRad) * Vector3.up;
        Vector3 initialVelocity = launchDirection * _launchSpeed;

        if (_mode == LaunchMode.Projectile)
        {
            // 放物運動：減速なし。着地（isGrounded）まで等速で飛ぶ。
            return new LaunchMovement(initialVelocity, 0f, _terminalSpeed);
        }

        // 減速モデル：水平速度と到達距離から減速度を逆算する。
        // 水平到達距離 D = (水平初速² − 終端速度²) / (2 × 減速度) を減速度について解いたもの。
        // これにより実挙動と予告線（PredictHorizontalDistance）がともに D と一致する。
        float horizontalSpeed = _launchSpeed * Mathf.Cos(angleRad);
        // _launchDistance は [Min(0.01)] により 0 にならないため 0 除算は起きない。
        float deceleration =
            (horizontalSpeed * horizontalSpeed - _terminalSpeed * _terminalSpeed)
            / (2f * _launchDistance);

        // 終端速度が水平初速以上など、逆算が負になる異常設定では減速なし（等速）へフォールバックする。
        return new LaunchMovement(initialVelocity, Mathf.Max(0f, deceleration), _terminalSpeed);
    }

    // ILaunchPreviewProvider 実装。設置プレビューの吹っ飛び予告線が線の長さを決めるために呼ぶ。
    // 減速モデルでは _launchDistance と一致し、放物モデルでは放物運動の滞空時間から算出される。
    public float GetPredictedLaunchDistance()
    {
        return BuildLaunchMovement().PredictHorizontalDistance(EnemyController.Gravity, _minAirTime);
    }
}
