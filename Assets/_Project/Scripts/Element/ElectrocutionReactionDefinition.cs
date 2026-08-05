using UnityEngine;

[CreateAssetMenu(
    fileName = "ElectrocutionReaction",
    menuName = "TrapCollector/Reactions/Electrocution")]
public sealed class ElectrocutionReactionDefinition : ReactionDefinition
{
    [Header("Reaction")]
    [SerializeField, Min(0)] private int _bonusDamage = 22;
    [SerializeField, Min(0f)] private float _stunDuration = 2f;
    [SerializeField, Min(0f)] private float _waterReapplyDelay = 1f;

    [Header("Chain")]
    [SerializeField] private ElementDefinition _waterElement;
    [SerializeField] private ElementDefinition _electricElement;
    [SerializeField, Min(1)] private int _maximumTargets = 4;
    [SerializeField, Min(0.1f)] private float _chainDistance = 4f;
    [SerializeField] private LayerMask _enemyLayers = 1 << 8;
    [SerializeField] private LayerMask _obstacleLayers;
    [SerializeField, Min(0f)] private float _lineOfSightHeight = 0.8f;

    [Header("Presentation")]
    [SerializeField] private FeedbackCue _reactionFeedback;
    [SerializeField] private Color _electricColor = new Color(0.35f, 0.85f, 1f, 1f);
    [SerializeField] private Color _coreColor = new Color(1f, 1f, 0.72f, 1f);
    [SerializeField, Min(0.1f)] private float _burstScale = 1.35f;
    [SerializeField, Min(0.01f)] private float _chainWidth = 0.16f;
    [SerializeField, Min(0.01f)] private float _chainVisualDuration = 0.24f;
    [SerializeField, Min(0f)] private float _chainStepDelay = 0.07f;

    private readonly Collider[] _overlaps = new Collider[64];

    public override ElementDefinition ResultingElement => null;

    public override void Execute(EnemyController target)
    {
        Execute(target, null);
    }

    public override void Execute(
        EnemyController target,
        ElementalHitContext context)
    {
        if (target == null || target.IsDead)
        {
            return;
        }

        int reactionIndex = context != null
            ? Mathf.Max(0, context.ReactionTargetCount - 1)
            : 0;
        float presentationDelay = reactionIndex * _chainStepDelay;
        ElectrocutionVisualEffect.PlayTarget(
            target,
            presentationDelay,
            _stunDuration,
            _burstScale,
            _electricColor,
            _coreColor);

        bool playPrimaryFeedback = context == null
            || context.TryConsumePrimaryReactionFeedback();
        if (playPrimaryFeedback)
        {
            int combo = target.ComboTracker != null
                ? target.ComboTracker.CurrentCombo
                : 0;
            FeedbackPlayer.Play(
                _reactionFeedback,
                target.transform.position,
                Vector3.up,
                combo);
        }

        if (_bonusDamage > 0)
        {
            // 元の攻撃がトラップ由来ならこの追撃もトラップ扱いにし、致死でも死亡猶予へ入れる。
            // 連鎖先への攻撃（下の next.TakeDamage）は元から context.FromTrap を渡しており、
            // 最初の対象だけが例外になっていたのを揃える。
            // 成立済みの反応が生む二次ダメージなので、ボスのバリア（ダメージゲート）は通す。
            target.TakeDamage(
                _bonusDamage,
                null,
                0,
                context != null && context.FromTrap,
                null,
                ignoreDamageGate: true
            );
        }

        if (!target.IsDead && _stunDuration > 0f)
        {
            target.ApplyStun(_stunDuration);
        }

        target.GetComponent<EnemyElementStatus>()
            ?.SuppressElement(_waterElement, _waterReapplyDelay);

        if (context == null
            || context.ReactionTargetCount >= _maximumTargets)
        {
            return;
        }

        EnemyController next = FindNearestVisibleWetTarget(target, context);
        if (next != null)
        {
            float chainDelay =
                context.ReactionTargetCount * _chainStepDelay;
            ElectrocutionVisualEffect.PlayChain(
                target,
                next,
                chainDelay,
                _chainVisualDuration,
                _chainWidth,
                _electricColor,
                _coreColor);

            next.ComboTracker?.IncrementCombo();
            int combo = next.ComboTracker != null
                ? next.ComboTracker.CurrentCombo
                : 0;
            next.TakeDamage(
                context.Damage,
                _electricElement,
                combo,
                context.FromTrap,
                context);
        }
    }

    private EnemyController FindNearestVisibleWetTarget(
        EnemyController origin,
        ElementalHitContext context)
    {
        int count = Physics.OverlapSphereNonAlloc(
            origin.transform.position,
            _chainDistance,
            _overlaps,
            _enemyLayers,
            QueryTriggerInteraction.Collide);

        EnemyController nearest = null;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            EnemyController candidate =
                _overlaps[i].GetComponentInParent<EnemyController>();
            if (candidate == null
                || candidate.IsDead
                || candidate == origin
                || context.HasReacted(candidate))
            {
                continue;
            }

            EnemyElementStatus candidateStatus =
                candidate.GetComponent<EnemyElementStatus>();
            if (candidateStatus == null
                || candidateStatus.CurrentElement != _waterElement
                || !HasLineOfSight(origin, candidate))
            {
                continue;
            }

            float distance =
                (candidate.transform.position - origin.transform.position)
                .sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private bool HasLineOfSight(
        EnemyController origin,
        EnemyController target)
    {
        if (_obstacleLayers.value == 0)
        {
            return true;
        }

        Vector3 start =
            origin.transform.position + Vector3.up * _lineOfSightHeight;
        Vector3 end =
            target.transform.position + Vector3.up * _lineOfSightHeight;
        Vector3 difference = end - start;
        float distance = difference.magnitude;

        return distance <= 0.001f
            || !Physics.Raycast(
                start,
                difference / distance,
                distance,
                _obstacleLayers,
                QueryTriggerInteraction.Ignore);
    }
}
