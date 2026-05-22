using UnityEngine;

// トリガーに入った敵を transform.forward 方向に吹っ飛ばし、コンボを加算する。
// CharacterController はトリガーイベントを自身側で受け取るため、
// 実際の発動は EnemyController.OnTriggerEnter から Activate() を呼ぶ方式にしている。
[RequireComponent(typeof(Collider))]
public class ArrowTrap : MonoBehaviour, ITrapBehavior
{
    [SerializeField] private float _launchForce = 12.0f;
    [SerializeField] private int _damage = 1;
    [SerializeField] private ParticleSystem _hitEffect;    // 被弾時に生成するエフェクト

    private TrapInstance _trapInstance;
    private ElementComponent _elementComponent;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _elementComponent = GetComponent<ElementComponent>();
    }

    // EnemyController.OnTriggerEnter から呼ばれる
    public void Activate(EnemyController enemy, ComboTracker combo)
    {
        enemy.ApplyKnockback(transform.forward, _launchForce);
        combo?.IncrementCombo();
        enemy.TakeDamage(_damage, _elementComponent?.Element);
        if (_hitEffect != null)
        {
            ParticleSystem effect = Instantiate(_hitEffect, enemy.transform.position, Quaternion.LookRotation(transform.forward));
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }
        _trapInstance?.Collect();
    }
}
