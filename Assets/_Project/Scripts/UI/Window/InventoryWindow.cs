using UnityEngine;
using System;
using DG.Tweening;

public class InventoryWindow: UIWindowBase
{
    [SerializeField] private TrapPlacementController _trapPlacementController;
    [SerializeField] private GameObject _inventoryDisplay;

    /// <summary>
    /// Eキーによる開閉が有効か？
    /// </summary>
    public bool InputEnabled { get; set; } = true;
    /// <summary>
    /// インベントリの開閉状態が切り替わったときに発火
    /// </summary>
    public event Action OpenChanged;
    
    public override bool Open()
    {
        if(base.Open())
        {
            TimeController.Pause();
            if (_trapPlacementController != null) _trapPlacementController.SetInputEnabled(false);
            OpenChanged?.Invoke();
            _inventoryDisplay.transform.DOLocalMove(new Vector3(0, 0, 0), 0.1f).SetUpdate(true);
            return true;
        }
        else return false;
    }

    public override bool Close()
    {
        if(base.Close())
        {
            TimeController.Resume();
            if (_trapPlacementController != null) _trapPlacementController.SetInputEnabled(true);
            OpenChanged?.Invoke();
            _inventoryDisplay.transform.DOLocalMove(new Vector3(0, 1000, 0), 0.2f).SetUpdate(true);
            return true;
        }
        else return false;
    }

    public void SetInventoryInteractionEnabled(bool enabled)
    {
        if (_rootObject == null) return;

        CanvasGroup canvasGroup = _rootObject.GetComponent<CanvasGroup>();

        if (canvasGroup == null)
        {
            canvasGroup = _rootObject.AddComponent<CanvasGroup>();
        }

        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }
}
