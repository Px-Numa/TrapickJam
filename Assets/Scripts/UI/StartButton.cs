using UnityEngine;

public class StartButton : MonoBehaviour
{
    [SerializeField] private string _sceneName;
    [SerializeField] private SceneFader _sceneFader;

    public void OnClick()
    {
        if (_sceneFader != null && !string.IsNullOrEmpty(_sceneName))
        {
            _sceneFader.FadeOutAndLoadScene(_sceneName);
        }
    }
}
