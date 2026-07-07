using UnityEngine;

// 敵が接触すると爆発し、トラップの forward 方向へ山なり軌道で吹っ飛ばすトラップ。
// 着地位置はトラップ設置時の回転（R キー）で指定する。
// ILaunchPreviewProvider を実装し、設置プレビュー時の吹っ飛び予告線へ水平到達距離を提供する。
[RequireComponent(typeof(Collider))]
public class BombTrap : MonoBehaviour, ILaunchPreviewProvider
{
    [SerializeField] private int _damage = 100;                      // 与えるダメージ量
    [SerializeField] private float _launchAngleDeg = 88f;           // 縦方向角度（度）：88° ≒ほぼ真上
    [SerializeField] private float _initialSpeed = 20f;             // 初速
    [SerializeField] private float _deceleration = 0f;              // 水平減速度（0 = 等速、着地まで速度を保つ）
    [SerializeField] private float _terminalSpeed = 0f;             // 終端速度（Deceleration=0 のときは無効）
    [SerializeField] private float _minAirTime = 0.3f;              // 最低滞空時間（離地直後の isGrounded 誤検知を防ぐ）
    [SerializeField] private ParticleSystem _explosionEffect;       // 爆発時に生成するパーティクルエフェクト

    private TrapInstance _trapInstance;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        _trapInstance = GetComponentInParent<TrapInstance>();
    }

    private void OnTriggerEnter(Collider other)
    {
        EnemyController enemy = other.GetComponent<EnemyController>();
        if (enemy == null) return;

        // 実際の吹っ飛ばしに使う LaunchMovement を生成する。
        // 予告線の距離計算（GetPredictedLaunchDistance）と同一パラメータを保証するため共通化している。
        LaunchMovement movement = BuildLaunchMovement();
        enemy.BeginExternalMovement(movement, _minAirTime);
        enemy.ComboTracker?.IncrementCombo();
        enemy.TakeDamage(_damage);

        if (_explosionEffect != null)
        {
            ParticleSystem effect = Instantiate(
                _explosionEffect,
                transform.position,
                Quaternion.identity
            );
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }

        // 最初に触れた敵だけに効果を与えるため、発動後に自身を破棄する
        _trapInstance?.Collect();
    }

    // forward 方向と縦角度・初速・減速度・終端速度から、敵に与える LaunchMovement を生成する。
    // OnTriggerEnter（実発動）と GetPredictedLaunchDistance（予告線）の両方から呼び、
    // 「予告線の長さ」と「実際の吹っ飛び距離」が必ず同じパラメータで計算されるようにする。
    private LaunchMovement BuildLaunchMovement()
    {
        // 水平方向（Y成分を除いた transform.forward）と縦方向角度から飛翔方向を計算する
        Vector3 horizontal = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
        float angleRad = _launchAngleDeg * Mathf.Deg2Rad;
        Vector3 launchDirection = Mathf.Cos(angleRad) * horizontal + Mathf.Sin(angleRad) * Vector3.up;

        return new LaunchMovement(
            launchDirection * _initialSpeed,
            _deceleration,
            _terminalSpeed
        );
    }

    // ILaunchPreviewProvider 実装。設置プレビューの吹っ飛び予告線が線の長さを決めるために呼ぶ。
    // BombTrap は等速着地（減速なし）のため、放物運動の滞空時間に _minAirTime を反映して予測する。
    public float GetPredictedLaunchDistance()
    {
        return BuildLaunchMovement().PredictHorizontalDistance(EnemyController.Gravity, _minAirTime);
    }
}
