using UnityEngine;

/// <summary>
/// 「炎上」反応（データ層）。油属性状態のときに炎属性の攻撃を受けると発生する。
/// 発動瞬間に大炎エフェクト＋固定バーストダメージ、その後一定時間の毎秒 DoT と
/// 燃焼オーラをまとわせる。反応後の属性状態は炎に遷移する。
/// </summary>
[CreateAssetMenu(fileName = "IgniteReaction", menuName = "TrapCollector/Reactions/Ignite")]
public class IgniteReactionDefinition : ReactionDefinition
{
    [Header("ダメージ（弱点倍率は掛からない固定値）")]
    [SerializeField] private int _burstDamage = 70;                 // 発動瞬間の固定ダメージ
    [SerializeField] private int _dotPerTick = 20;                 // 1tick あたりの固定ダメージ
    [SerializeField, Min(1)] private int _tickCount = 5;           // DoT の tick 回数
    [SerializeField, Min(0.01f)] private float _tickInterval = 1f; // tick 間隔（秒）

    [Header("反応後の属性状態")]
    [SerializeField] private ElementDefinition _resultingElement;  // = Fire（炎状態へ遷移）

    [Header("エフェクト（EpicToonFX / Cartoon系）")]
    [SerializeField] private GameObject _burstVfxPrefab;           // 発動瞬間の大炎（例: ExplosionRoundFire）
    [SerializeField] private GameObject _auraVfxPrefab;            // 継続の燃焼オーラ（例: ToonTallFireRed）
    [SerializeField, Min(0.01f)] private float _vfxScale = 2f;     // エフェクト倍率（大きめ既定・後日調整）

    [Header("音（FeedbackCue）")]
    [SerializeField] private FeedbackCue _igniteFeedback;         // 発火の瞬間の着火音（ワンショット）
    [SerializeField] private FeedbackCue _burnTickFeedback;       // 燃焼中の毎秒の炎音（ワンショット）

    public override ElementDefinition ResultingElement => _resultingElement;

    // 炎状態は燃焼と同じ長さ（tickCount × tickInterval）だけ維持する。
    public override float ResultingStatusDuration => _tickCount * _tickInterval;

    public override void Execute(EnemyController target)
    {
        Execute(target, null);
    }

    public override void Execute(
        EnemyController target,
        ElementalHitContext context)
    {
        if (target == null)
        {
            return;
        }

        // 既に燃焼中なら掛け直し、無ければ付与する（多重スタックを避ける）。
        EnemyBurningEffect burning = target.GetComponent<EnemyBurningEffect>();

        if (burning == null)
        {
            burning = target.gameObject.AddComponent<EnemyBurningEffect>();
        }

        burning.Begin(
            target,
            _burstDamage,
            _dotPerTick,
            _tickCount,
            _tickInterval,
            _burstVfxPrefab,
            _auraVfxPrefab,
            _vfxScale,
            _igniteFeedback,
            _burnTickFeedback,
            context != null && context.FromTrap);
    }
}
