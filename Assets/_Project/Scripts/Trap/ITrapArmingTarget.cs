using UnityEngine;

/// <summary>
/// 設置ディレイ（アーミング）に反応する「発動受け口」の共通契約。
///
/// <see cref="TrapArmingState"/> は、この契約を通してのみ各トラップを制御する。
/// これにより、アーミング側はトラップの種類（矢・爆弾・トラバサミ・クロスボウ等）を
/// 一切知らないまま、全トラップ共通の仕様として設置ディレイを適用できる。
///
/// 実装側の注意：
/// 新しいトラップを追加する場合、このインターフェースを実装しておけば
/// 設置ディレイ中は自動的に発動しなくなる。実装しなくてもコンパイルは通るが、
/// その場合はディレイ中でも敵に反応してしまうため、必ず実装すること。
/// </summary>
public interface ITrapArmingTarget
{
    /// <summary>
    /// トラップの発動可否を切り替える。
    /// 実装側は armed 状態を保持し、Triggerイベントから発動処理へ入る前に
    /// その状態を明示的に確認すること。コンポーネント自体は無効化せず、
    /// アーミング完了直後の OnTriggerEnter / OnTriggerStay を受け取れる状態に保つ。
    ///
    /// 注意：当たり判定（Collider）自体は無効化しないこと。
    /// 設置可否判定（TrapPlacementController.IsPlacementAreaFree）が Trap レイヤーの
    /// Collider に依存しているため、Collider を切るとディレイ中のトラップに
    /// 別のトラップを重ね置きできてしまう。
    /// </summary>
    /// <param name="armed">true で発動可能、false で発動不可（ディレイ中）</param>
    void SetTrapArmed(bool armed);

    /// <summary>
    /// 実体化した瞬間に、既にトラップ範囲へ居座っていた敵を通知する。
    ///
    /// ディレイ中に踏み込んで留まっている敵は、発動可能になっても
    /// 再び OnTriggerEnter が飛んでこないため、この経路で明示的に発動させる。
    /// 実装は通常の発動処理へそのまま委譲すればよい
    /// （各トラップの発動済みフラグが二重発動を防ぐ）。
    /// </summary>
    /// <param name="enemyCollider">トラップ範囲内で検出された敵の Collider</param>
    void ForceActivateForOverlappingEnemy(Collider enemyCollider);
}
