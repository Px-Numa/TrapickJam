using UnityEngine;

[DisallowMultipleComponent]
public sealed class DoorAnimationEventRelay : MonoBehaviour
{
    [SerializeField]
    private StageEnemyClearController _stageClearController;
    private bool _ignoreMissingStageClearController;

    public void IgnoreStageClearNotification()
    {
        _ignoreMissingStageClearController = true;
    }

    public void HandleDoorOpeningFinished()
    {
        if (_stageClearController == null)
        {
            if (_ignoreMissingStageClearController)
            {
                return;
            }

            Debug.LogError(
                "[DoorAnimationEventRelay] " +
                "StageEnemyClearControllerが設定されていません。",
                this);
            return;
        }

        _stageClearController.CompleteDoorOpening();
    }
}
