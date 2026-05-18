using UnityEngine;

// トリガーに入った敵を transform.forward 方向に吹っ飛ばし、コンボを加算する。
// CharacterController はトリガーイベントを自身側で受け取るため、
// 実際の発動は EnemyController.OnTriggerEnter から Activate() を呼ぶ方式にしている。
[RequireComponent(typeof(Collider))]
public class ArrowTrap : MonoBehaviour, ITrapBehavior
{
    [SerializeField] private float _launchForce = 12.0f;  // 吹っ飛ばす力の大きさ
    [SerializeField] private int _damage = 1;              // 敵に与えるダメージ量

    private TrapInstance _trapInstance;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        _trapInstance = GetComponentInParent<TrapInstance>();
    }

    // EnemyController.OnTriggerEnter から呼ばれる
    public void Activate(EnemyController enemy, ComboTracker combo)
    {
        enemy.ApplyKnockback(transform.forward, _launchForce);
        combo?.IncrementCombo();
        enemy.TakeDamage(_damage);
        _trapInstance?.Collect();
    }
}
