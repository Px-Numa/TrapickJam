using UnityEngine;

public class StartButton : MonoBehaviour
{
    [SerializeField] private string sceneName;
    [SerializeField] private SceneFader sceneFader;

    public void OnClick()
    {
        if (sceneFader != null && !string.IsNullOrEmpty(sceneName))
        {
            sceneFader.FadeOutAndLoadScene(sceneName);
        }
    }
}
