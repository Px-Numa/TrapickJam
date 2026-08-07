using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// UIへの入力処理を一元管理するクラス。
/// このコンポーネントは常にアクティブなGameObjectへアタッチすることを前提とする。
/// </summary>
public class UIWindowInputController : MonoBehaviour
{
    /// <summary>
    /// UIスタックを管理するUIManagerへの参照。
    /// </summary>
    [SerializeField] private UIWindowManager _uiManager;

    [Header("Sounds")]
    [SerializeField] private AudioClip _pauseOpenSound;
    [SerializeField] private AudioClip _inventoryOpenSound;
    [SerializeField] private AudioClip _inventoryCloseSound;
    [SerializeField, Range(0f, 3f)] private float _soundVolume = 0.9f;

    private const string PauseOpenSoundGuid = "5762f0cd7daf8b64e8b60b1ce4fb258a";
    private const string InventoryOpenSoundGuid = "767de203c1c19b74caa3edee735a0a0b";
    private const string InventoryCloseSoundGuid = "3dad4fdcfd8a1a14b9816de5f52d2323";

    [Header("制御対象のUI")]
    [SerializeField] private InventoryWindow _inventoryWindow; //インベントリ画面
    [SerializeField] private PauseMenuWindow _pauseMenuWindow; //ポーズ画面
    [SerializeField] private ResultWindow _resultWindow; //リザルト画面

    /// <summary>
    /// 毎フレーム入力を監視する。
    /// </summary>
    private void Awake()
    {
        EnsureAudioClips();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null) return;

        HandleInventoryInput(keyboard);
        HandlePauseInput(keyboard);
#if UNITY_EDITOR
        HandleResultInput(keyboard);
#endif
    }

    /// <summary>
    /// インベントリ画面に対する入力を処理する。
    /// </summary>
    private void HandleInventoryInput(Keyboard keyboard)
    {
        if (!keyboard.eKey.wasPressedThisFrame) return;
        if (GameplayLock.IsLocked) return;

        // 他のウィンドウが最前面にあるなら開けない
        if (_uiManager.CurrentWindow != null && !_uiManager.IsTopWindow(_inventoryWindow)) return;
        // 入力が無効になってれば開けない
        if (!_inventoryWindow.InputEnabled) return;

        if (_inventoryWindow.IsOpen)
        {
            if (_uiManager.CloseWindow(_inventoryWindow))
            {
                PlaySound(_inventoryCloseSound);
            }
        }
        else
        {
            if (_uiManager.OpenWindow(_inventoryWindow))
            {
                PlaySound(_inventoryOpenSound);
            }
        }
    }

    /// <summary>
    /// ポーズ画面に対する入力を処理する。
    /// </summary>
    private void HandlePauseInput(Keyboard keyboard)
    {
        if (!keyboard.escapeKey.wasPressedThisFrame) return;
        if (_resultWindow.IsOpen) return; //リザルト画面が開いている時は開けない

        if (_pauseMenuWindow.IsOpen)
        {
            _uiManager.CloseWindow(_pauseMenuWindow);
        }
        else
        {
            if (_uiManager.OpenWindow(_pauseMenuWindow))
            {
                PlaySound(_pauseOpenSound);
            }
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// (デバッグ用)ゲームクリアにしてリザルト画面を表示する。
    /// </summary>
    private void HandleResultInput(Keyboard keyboard)
    {
        if (!keyboard.lKey.wasPressedThisFrame) return;

        if (!_resultWindow.IsOpen)
        {
            _uiManager.OpenWindow(_resultWindow);
        }
        else return;
    }
#endif

    private void PlaySound(AudioClip clip)
    {
        if (clip == null || _soundVolume <= 0f)
        {
            return;
        }

        GameObject audioObject = new GameObject($"UIWindowAudio_{clip.name}");
        AudioSource source = audioObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 0f;
        source.playOnAwake = false;

        float remainingVolume = _soundVolume;
        while (remainingVolume > 0f)
        {
            float layerVolume = Mathf.Min(remainingVolume, 1f);
            source.PlayOneShot(clip, layerVolume);
            remainingVolume -= layerVolume;
        }

        Destroy(audioObject, clip.length + 0.1f);
    }

    private void EnsureAudioClips()
    {
#if UNITY_EDITOR
        if (_pauseOpenSound == null)
        {
            _pauseOpenSound = LoadAudioClipByGuid(PauseOpenSoundGuid);
        }

        if (_inventoryOpenSound == null)
        {
            _inventoryOpenSound = LoadAudioClipByGuid(InventoryOpenSoundGuid);
        }

        if (_inventoryCloseSound == null)
        {
            _inventoryCloseSound = LoadAudioClipByGuid(InventoryCloseSoundGuid);
        }
#endif
    }

#if UNITY_EDITOR
    private static AudioClip LoadAudioClipByGuid(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path)
            ? null
            : AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
#endif
}
