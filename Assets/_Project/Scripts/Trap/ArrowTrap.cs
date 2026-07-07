using UnityEngine;

// トリガーに入った敵を transform.forward 方向に吹っ飛ばし、コンボを加算する。
// ILaunchPreviewProvider を実装し、設置プレビュー時の吹っ飛び予告線へ水平到達距離を提供する。
[RequireComponent(typeof(Collider))]
public class ArrowTrap : MonoBehaviour, ILaunchPreviewProvider
{
    [SerializeField] private int _damage = 1;                        // 与えるダメージ量
    [SerializeField] private float _stunDuration = 2f;              // 命中した敵に予約するスタン継続時間（秒）
    [SerializeField] private float _launchAngleDeg = 0f;            // 縦方向角度（度）：0=水平、90=真上。ArrowTrap は敵を浮かせず水平に滑らせ、連結したトラップへ通過させてコンボを繋ぐため既定 0
    [SerializeField] private float _initialSpeed = 13f;             // 初速
    [SerializeField] private float _deceleration = 18f;             // 水平減速度
    [SerializeField] private float _terminalSpeed = 0f;             // 終端速度（この速度以下には減速しない）
    [SerializeField] private ParticleSystem _hitEffect;             // 被弾時に生成するエフェクト

    private TrapInstance _trapInstance;
    private ElementComponent _elementComponent;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _elementComponent = GetComponent<ElementComponent>();
    }

    private void OnTriggerEnter(Collider other)
    {
        EnemyController enemy = other.GetComponent<EnemyController>();
        if (enemy == null) return;

        // 実際の吹っ飛ばしに使う LaunchMovement を生成する。
        // 予告線の距離計算（GetPredictedLaunchDistance）と同一パラメータを保証するため共通化している。
        LaunchMovement movement = BuildLaunchMovement();
        enemy.BeginExternalMovement(movement);
        enemy.ComboTracker?.IncrementCombo();
        enemy.TakeDamage(_damage, _elementComponent?.Element);
        enemy.ReserveStun(_stunDuration);

        if (_hitEffect != null)
        {
            ParticleSystem effect = Instantiate(
                _hitEffect,
                enemy.transform.position,
                Quaternion.LookRotation(transform.forward)
            );
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }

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
    // ArrowTrap は BeginExternalMovement に minAirTime を渡さない（既定 0）ため、ここでも 0 で予測する。
    public float GetPredictedLaunchDistance()
    {
        return BuildLaunchMovement().PredictHorizontalDistance(EnemyController.Gravity);
    }
}
