using UnityEngine;

[DisallowMultipleComponent]
public sealed class DoorAnimationEventRelay : MonoBehaviour
{
    [SerializeField]
    private StageEnemyClearController _stageClearController;

    public void HandleDoorOpeningFinished()
    {
        if (_stageClearController == null)
        {
            Debug.LogError(
                "[DoorAnimationEventRelay] " +
                "StageEnemyClearControllerが設定されていません。",
                this);
            return;
        }

        _stageClearController.CompleteDoorOpening();
    }
}