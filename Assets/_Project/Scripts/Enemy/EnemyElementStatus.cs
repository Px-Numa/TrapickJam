using System;
using UnityEngine;

/// <summary>
/// 敵の「属性状態」を管理するランタイムロジック層。
/// 現在の属性状態と残り時間を保持し、属性攻撃を受けたときに
/// 「反応の発生」または「状態の上書き」を判定する。時間経過で状態を解除する。
/// 表示（膜の点滅）は本コンポーネントの <see cref="StatusChanged"/> を購読する
/// <see cref="EnemyElementStatusOverlay"/> が担当する（責務分離）。
/// </summary>
[RequireComponent(typeof(EnemyController))]
public sealed class EnemyElementStatus : MonoBehaviour
{
    [SerializeField] private ElementReactionTable _reactionTable; // 反応の対応表（全敵で共有アセットを割り当て）

    private EnemyController _enemy;
    private ElementDefinition _currentElement;
    private float _remaining;
    private EnemyWaterStatusVisual _waterVisual;
    private ElementDefinition _suppressedElement;
    private float _suppressedUntil;

    /// <summary>現在の属性状態が変化したときに発火する。属性が無くなった場合は null を通知する。</summary>
    public event Action<ElementDefinition> StatusChanged;

    /// <summary>
    /// 属性反応が発生した瞬間に通知する静的イベント（引数は発生した反応）。
    /// スコア加算など外部システムが購読する。全ての反応がこの1点を通るため、
    /// 今後追加する反応も自動的に通知対象になる。
    /// </summary>
    public static event Action<ReactionDefinition> OnAnyElementReaction;

    /// <summary>現在の属性状態。無ければ null。</summary>
    public ElementDefinition CurrentElement => _currentElement;

    /// <summary>現在「水」の属性状態（濡れて点滅している状態）かどうか。</summary>
    public bool IsWaterStatus => IsWater(_currentElement);
    public float RemainingDuration => Mathf.Max(0f, _remaining);
    public float MovementSpeedMultiplier =>
        _currentElement != null
            ? _currentElement.MovementSpeedMultiplier
            : 1f;

    /// <summary>
    /// Removes the current status only when it matches the requested element.
    /// Element-combo traps use this to consume a status without applying another hit.
    /// </summary>
    public bool TryConsume(
        ElementDefinition element,
        float reapplyDelay = 0f)
    {
        if (element == null || _currentElement != element)
        {
            return false;
        }

        if (reapplyDelay > 0f)
        {
            SuppressElement(element, reapplyDelay);
        }
        ClearStatus();
        return true;
    }

    public void SuppressElement(
        ElementDefinition element,
        float duration)
    {
        if (element == null || duration <= 0f)
        {
            return;
        }

        _suppressedElement = element;
        _suppressedUntil = Mathf.Max(
            _suppressedUntil,
            Time.time + duration);
    }

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        _waterVisual = GetComponent<EnemyWaterStatusVisual>();
        if (_waterVisual == null)
        {
            _waterVisual = gameObject.AddComponent<EnemyWaterStatusVisual>();
        }
    }

    /// <summary>
    /// 属性攻撃を受けたときに <see cref="EnemyController.TakeDamage"/> から呼ばれる本体。
    /// 反応があれば反応を実行し、無ければ状態を上書きする。
    /// </summary>
    public void ApplyElementalHit(
        ElementDefinition incoming,
        ElementalHitContext context = null)
    {
        if (incoming == null || _enemy == null || _enemy.IsDead)
        {
            return;
        }

        if (incoming == _suppressedElement
            && Time.time < _suppressedUntil)
        {
            return;
        }

        ReactionDefinition reaction =
            _currentElement != null && _reactionTable != null
                ? _reactionTable.FindReaction(_currentElement, incoming)
                : null;

        if (reaction != null)
        {
            context ??= new ElementalHitContext(0, 0, false, incoming);
            if (!context.TryRegisterReactionTarget(_enemy))
            {
                return;
            }
            // 反応が発生した瞬間を外部へ通知する（敵が反応のバーストで倒れても「反応は起きた」ため先に通知する）。
            OnAnyElementReaction?.Invoke(reaction);

            // 反応発生：効果を適用し、反応後の属性状態へ遷移する。
            reaction.Execute(_enemy, context);

            // 反応内のバーストで倒れた場合は状態を付けない。
            if (_enemy == null || _enemy.IsDead)
            {
                return;
            }

            if (reaction.ResultingElement != null)
            {
                float duration = reaction.ResultingStatusDuration > 0f
                    ? reaction.ResultingStatusDuration
                    : reaction.ResultingElement.StatusDuration;
                SetStatus(reaction.ResultingElement, duration);
            }
            else
            {
                ClearStatus();
            }
        }
        else
        {
            // 反応なし：新しい属性で上書きし、残り時間をリセットする。
            if (incoming.PersistsAsStatus)
            {
                SetStatus(incoming, incoming.StatusDuration);
            }
            else
            {
                ClearStatus();
            }
        }
    }

    /// <summary>
    /// ダメージゲートで攻撃自体が無効化された場合に、属性反応を起こさず
    /// 属性状態だけを更新する。反応由来のバーストや DoT は発生しない。
    /// </summary>
    public void ApplyStatusWithoutReaction(
        ElementDefinition incoming)
    {
        if (incoming == null || _enemy == null || _enemy.IsDead)
        {
            return;
        }

        if (incoming == _suppressedElement
            && Time.time < _suppressedUntil)
        {
            return;
        }

        if (!incoming.PersistsAsStatus)
        {
            return;
        }

        SetStatus(incoming, incoming.StatusDuration);
    }

    public void RestoreCheckpointStatus(
        ElementDefinition element,
        float remainingDuration)
    {
        _suppressedElement = null;
        _suppressedUntil = 0f;

        if (element == null || remainingDuration <= 0f)
        {
            ClearStatus();
            return;
        }

        SetStatus(element, remainingDuration);
    }

    private void Update()
    {
        if (_currentElement == null)
        {
            return;
        }

        _remaining -= Time.deltaTime;

        if (_remaining <= 0f)
        {
            ClearStatus();
        }
    }

    private void SetStatus(ElementDefinition element, float duration)
    {
        bool changed = _currentElement != element;
        _currentElement = element;
        _remaining = Mathf.Max(0.01f, duration);
        _waterVisual?.SetWet(IsWater(element));

        if (changed)
        {
            StatusChanged?.Invoke(_currentElement);
        }
    }

    private void ClearStatus()
    {
        if (_currentElement == null)
        {
            return;
        }

        _currentElement = null;
        _remaining = 0f;
        _waterVisual?.SetWet(false);
        StatusChanged?.Invoke(null);
    }

    private static bool IsWater(ElementDefinition element)
    {
        return element != null
            && string.Equals(element.ElementName, "Water", StringComparison.OrdinalIgnoreCase);
    }
}
