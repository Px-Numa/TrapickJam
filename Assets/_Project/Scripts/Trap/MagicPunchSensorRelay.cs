using UnityEngine;

// SensorArea 子のTriggerイベントを親のMagicPunchTrapへ中継する。
// 設置ディレイ（アーミング）の発動ゲートは、この中継側で担う。
// 中継は OnSensorDetected をメソッド直接呼び出ししているため、本体を無効化しても
// 発動は止まらない。必ず中継側（このクラス）を無効化すること（CrossbowSensorRelay と同じ理由）。
public sealed class MagicPunchSensorRelay : MonoBehaviour, ITrapArmingTarget
{
    [SerializeField] private MagicPunchTrap _owner;
    private bool _isArmed = true;

    private void Awake()
    {
        if (_owner == null)
        {
            _owner = GetComponentInParent<MagicPunchTrap>();
        }
    }

    // 設置ディレイ中の発動を止める。
    public void SetTrapArmed(bool armed)
    {
        _isArmed = armed;
        enabled = armed;
    }

    // 意図的に何もしない。実体化時の居座り敵チェックは本体 HalfExtents の OverlapBox で行われるが、
    // MagicPunch の判定領域は本体ではなく前方の SensorArea であるため、本体範囲の敵で発動させると
    // 監視レーン外の敵まで撃つ誤爆になる。再有効化さえすれば、既にレーン内にいる敵は下の
    // OnTriggerStay が次の物理ステップで拾う（CrossbowSensorRelay と同じ方針）。
    public void ForceActivateForOverlappingEnemy(Collider enemyCollider)
    {
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_isArmed) return;

        _owner?.OnSensorDetected(other);
    }

    // 設置ディレイ明けに再有効化された時点で既にエリア内にいた敵への対策。
    // 無効化中に OnTriggerEnter が飛んでこなかった敵は再エンターしないため、Stay でも中継する。
    // 本体側は _hasFired で二重発動を防ぐ。
    private void OnTriggerStay(Collider other)
    {
        if (!_isArmed) return;

        _owner?.OnSensorDetected(other);
    }
}
