using UnityEngine;

// トリガーに入った敵を transform.forward 方向に吹っ飛ばし、コンボを加算する。
// 吹っ飛ばしの飛翔パラメータと予告線対応（ILaunchPreviewProvider）は、
// 同じ GameObject にアタッチする LaunchSettings コンポーネントが一元的に担う。
[RequireComponent(typeof(Collider))]
public class ArrowTrap : MonoBehaviour
{
    [SerializeField] private int _damage = 1;                        // 与えるダメージ量
    [SerializeField] private float _stunDuration = 2f;              // 命中した敵に予約するスタン継続時間（秒）
    [SerializeField] private ParticleSystem _hitEffect;             // 被弾時に生成するエフェクト

    [SerializeField] private FeedbackCue _hitFeedback;
    private TrapInstance _trapInstance;
    private ElementComponent _elementComponent;
    private LaunchSettings _launchSettings;                          // 吹っ飛ばしパラメータの単一情報源（予告線と共用）

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _elementComponent = GetComponent<ElementComponent>();
        _launchSettings = GetComponent<LaunchSettings>();

        // LaunchSettings のアタッチ忘れは設定ミスとして早期に検知する
        // （RequireComponent は TrapGhostPreview の破棄順問題を招くため使わない。詳細は LaunchSettings.cs 冒頭コメント参照）
        if (_launchSettings == null)
        {
            Debug.LogError("ArrowTrap: LaunchSettings がアタッチされていません。同じ GameObject に LaunchSettings を追加してください。", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        EnemyController enemy = other.GetComponent<EnemyController>();
        if (enemy == null) return;

        // LaunchSettings 未設定時は発動させない（中途半端に動かして設定ミスを隠さない）
        if (_launchSettings == null) return;

        // トリガーのどこに触れても同一軌道で吹っ飛ぶよう、被弾処理の前にトラップ中央へワープさせる。
        // トラップのルートも敵のピボットも接地点基準なので、y ごと合わせて予告線の起点と完全に一致させる。
        enemy.WarpTo(transform.position);

        // 実際の吹っ飛ばしに使う LaunchMovement を LaunchSettings から生成する。
        // 予告線の距離計算（LaunchSettings.GetPredictedLaunchDistance）と同一パラメータが保証される。
        LaunchMovement movement = _launchSettings.BuildLaunchMovement();
        enemy.BeginExternalMovement(movement, _launchSettings.MinAirTime);
        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        enemy.TakeDamage(_damage, _elementComponent?.Element);
        enemy.ReserveStun(_stunDuration);

        if (_hitFeedback != null)
        {
            FeedbackPlayer.Play(_hitFeedback, enemy.transform.position, transform.forward, combo);
        }
        else if (_hitEffect != null)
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
