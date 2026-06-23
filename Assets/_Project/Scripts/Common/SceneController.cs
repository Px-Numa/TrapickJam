using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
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
/// Sceneの切り替えを制御するシングルトンコンポーネント。
/// </summary>
public class SceneController : MonoBehaviour
{
    [SerializeField] private GameObject _faderPrefab; //フェードを行うプレハブ。
    public static SceneController Instance { get; private set; }
    private bool _isTransitioning; // フェード中や遷移中かどうかを管理するフラグ
    /// <summary>
    /// SceneFaderの参照。SceneControllerはAwakeで自動取得する。
    /// </summary>
    public SceneFader Fader { get; private set; }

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
        // シングルトン化
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Fader が存在しない場合はプレハブから生成
            if (SceneFader.Instance == null)
            {
                var go = Instantiate(_faderPrefab);
                DontDestroyOnLoad(go);
            }
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // SceneFader を探す。存在しなければ自動生成する
        Fader = SceneFader.Instance;
        if (Fader == null)
        {
            var faderGo = new GameObject("SceneFader");
            Fader = faderGo.AddComponent<SceneFader>();
            // CanvasGroup が必要なので追加（SceneFader の RequireComponent により自動追加される）
        }
    }

    private void Start()
    {
        // 起動時は現在のシーンをフェードインする
        if (Fader != null)
        {
            StartCoroutine(InitialFadeIn());
        }
    }

    /// <summary>
    /// 最初のシーン用のフェードイン処理
    /// </summary>
    private IEnumerator InitialFadeIn()
    {
        // 起動直後にフェードイン（Fader が既に alpha=1 にしてある前提）
        yield return Fader.FadeInAsync();
    }

    /// <summary>
    /// 外部から指定したシーンに切り替えるためのメソッド。
    /// </summary>
    public void GoTo(SceneType scene)
    {
        if (_isTransitioning) return;
        if (!_sceneMap.TryGetValue(scene, out var sceneName))
        {
            Debug.LogError($"SceneController: Unknown scene mapping for {scene}");
            return;
        }

        StartCoroutine(TransitionCoroutine(sceneName));
    }

    /// <summary>
    /// 一連の画面遷移処理を行うコルーチン。
    /// </summary>
    private IEnumerator TransitionCoroutine(string sceneName)
    {
        _isTransitioning = true; //画面遷移開始

        // 第一段階: 現在のシーンをフェードアウト
        if (Fader != null)
        {
            yield return Fader.FadeOutAsync();
        }

        // 第二段階: 非同期でシーンを読み込む
        var asyncOp = SceneManager.LoadSceneAsync(sceneName);
        // シーンがアクティブになるまで待つ
        // ここでロード画面を導入するか？
        while (!asyncOp.isDone)
        {
            yield return null;
        }

        // 第三段階: シーン読み込み完了後にフェードイン
        if (Fader != null)
        {
            yield return Fader.FadeInAsync();
        }

        _isTransitioning = false; //画面遷移完了
    }
}

