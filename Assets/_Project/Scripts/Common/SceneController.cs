using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// 外部からシーンを指定するときのシーンのニックネーム群
/// </summary>
public enum SceneType
{
    Title,
    MainGame,
}

/// <summary>
/// Sceneの切り替えを行うコンポーネント。
/// シングルトン。
/// </summary>
public class SceneController : MonoBehaviour
{
    public static SceneController Instance { get; private set; }

    /// <summary>
    /// シーンのニックネームと実際のシーン名の対応。
    /// </summary>
    private static readonly Dictionary<SceneType, string> _sceneMap = new()
    {
        { SceneType.Title, "TitleTestScene" },
        { SceneType.MainGame, "ShindoTestScene" },
    };
   
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 指定したシーンに切り替える。
    /// </summary>
    public void GoTo(SceneType scene)
    {
        LoadScene(_sceneMap[scene]);
    }

    private void LoadScene(string sceneName)
    {
        SceneManager.LoadScene(sceneName);
    }
}

