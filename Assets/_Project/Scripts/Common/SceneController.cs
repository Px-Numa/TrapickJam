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
/// フェードの指示も行う。
/// </summary>
public class SceneController : MonoBehaviour
{
    [SerializeField] private GameObject _faderPrefab; //画面フェードを行うプレハブ。
    [SerializeField] private GameObject _bgmManagerPrefab;
    [SerializeField] private AudioClip _titleBgm;
    [SerializeField] private AudioClip _mainGameBgm;
    public static SceneController Instance { get; private set; }
    private bool _isTransitioning; // 画面遷移中(フェードアウト開始~フェードイン完了)かどうかを管理するフラグ
    private SceneFader _fader;
    private BGMManager _bgmManager;

    /// <summary>
    /// シーンのニックネームと実際のシーン名の対応。
    /// シーン名の変更をこのスクリプト内だけで済ませる。
    /// </summary>
    private static readonly Dictionary<SceneType, string> _sceneMap = new()
    {
        { SceneType.Title, "TitleTestScene" },
        { SceneType.MainGame, "ShindoTestScene" },
    };

    // シーンとそこで再生するBGMの対応(Awakeで構築)
    private Dictionary<SceneType, AudioClip> _bgmMap;
   
    private void Awake()
    {
        // シングルトン化
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Faderが存在しない場合はプレハブから生成
            if (SceneFader.Instance == null)
            {
                if(_faderPrefab != null)
                {
                    GameObject fade = Instantiate(_faderPrefab);
                    DontDestroyOnLoad(fade);
                    _fader = fade.GetComponentInChildren<SceneFader>();
                }
                else Debug.LogError("FadePrefabが設定されていません。", this);
                
            }
            // BGMManagerもプレハブから生成
            if (BGMManager.Instance == null)
            {
                if(_bgmManagerPrefab != null)
                {
                    GameObject bgm = Instantiate(_bgmManagerPrefab);
                    DontDestroyOnLoad(bgm);
                    _bgmManager = bgm.GetComponent<BGMManager>();
                }
                else Debug.LogError("BGMManagerが設定されていません。", this);
                
            }
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // シーンごとのBGMマップを構築
        _bgmMap = new Dictionary<SceneType, AudioClip>
        {
            { SceneType.Title, _titleBgm },
            { SceneType.MainGame, _mainGameBgm },
        };
    }

    private void Start()
    {
        // 現在のシーンをフェードインする
        StartCoroutine(InitialFadeIn());
    }

    /// <summary>
    /// 最初のシーン用のフェードイン処理
    /// </summary>
    private IEnumerator InitialFadeIn()
    {
        // 起動時に現在のシーンに対応する BGM を再生（存在すれば）
        var sceneType = GetSceneTypeByName(SceneManager.GetActiveScene().name);
        AudioClip clip = GetBgmClip(sceneType);

        yield return RunParallel(
            _fader.FadeInAsync(),
            clip != null ? _bgmManager.FadeInAsync(clip, _fader.DefaultFadeDuration) : null
        );
    }

    /// <summary>
    /// 外部から指定したシーンに切り替えるためのメソッド。
    /// </summary>
    public void GoTo(SceneType scene, float? fadeOutDuration=null, float? fadeInDuration=null)
    {
        if (_isTransitioning) return;
        if (!_sceneMap.TryGetValue(scene, out var sceneName))
        {
            Debug.LogError($"SceneController: {scene}という名前のシーンがありません。");
            return;
        }

        StartCoroutine(TransitionCoroutine(sceneName, scene, fadeOutDuration, fadeInDuration));
    }

    /// <summary>
    /// 一連の画面遷移処理を行うコルーチン。
    /// </summary>
    private IEnumerator TransitionCoroutine(string sceneName, SceneType sceneType, float? fadeOutDuration=null, float? fadeInDuration=null)
    {
        _isTransitioning = true; //画面遷移開始

        AudioClip nextBgm = GetBgmClip(sceneType);
        fadeOutDuration = fadeOutDuration ??_fader.DefaultFadeDuration;
        fadeInDuration = fadeInDuration ??_fader.DefaultFadeDuration;

        // 第一段階: 現在のシーンをフェードアウト
        yield return RunParallel(
            _fader.FadeOutAsync(),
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
        yield return RunParallel(
            _fader.FadeInAsync(),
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
    /// シーン名からSceneTypeを推定するヘルパー。
    /// マップに存在しない場合はnullを返す。
    /// </summary>
    private SceneType? GetSceneTypeByName(string sceneName)
    {
        foreach (var kv in _sceneMap)
        {
            if (kv.Value == sceneName) return kv.Key;
        }
        return null;
    }

    /// <summary>
    /// SceneTypeに対応するBGMを取り出す。
    /// 対応するものがなければnullを返す。
    /// </summary>
    private AudioClip GetBgmClip(SceneType? sceneType)
    {
        if (sceneType.HasValue && _bgmMap.TryGetValue(sceneType.Value, out AudioClip clip)) return clip;
        else return null;
    }
}

