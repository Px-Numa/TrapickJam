using UnityEngine;
using UnityEngine.InputSystem;

public class GameClearEvent : MonoBehaviour
{
    void Start()
    {
        
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.lKey.wasPressedThisFrame)
        {
            Debug.Log("ゲームクリア");
        }
    }
}
