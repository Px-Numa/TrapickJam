using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using System;

/// <summary>
/// Sceneの切り替えを制御するシングルトンコンポーネント。
/// フェードの指示も行う。
/// </summary>
public class SceneController : MonoBehaviour
{
    [SerializeField] private GameObject _faderPrefab; //画面フェードを行うプレハブ。
    [SerializeField] private GameObject _bgmManagerPrefab;
    public static SceneController Instance { get; private set; }
    private bool _isTransitioning; // 画面遷移中(フェードアウト開始~フェードイン完了)かどうかを管理するフラグ
    private SceneFader _fader;
    private BGMManager _bgmManager;
    /// <summary>
    /// Inspectorで編集するシーン定義一覧。
    /// ここにSceneType/SceneName/BGM をまとめて登録する。
    /// </summary>
    [SerializeField] private List<SceneDefinition> _sceneDefinitions = new List<SceneDefinition>();
    private Dictionary<SceneType, SceneDefinition> _sceneDefinitionByType = new Dictionary<SceneType, SceneDefinition>();
    private Dictionary<string, SceneDefinition> _sceneDefinitionByName = new Dictionary<string, SceneDefinition>(StringComparer.Ordinal);

    // シーンとそこで再生するBGMの対応(Awakeで構築)
    private Dictionary<SceneType, AudioClip> _bgmMap;
   
    private void Awake()
    {
        // シングルトン化
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureFader();
        EnsureBgmManager();
        BuildLookupTables();
    }

    private void Start()
    {
        // 現在のシーンをフェードインする
        StartCoroutine(InitialFadeIn());
    }

    /// <summary>
    /// SceneFader の参照を確保する。
    /// 既にシーン内に存在する場合はそれを使い、存在しなければprefabから生成する。
    /// </summary>
    private void EnsureFader()
    {
        if (SceneFader.Instance != null)
        {
            _fader = SceneFader.Instance;
            return;
        }

        if (_faderPrefab == null)
        {
            Debug.LogError("SceneController: _faderPrefab が設定されていません。", this);
            return;
        }

        GameObject faderObject = Instantiate(_faderPrefab);
        DontDestroyOnLoad(faderObject);
        _fader = faderObject.GetComponentInChildren<SceneFader>();

        if (_fader == null)
        {
            Debug.LogError("SceneController: _faderPrefab から SceneFader を取得できませんでした。", this);
        }
    }

    /// <summary>
    /// BGMManager の参照を確保する。
    /// 既に存在する場合はそれを使い、存在しなければprefabから生成する。
    /// </summary>
    private void EnsureBgmManager()
    {
        if (BGMManager.Instance != null)
        {
            _bgmManager = BGMManager.Instance;
            return;
        }

        if (_bgmManagerPrefab == null)
        {
            Debug.LogError("SceneController: _bgmManagerPrefab が設定されていません。", this);
            return;
        }

        GameObject bgmObject = Instantiate(_bgmManagerPrefab);
        DontDestroyOnLoad(bgmObject);
        _bgmManager = bgmObject.GetComponent<BGMManager>();

        if (_bgmManager == null)
        {
            Debug.LogError("SceneController: _bgmManagerPrefab から BGMManager を取得できませんでした。", this);
        }
    }

    /// <summary>
    /// _sceneDefinitionsから、実行時検索用の辞書を構築する。
    /// </summary>
    private void BuildLookupTables()
    {
        _sceneDefinitionByType.Clear();
        _sceneDefinitionByName.Clear();

        for (int i = 0; i < _sceneDefinitions.Count; i++)
        {
            SceneDefinition definition = _sceneDefinitions[i];

            // 不正な値になっていないかどうかを検証
            if (definition == null)
            {
                Debug.LogWarning("SceneController: _sceneDefinitions に null が含まれています。", this);
                continue;
            }

            if (string.IsNullOrWhiteSpace(definition.SceneName))
            {
                Debug.LogWarning($"SceneController: SceneType '{definition.SceneType}' の SceneName が空です。", this);
                continue;
            }

            if (_sceneDefinitionByType.ContainsKey(definition.SceneType))
            {
                Debug.LogError($"SceneController: SceneType '{definition.SceneType}' が重複しています。", this);
                continue;
            }

            if (_sceneDefinitionByName.ContainsKey(definition.SceneName))
            {
                Debug.LogError($"SceneController: SceneName '{definition.SceneName}' が重複しています。", this);
                continue;
            }

            _sceneDefinitionByType.Add(definition.SceneType, definition);
            _sceneDefinitionByName.Add(definition.SceneName, definition);
        }
    }


    /// <summary>
    /// 最初のシーン用のフェードイン処理
    /// </summary>
    private IEnumerator InitialFadeIn()
    {
        // 起動時に現在のシーンに対応する BGM を再生（存在すれば）
        SceneDefinition currentSceneDefinition;
        bool hasDefinition = TryGetDefinitionBySceneName(SceneManager.GetActiveScene().name, out currentSceneDefinition);
        AudioClip initialBgm = hasDefinition ? currentSceneDefinition.Bgm : null;

        yield return RunParallel(
            _fader.FadeInAsync(),
            initialBgm != null ? _bgmManager.FadeInAsync(initialBgm, _fader.DefaultFadeDuration) : null
        );
    }

    /// <summary>
    /// 外部から指定したシーンに切り替えるためのメソッド。
    /// </summary>
    public void GoTo(SceneType sceneType, float? fadeOutDuration=null, float? fadeInDuration=null)
    {
        if (_isTransitioning) return;
        SceneDefinition targetDefinition;
        if (!TryGetDefinitionBySceneType(sceneType, out targetDefinition))
        {
            Debug.LogError($"SceneController: {sceneType} に対応するシーン定義がありません。", this);
            return;
        }

        StartCoroutine(TransitionCoroutine(
            targetDefinition.SceneName,
            targetDefinition.Bgm,
            fadeOutDuration,
            fadeInDuration));
    }

    public void GoToScene(string sceneName, float? fadeOutDuration=null, float? fadeInDuration=null)
    {
        if (_isTransitioning) return;
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("SceneController: 遷移先のシーン名が空です。", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                $"SceneController: シーン '{sceneName}' を読み込めません。Build Settingsを確認してください。",
                this);
            return;
        }

        AudioClip nextBgm = TryGetDefinitionBySceneName(sceneName, out SceneDefinition definition)
            ? definition.Bgm
            : null;

        StartCoroutine(TransitionCoroutine(
            sceneName,
            nextBgm,
            fadeOutDuration,
            fadeInDuration));
    }

    /// <summary>
    /// 一連の画面遷移処理を行うコルーチン。
    /// </summary>
    private IEnumerator TransitionCoroutine(
        string sceneName,
        AudioClip nextBgm,
        float? fadeOutDuration=null,
        float? fadeInDuration=null)
    {
        _isTransitioning = true; //画面遷移開始

        
        fadeOutDuration = fadeOutDuration ??_fader.DefaultFadeDuration;
        fadeInDuration = fadeInDuration ??_fader.DefaultFadeDuration;

        // 第一段階: 現在のシーンをフェードアウト
        yield return RunParallel(
            _fader.FadeOutAsync(fadeOutDuration),
            _bgmManager.FadeOutAsync(fadeOutDuration)
        );

        // 第二段階: 非同期でシーンを読み込む
        var asyncOp = SceneManager.LoadSceneAsync(sceneName);
        // シーンがアクティブになるまで待つ
        // ここでロード画面を導入するか？
        while (!asyncOp.isDone)
        {
            yield return null;
        }

        // 第三段階: シーン読み込み完了後にフェードイン
        TimeController.Reset();
        yield return RunParallel(
            _fader.FadeInAsync(fadeInDuration),
            nextBgm != null ? BGMManager.Instance.FadeInAsync(nextBgm, fadeInDuration) : null
        );

        _isTransitioning = false; //画面遷移完了
    }

    /// <summary>
    /// 複数のコルーチンを受け取り、同時に走らせ、全部終わるまで待つ。
    /// </summary>
    private IEnumerator RunParallel(params IEnumerator[] routines)
    {
        if (routines == null || routines.Length == 0) yield break; //コルーチンがなければ終了

        bool[] finished = new bool[routines.Length]; //各コルーチンの終了状態を示す配列

        for (int i = 0; i < routines.Length; i++) //全コルーチンを走らせる
        {
            if (routines[i] == null)
            {
                finished[i] = true;
                continue;
            }

            int index = i;
            StartCoroutine(RunAndSignal(routines[index], index, finished));
        }

        yield return new WaitUntil(() => AreAllFinished(finished)); //全コルーチンが終了するまで待機
    }

    /// <summary>
    /// 指定したコルーチンの終了時に、完了フラグを立てる。
    /// </summary>
    private IEnumerator RunAndSignal(IEnumerator routine, int index, bool[] finished)
    {
        yield return routine;
        finished[index] = true;
    }

    /// <summary>
    /// 全ての完了フラグが立っているかを調べる。
    /// </summary>
    private static bool AreAllFinished(bool[] finished)
    {
        for (int i = 0; i < finished.Length; i++)
        {
            if (!finished[i]) return false;
        }
        return true;
    }

    /// <summary>
    /// 実際のシーン名から対応するSceneDefinitionを見つける。
    /// 見つからない場合はfalseを返す。
    /// </summary>
    private bool TryGetDefinitionBySceneName(string sceneName, out SceneDefinition definition)
    {
        return _sceneDefinitionByName.TryGetValue(sceneName, out definition);
    }

    /// <summary>
    /// SceneTypeから対応するSceneDefinitionを見つける。
    /// 見つからない場合はfalseを返す。
    /// </summary>
    private bool TryGetDefinitionBySceneType(SceneType sceneType, out SceneDefinition definition)
    {
        return _sceneDefinitionByType.TryGetValue(sceneType, out definition);
    }
}
