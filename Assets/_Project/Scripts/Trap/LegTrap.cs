using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class LegTrap : MonoBehaviour, ITrapArmingTarget
{
    [Header("Trap Settings")]
    [SerializeField] private int _damage = 10;
    [SerializeField] private float _stopDuration = 2f;
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _triggerFeedback;

    private TrapInstance _trapInstance;
    private bool _isArmed = true;
    private Collider _triggerCollider;
    private EnemyController _capturedEnemy;
    private bool _hasTriggered;
    private static readonly int ActivateHash = Animator.StringToHash("Activate");

    private void Awake()
    {
        _trapInstance = GetComponentInParent<TrapInstance>();
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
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
        if (!_isArmed || _hasTriggered)
        {
            return;
        }

        EnemyController enemy = other.GetComponentInParent<EnemyController>();
        if (enemy == null)
        {
            return;
        }

        _hasTriggered = true;
        _capturedEnemy = enemy;
        _triggerCollider.enabled = false;

        // トリガーのどこに触れても罠の中心で挟まれて見えるよう、作動アニメーションの前にトラップ中央（接地点）へワープさせる。
        _trapInstance?.CenterEnemy(enemy);

        // 作動アニメーションは見た目の演出として再生する（効果適用はアニメーションイベントを待たない）
        if (_animator != null)
        {
            _animator.ResetTrigger(ActivateHash);
            _animator.SetTrigger(ActivateHash);
        }

        // 突進中の敵が通り過ぎてから拘束される問題を防ぐため、
        // アニメーションイベントを待たずにその場で即時に拘束・ダメージを適用する。
        ApplyTrapEffect();
    }

    // トラップ効果（ダメージ＋スタン拘束）を適用する。OnTriggerEnter から1回だけ呼ばれる。
    // 拘束には StunAtCurrentPosition を使う。通常の ApplyStun は吹っ飛び中の敵に対して
    // スタンを予約扱いにするため、CenterEnemy でトラップ中央へ寄せても飛行が継続して
    // 位置が上書きされ、着地した先で拘束されてしまう（トラップとズレた場所で捕まる不具合）。
    private void ApplyTrapEffect()
    {
        if (_capturedEnemy != null)
        {
            // 他トラップ（ArrowTrap 等）と同様にコンボを加算し、HIT 表示・演出へコンボ数を渡す
            _capturedEnemy.ComboTracker?.IncrementCombo();
            int combo = _capturedEnemy.ComboTracker != null ? _capturedEnemy.ComboTracker.CurrentCombo : 0;
            if (_triggerFeedback != null)
            {
                _capturedEnemy.SuppressNextDamageFeedback();
            }
            bool damageApplied = _trapInstance != null &&
                _trapInstance.DealDamage(_capturedEnemy, _damage, combo);
            if (!damageApplied && _triggerFeedback != null)
            {
                _capturedEnemy.ConsumeSuppressNextDamageFeedback();
            }
            if (damageApplied)
            {
                FeedbackPlayer.Play(
                    _triggerFeedback,
                    _capturedEnemy.transform.position,
                    transform.forward,
                    combo
                );
            }
            // OnTriggerEnter 冒頭の CenterEnemy でトラップ中央（接地点）へ寄せてあるので、
            // 吹っ飛び中でも飛行を打ち切ってその位置のまま拘束する
            _capturedEnemy.StunAtCurrentPosition(_stopDuration);
        }

        StartCoroutine(RemoveAfterStun());
    }

    private IEnumerator RemoveAfterStun()
    {
        if (_stopDuration > 0f)
        {
            yield return new WaitForSeconds(_stopDuration);
        }

        _trapInstance?.Collect();
    }
}
