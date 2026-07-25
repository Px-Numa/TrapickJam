using UnityEngine;

// SensorArea 子オブジェクト（TrapSensor レイヤー）のトリガーイベントを親の CrossbowTrap へ中継する。
// Rigidbody を持たない子コライダーのトリガーイベントは、そのコライダーと同じ GameObject 上の
// スクリプトにしか届かないため、この中継コンポーネントが必要になる。
// なお、ルートへ Kinematic Rigidbody を付けて複合コライダー化する方式は、
// ルートの本体回収用トリガーへの接触までルート側のイベントとして合成され、
// 本体に触れただけで発動してしまうため採用していない。
[RequireComponent(typeof(Collider))]
public class CrossbowSensorRelay : MonoBehaviour, ITrapArmingTarget
{
    // 中継先の CrossbowTrap（親階層から Awake でキャッシュ）
    private CrossbowTrap _trap;
    private bool _isArmed = true;

    private void Awake()
    {
        _trap = GetComponentInParent<CrossbowTrap>();

        if (_trap == null)
        {
            Debug.LogError("CrossbowSensorRelay: 親階層に CrossbowTrap が見つかりません。SensorArea は CrossbowTrap の子に配置してください。", this);
        }
    }

    // 設置ディレイ（アーミング）中の発動を止める。
    // クロスボウでは CrossbowTrap 本体を無効化しても意味がない点に注意。
    // この中継は OnSensorDetected() を「メソッド直接呼び出し」しているため、
    // 呼ばれる側が無効でも実行されてしまう。必ず中継側（このクラス）を無効化すること。
    public void SetTrapArmed(bool armed)
    {
        _isArmed = armed;
        enabled = armed;
    }

    // クロスボウでは意図的に何もしない。
    // 実体化時の居座り敵チェックはトラップ本体の HalfExtents を使った OverlapBox で行われるが、
    // クロスボウの判定領域は本体ではなく前方に伸びる SensorArea であるため、
    // 本体範囲の敵で発動させると監視レーン外の敵まで中心線へワープさせる誤爆になる。
    // 再有効化さえすれば、既にレーン内にいる敵は下の OnTriggerStay が次の物理ステップで拾う。
    public void ForceActivateForOverlappingEnemy(Collider enemyCollider)
    {
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_isArmed) return;

        // 新規侵入。再発動時に撃つ対象はこちらのみ。
        _trap?.OnSensorDetected(other, false);
    }

    // 設置した時点で既にエリア内にいた敵への対策。
    // 設置ディレイ中はこの中継コンポーネント自体が無効化されており、明けても
    // OnTriggerEnter は再発火しないため、Stay でも発動判定を中継する必要がある。
    // ただしこの経路が有効なのは初回発動までで、以降は CrossbowTrap 側が無視する
    // （再発動時は新たに入ってきた敵だけを撃つ仕様のため）。
    // 注意：CharacterController 駆動の敵は Move() で動いたフレームしか Stay を発火しないが、
    // 本ゲームの敵は常時追跡移動するため実害はない。
    private void OnTriggerStay(Collider other)
    {
        if (!_isArmed) return;

        _trap?.OnSensorDetected(other, true);
    }
}
