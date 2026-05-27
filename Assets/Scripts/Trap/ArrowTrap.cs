using UnityEngine;

// トリガーに入った敵を transform.forward 方向に吹っ飛ばし、コンボを加算する。
[RequireComponent(typeof(Collider))]
public class ArrowTrap : MonoBehaviour, ITrapBehavior
{
    [SerializeField] private int _damage = 1;                        // 与えるダメージ量
    [SerializeField] private float _launchAngleDeg = 20f;           // 縦方向角度（度）：0=水平、90=真上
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

    // 敵がトリガーに入ったとき自身で検知して Activate を呼ぶ
    private void OnTriggerEnter(Collider other)
    {
        EnemyController enemy = other.GetComponent<EnemyController>();
        if (enemy == null) return;
        Activate(enemy, enemy.ComboTracker);
    }

    public void Activate(EnemyController enemy, ComboTracker combo)
    {
        // 水平方向（Y成分を除いた transform.forward）と縦方向角度から飛翔方向を計算する
        Vector3 horizontal = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
        float angleRad = _launchAngleDeg * Mathf.Deg2Rad;
        Vector3 launchDirection = Mathf.Cos(angleRad) * horizontal + Mathf.Sin(angleRad) * Vector3.up;

        LaunchMovement movement = new LaunchMovement(
            launchDirection * _initialSpeed,
            _deceleration,
            _terminalSpeed
        );
        enemy.BeginExternalMovement(movement);
        combo?.IncrementCombo();
        enemy.TakeDamage(_damage, _elementComponent?.Element);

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
}
