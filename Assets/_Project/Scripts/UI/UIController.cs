using UnityEngine;

public class UIController: MonoBehaviour
{
    private void Awake()
    {
        if (GetComponent<MiniMapDisplay>() == null)
        {
            gameObject.AddComponent<MiniMapDisplay>();
        }
    }
}
