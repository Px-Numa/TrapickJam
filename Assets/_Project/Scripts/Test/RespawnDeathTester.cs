using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerHealth))]
public sealed class RespawnDeathTester : MonoBehaviour
{
    private const int DebugDamage = 20;

    private PlayerHealth _playerHealth;

    private void Awake()
    {
        _playerHealth = GetComponent<PlayerHealth>();
    }

#if UNITY_EDITOR
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null || !keyboard.oKey.wasPressedThisFrame)
        {
            return;
        }

        _playerHealth.TakeDamage(DebugDamage);
    }
#endif
}
