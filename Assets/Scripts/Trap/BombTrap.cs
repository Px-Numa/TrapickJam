using UnityEngine;

// 敵が接触すると爆発し、トラップの forward 方向に _landingDistance だけずれた位置へ
// 山なり軌道で吹っ飛ばすトラップ。
// 着地位置はトラップ設置時の回転（R キー）で指定する。ArrowTrap と同じ方式。
// CharacterController はトリガーイベントを自身側で受け取るため、
// 実際の発動は EnemyController.OnTriggerEnter から Activate() を呼ぶ方式にしている。
[RequireComponent(typeof(Collider))]
public class BombTrap : MonoBehaviour, ITrapBehavior
{
    [SerializeField] private int _damage = 100;                   // 与えるダメージ量
    [SerializeField] private float _peakHeight = 10f;             // 飛翔の最高点（メートル）
    [SerializeField] private float _landingDistance = 1f;         // トラップから着地点までの距離（Unity 単位）
    [SerializeField] private ParticleSystem _explosionEffect;     // 爆発時に生成するパーティクルエフェクト

    private TrapInstance _trapInstance;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        _trapInstance = GetComponentInParent<TrapInstance>();
    }

    // EnemyController.OnTriggerEnter から呼ばれる
    public void Activate(EnemyController enemy, ComboTracker combo)
    {
        // 着地位置: トラップ位置から transform.forward 方向に _landingDistance（Y はトラップと同高）
        Vector3 landingPosition = transform.position + transform.forward * _landingDistance;
        landingPosition.y = transform.position.y;

        enemy.ApplyBombLaunch(landingPosition, _peakHeight);
        combo?.IncrementCombo();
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

        // 最初に触れた敵だけに効果を与えるため、発動後に自身を破棄する（ArrowTrap と同じ）
        _trapInstance?.Collect();
    }
}
