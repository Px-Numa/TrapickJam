using UnityEngine;
using UnityEngine.InputSystem;

public class DummyTrapHotbar : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TrapPlacementController _trapPlacementController;

    [Header("Dummy Trap Slots")]
    [SerializeField] private TrapDefinition[] _trapDefinitions;

    [Header("Input")]
    [SerializeField] private bool _inputEnabled = true;

    private int _selectedIndex = -1;

    public int SelectedIndex => _selectedIndex;
    public TrapDefinition SelectedTrapDefinition
    {
        get
        {
            if (_trapDefinitions == null)
            {
                return null;
            }

            if (_selectedIndex < 0 || _selectedIndex >= _trapDefinitions.Length)
            {
                return null;
            }

            return _trapDefinitions[_selectedIndex];
        }
    }
    
    private void Start()
    {
        SelectTrap(0);
    }

    private void Update()
    {
        if (!_inputEnabled)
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

        if (_trapDefinitions == null || _trapDefinitions.Length == 0)
        {
            Debug.LogWarning("TrapDefinitions are not assigned.");
            return;
        }

        if (index < 0 || index >= _trapDefinitions.Length)
        {
            return;
        }

        TrapDefinition trapDefinition = _trapDefinitions[index];

        if (trapDefinition == null)
        {
            Debug.LogWarning($"TrapDefinition at index {index} is not assigned.");
            return;
        }

        _selectedIndex = index;
        _trapPlacementController.SetSelectedTrapDefinition(trapDefinition);

        Debug.Log($"Selected trap: {trapDefinition.DisplayName}");
    }
}