using UnityEngine;
using UnityEngine.InputSystem;

public class DummyTrapHotbar : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TrapPlacementController _trapPlacementController;

    [Header("Dummy Trap Slots")]
    [SerializeField] private TrapInstance[] _trapInstances;

    [Header("Input")]
    [SerializeField] private bool _inputEnabled = true;

    private int _selectedIndex = -1;

    public int SelectedIndex => _selectedIndex;
    public TrapInstance SelectedTrapInstance
    {
        get
        {
            if (_trapInstances == null)
            {
                return null;
            }

            if (_selectedIndex < 0 || _selectedIndex >= _trapInstances.Length)
            {
                return null;
            }

            return _trapInstances[_selectedIndex];
        }
    }
    
    private void Start()
    {
        SelectTrap(0);
    }

    private void Update()
    {
        if (!_inputEnabled || GameplayLock.IsLocked)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        if (keyboard.digit1Key.wasPressedThisFrame)
        {
            SelectTrap(0);
        }

        if (keyboard.digit2Key.wasPressedThisFrame)
        {
            SelectTrap(1);
        }

        if (keyboard.digit3Key.wasPressedThisFrame)
        {
            SelectTrap(2);
        }

        if (keyboard.digit4Key.wasPressedThisFrame)
        {
            SelectTrap(3);
        }

        if (keyboard.digit5Key.wasPressedThisFrame)
        {
            SelectTrap(4);
        }
    }

    private void SelectTrap(int index)
    {
        if (_trapPlacementController == null)
        {
            Debug.LogWarning("TrapPlacementController is not assigned.");
            return;
        }

        if (_trapInstances == null || _trapInstances.Length == 0)
        {
            Debug.LogWarning("[DummyTrapHotbar] トラップが設定されていません。");
            return;
        }

        if (index < 0 || index >= _trapInstances.Length)
        {
            return;
        }

        TrapInstance trapInstance = _trapInstances[index];

        if (trapInstance == null)
        {
            Debug.LogWarning($"[DummyTrapHotbar] インデックス {index} のトラップが設定されていません。");
            return;
        }

        _selectedIndex = index;
        _trapPlacementController.SetSelectedTrap(trapInstance);

        Debug.Log($"[DummyTrapHotbar] 選択されたトラップ: {trapInstance.DisplayName}");
    }
}
