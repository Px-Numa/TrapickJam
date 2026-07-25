/// <summary>
/// プレイヤー発見時に、行動開始前の短い停止を要求する敵Behaviour。
/// </summary>
public interface IDiscoveryPauseBehaviour
{
    float DiscoveryPauseDuration { get; }

    void DoDiscoveryPause();
}
