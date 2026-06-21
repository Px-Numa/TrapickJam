using UnityEngine;

public class StartButton : MonoBehaviour
{
    [SerializeField] private SceneFader _sceneFader;

    public void OnClick()
    {
        if (_sceneFader != null)
        {
            _sceneFader.FadeOutAndLoadScene(SceneType.MainGame);
        }
    }
}
