using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class LegTrap : MonoBehaviour
{
    [Header("Trap Settings")]
    [SerializeField] private int _damage = 10;
    [SerializeField] private float _stopDuration = 2f;
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _triggerFeedback;

    private TrapInstance _trapInstance;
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

    private void OnTriggerEnter(Collider other)
    {
        if (_hasTriggered)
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
    // 吹っ飛び中（Launched）の敵に対しては ApplyStun がスタンを予約扱いにするため、拘束は着地時に適用される。
    private void ApplyTrapEffect()
    {
        if (_capturedEnemy != null)
        {
            // 他トラップ（ArrowTrap 等）と同様にコンボを加算し、HIT 表示・演出へコンボ数を渡す
            _capturedEnemy.ComboTracker?.IncrementCombo();
            int combo = _capturedEnemy.ComboTracker != null ? _capturedEnemy.ComboTracker.CurrentCombo : 0;
            FeedbackPlayer.Play(_triggerFeedback, _capturedEnemy.transform.position, transform.forward, combo);
            if (_triggerFeedback != null)
            {
                _capturedEnemy.SuppressNextDamageFeedback();
            }
            _capturedEnemy.TakeDamage(_damage);
            _capturedEnemy.ApplyStun(_stopDuration);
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
