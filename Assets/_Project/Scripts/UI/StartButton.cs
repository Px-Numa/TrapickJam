using UnityEngine;

public class StartButton : MonoBehaviour
{
    public void OnClick()
    {
        SceneController.Instance.GoTo(SceneType.MainGame);
    }
}
