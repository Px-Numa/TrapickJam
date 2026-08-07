using UnityEngine;

public class UIButtonSceneTransitioner : MonoBehaviour
{
    [SerializeField] private SceneType _sceneType;
    [SerializeField] private bool _useFadeOutDuration = false;
    [SerializeField] private float _fadeOutDuration = 0; // _useFadeOutDurationがtrueの時のみ有効
    [SerializeField] private bool _useFadeInDuration = false;
    [SerializeField] private float _fadeInDuration = 0; // _useFadeInDurationがtrueの時のみ有効
    
    public void OnClick()
    {
        float? resolvedFadeOutDuration = null;
        float? resolvedFadeInDuration = null;
        if(_useFadeOutDuration) resolvedFadeOutDuration = _fadeOutDuration;
        if(_useFadeInDuration)  resolvedFadeInDuration  = _fadeInDuration;

        if (_sceneType == SceneType.Title)
        {
            RespawnSession.ClearCheckpoint();
        }

        if (_sceneType == SceneType.MainGame
            && RespawnSession.TryGetRequestedRespawnSceneName(out string respawnSceneName))
        {
            SceneController.Instance.GoToScene(
                respawnSceneName,
                fadeOutDuration: resolvedFadeOutDuration,
                fadeInDuration: resolvedFadeInDuration);
            return;
        }

        SceneController.Instance.GoTo(_sceneType, fadeOutDuration: resolvedFadeOutDuration, fadeInDuration: resolvedFadeInDuration);
    }
}
