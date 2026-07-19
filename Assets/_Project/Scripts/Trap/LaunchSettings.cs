using UnityEngine;

// 吹っ飛ばし系トラップの飛翔パラメータ（縦角度・初速・減速度・終端速度・最低滞空時間）を
// 一元管理するコンポーネント。トラップ本体と同じ GameObject にドラッグ＆ドロップで追加するだけで、
// 実際の吹っ飛ばし（BuildLaunchMovement）と設置プレビューの吹っ飛び予告線
// （ILaunchPreviewProvider 実装）の両方に同一パラメータが使われる（予告線＝実挙動の一致保証）。
//
// トラップスクリプト側の使い方（参照実装は ArrowTrap.cs）:
//   1. Awake で GetComponent<LaunchSettings>() をキャッシュ（null なら日本語エラーログ）
//   2. OnTriggerEnter で BuildLaunchMovement() を生成し、
//      enemy.BeginExternalMovement(movement, MinAirTime) に渡す
//
// 注意: RequireComponent でこのコンポーネントへ依存させないこと。
// TrapGhostPreview.StripNonVisualComponents() がプレビュー複製の MonoBehaviour を
// 列挙順に DestroyImmediate するため、依存関係があると破棄順によって Unity が破棄を拒否する。
[DisallowMultipleComponent]
public class LaunchSettings : MonoBehaviour, ILaunchPreviewProvider
{
    [SerializeField] private float _launchAngleDeg = 0f; // 縦方向角度（度）：0=水平、90=真上
    [SerializeField] private float _initialSpeed = 13f;  // 初速
    [SerializeField] private float _deceleration = 0f;   // 水平減速度（0 なら等速、着地まで速度を保つ）
    [SerializeField] private float _terminalSpeed = 0f;  // 終端速度（Deceleration>0 のときのみ有効。この速度以下には減速しない）
    [SerializeField] private float _minAirTime = 0f;     // 最低滞空時間（秒）。離地直後の isGrounded 誤検知を防ぐ

    // 最低滞空時間（秒）。トラップ側が EnemyController.BeginExternalMovement の引数として渡す。
    // 予告線の距離予測（GetPredictedLaunchDistance）にも同じ値を使い、予測と実挙動を一致させる。
    public float MinAirTime
    {
        get { return _minAirTime; }
    }

    // transform.forward（水平成分）と縦方向角度・初速・減速度・終端速度から、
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

        return new LaunchMovement(
            launchDirection * _initialSpeed,
            _deceleration,
            _terminalSpeed
        );
    }

    // ILaunchPreviewProvider 実装。設置プレビューの吹っ飛び予告線が線の長さを決めるために呼ぶ。
    // 減速なし（等速着地）のトラップでは放物運動の滞空時間に _minAirTime が反映される。
    public float GetPredictedLaunchDistance()
    {
        return BuildLaunchMovement().PredictHorizontalDistance(EnemyController.Gravity, _minAirTime);
    }
}
