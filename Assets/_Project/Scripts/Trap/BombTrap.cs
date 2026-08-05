using UnityEngine;

// 敵が接触すると爆発し、トラップの forward 方向へ山なり軌道で吹っ飛ばすトラップ。
// 着地位置はトラップ設置時の回転（スペースキー）で指定する。
// 吹っ飛ばしの飛翔パラメータと予告線対応（ILaunchPreviewProvider）は、
// 同じ GameObject にアタッチする LaunchSettings コンポーネントが一元的に担う。
[RequireComponent(typeof(Collider))]
public class BombTrap : MonoBehaviour, ITrapArmingTarget
{
    [SerializeField] private int _damage = 100;                      // 与えるダメージ量
    [SerializeField] private ParticleSystem _explosionEffect;       // 爆発時に生成するパーティクルエフェクト

    [SerializeField] private FeedbackCue _triggerFeedback;
    [SerializeField] private Animator _animator;
    private TrapInstance _trapInstance;
    private LaunchSettings _launchSettings;                          // 吹っ飛ばしパラメータの単一情報源（予告線と共用）
    private bool _isArmed = true;
    // 発動済みフラグ。ワープ時の CharacterController 再有効化などで
    // 破棄前に OnTriggerEnter が再発火しても、二重発動（コンボ・ダメージの二重加算）を防ぐ。
    private bool _hasTriggered;

    private Collider _triggerCollider;
    private bool _wasColliderEnabled;
    private static readonly int ActivateHash = Animator.StringToHash("Activate");

    private void Awake()
    {
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
        _wasColliderEnabled = false;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _launchSettings = GetComponent<LaunchSettings>();

        // LaunchSettings のアタッチ忘れは設定ミスとして早期に検知する
        // （RequireComponent は TrapGhostPreview の破棄順問題を招くため使わない。詳細は LaunchSettings.cs 冒頭コメント参照）
        if (_launchSettings == null)
        {
            Debug.LogError("BombTrap: LaunchSettings がアタッチされていません。同じ GameObject に LaunchSettings を追加してください。", this);
        }
    }

    // 設置ディレイ（アーミング）中の発動を止める。
    // コンポーネントは有効なまま保ち、_isArmed で発動だけをゲートする。
    // Collider は設置可否判定に使われるため無効化しないこと（詳細は ITrapArmingTarget 参照）。
    public void SetTrapArmed(bool armed)
    {
        _isArmed = armed;
    }

    // 実体化した瞬間に既にトリガー内へ居座っていた敵を、通常の発動処理へ流す。
    // 再エンターが飛んでこないケースを救済するための経路で、
    // _hasTriggered ガードにより二重発動にはならない。
    public void ForceActivateForOverlappingEnemy(Collider enemyCollider)
    {
        HandleEnemyDetected(enemyCollider);
    }

    private void OnEnable()
    {
        UpdateColliderActivation();
    }

    private void Update()
    {
        UpdateColliderActivation();
    }

    // Collider が無効→有効に切り替わった瞬間（＝設置ディレイ明けなど）に Activate アニメを鳴らす。
    private void UpdateColliderActivation()
    {
        bool colliderEnabled = _isArmed && _triggerCollider != null && _triggerCollider.enabled;

        if (colliderEnabled && !_wasColliderEnabled && _animator != null)
        {
            _animator.ResetTrigger(ActivateHash);
            _animator.SetTrigger(ActivateHash);
        }

        _wasColliderEnabled = colliderEnabled;
    }

    private void OnTriggerEnter(Collider other)
    {
        HandleEnemyDetected(other);
    }

    private void OnTriggerStay(Collider other)
    {
        HandleEnemyDetected(other);
    }

    // 敵の接触を検知したときの発動処理本体。
    // 通常のトリガー検知と、実体化時の居座り敵チェックの両方から呼ばれる。
    private void HandleEnemyDetected(Collider other)
    {
        if (!_isArmed) return;

        // 発動済みなら何もしない（破棄前の再発火による二重発動防止）
        if (_hasTriggered) return;

        EnemyController enemy = other.GetComponentInParent<EnemyController>();
        if (enemy == null) return;

        // LaunchSettings 未設定時は発動させない（中途半端に動かして設定ミスを隠さない）
        if (_launchSettings == null) return;

        _hasTriggered = true;

        // トリガーのどこに触れても同一軌道で吹っ飛ぶよう、被弾処理の前にトラップ中央（接地点）へワープさせる。
        // y は接地点に補正されるため敵が宙に浮かず、予告線の起点とも水平位置が一致する。
        _trapInstance?.CenterEnemy(enemy);

        // 実際の吹っ飛ばしに使う LaunchMovement を LaunchSettings から生成する。
        // 予告線の距離計算（LaunchSettings.GetPredictedLaunchDistance）と同一パラメータが保証される。
        LaunchMovement movement = _launchSettings.BuildLaunchMovement();
        enemy.BeginExternalMovement(movement, _launchSettings.MinAirTime);
        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        if (_triggerFeedback != null)
        {
            enemy.SuppressNextDamageFeedback();
        }
        bool damageApplied = _trapInstance != null &&
            _trapInstance.DealDamage(enemy, _damage, combo);
        if (!damageApplied && _triggerFeedback != null)
        {
            enemy.ConsumeSuppressNextDamageFeedback();
        }

        if (damageApplied && _triggerFeedback != null)
        {
            FeedbackPlayer.Play(_triggerFeedback, transform.position, transform.forward, combo);
        }
        else if (damageApplied && _explosionEffect != null)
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
}
