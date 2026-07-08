/// <summary>
/// 敵の突進（Charge）が命中したときにダメージを受けられるオブジェクトを表すインターフェース。
/// 敵（EnemyController）は突進中に接触した相手がこれを実装していれば OnChargeHit() を呼ぶ。
/// これにより敵側は「相手が何か」を知らずに突進ダメージを与えられ、
/// デコイ以外（将来の破壊可能オブジェクト等）にも同じ仕組みを再利用できる。
/// IEnemyMovement と同じく「敵と外部オブジェクトを疎結合に連携させる」流儀に揃える。
/// </summary>
public interface IChargeDamageable
{
    /// <summary>
    /// 突進が1回命中したときに呼ばれる。実装側でHP減少などの処理を行う。
    /// </summary>
    void OnChargeHit();
}
