using UnityEngine;

/// <summary>
/// メタルスライム固有の状態構成を提供するController。
/// HP、被弾、属性、吹き飛ばしなどの共通機能はEnemyControllerを継承する。
/// </summary>
[RequireComponent(typeof(MetalSlimeBehaviour))]
public sealed class MetalSlimeController : EnemyController
{
    public MetalSlimeFleeState FleeState { get; private set; }
    private MetalSlimeBehaviour _metalBehaviour;

    public bool CanStartFlee()
    {
        return _metalBehaviour != null &&
            _metalBehaviour.CanBeDiscovered();
    }

    public override bool IsActivationTargetInRange()
    {
        return CanStartFlee();
    }

    protected override void CreateStates()
    {
        // メタルスライムは通路中央を基準に逃走するため、
        // Prefab や配置シーンの設定に関係なく散歩を無効にする。
        EnemyPatrol patrol = GetComponent<EnemyPatrol>();

        if (patrol != null)
        {
            patrol.enabled = false;
        }

        base.CreateStates();

        _metalBehaviour =
            GetComponent<MetalSlimeBehaviour>();

        FleeState = new MetalSlimeFleeState(
            this,
            _metalBehaviour
        );
    }
}
