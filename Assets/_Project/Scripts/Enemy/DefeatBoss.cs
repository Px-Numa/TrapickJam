using UnityEngine;

public class DefeatBoss : MonoBehaviour
{
    [SerializeField] private EnemyController _boss;
    [SerializeField] private UIWindowManager _uiManager;
    [SerializeField] private ResultWindow _resultWindow;
    
    private void Awake()
    {
        _boss.OnDied += Defeat;
    }

    private void OnDestroy()
    {
        _boss.OnDied -= Defeat;
    }
    
    private void Defeat()
    {
        if (!_resultWindow.IsOpen)
        {
            _uiManager.OpenWindow(_resultWindow);
        }
        else return;
    }
}
