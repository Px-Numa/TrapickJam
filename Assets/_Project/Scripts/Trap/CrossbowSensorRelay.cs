using UnityEngine;

// SensorArea 子オブジェクト（TrapSensor レイヤー）のトリガーイベントを親の CrossbowTrap へ中継する。
// Rigidbody を持たない子コライダーのトリガーイベントは、そのコライダーと同じ GameObject 上の
// スクリプトにしか届かないため、この中継コンポーネントが必要になる。
// なお、ルートへ Kinematic Rigidbody を付けて複合コライダー化する方式は、
// ルートの本体回収用トリガーへの接触までルート側のイベントとして合成され、
// 本体に触れただけで発動してしまうため採用していない。
[RequireComponent(typeof(Collider))]
public class CrossbowSensorRelay : MonoBehaviour
{
    // 中継先の CrossbowTrap（親階層から Awake でキャッシュ）
    private CrossbowTrap _trap;

    private void Awake()
    {
        _trap = GetComponentInParent<CrossbowTrap>();

        if (_trap == null)
        {
            Debug.LogError("CrossbowSensorRelay: 親階層に CrossbowTrap が見つかりません。SensorArea は CrossbowTrap の子に配置してください。", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        _trap?.OnSensorDetected(other);
    }

    // 設置した時点で既にエリア内にいた敵への対策。
    // アーム遅延中に OnTriggerEnter が弾かれた敵は再エンターしないため、Stay でも発動判定を中継する。
    // 注意：CharacterController 駆動の敵は Move() で動いたフレームしか Stay を発火しないが、
    // 本ゲームの敵は常時追跡移動するため実害はない。
    private void OnTriggerStay(Collider other)
    {
        _trap?.OnSensorDetected(other);
    }
}
