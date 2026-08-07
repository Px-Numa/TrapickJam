using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// 展示用に全種類の罠を最大スタックまで補充する隠しコマンド。
/// 上、上、下、下、左、右、左、右、A、B の順に入力すると発動する。
/// </summary>
[DisallowMultipleComponent]
public sealed class ExhibitionInventoryCommand : MonoBehaviour
{
    private static readonly Key[] CommandSequence =
    {
        Key.UpArrow,
        Key.UpArrow,
        Key.DownArrow,
        Key.DownArrow,
        Key.LeftArrow,
        Key.RightArrow,
        Key.LeftArrow,
        Key.RightArrow,
        Key.A,
        Key.B
    };

    private const float InputTimeoutSeconds = 3f;
    private static ExhibitionInventoryCommand _instance;

    private int _nextKeyIndex;
    private float _lastInputTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (_instance != null)
        {
            return;
        }

        new GameObject(nameof(ExhibitionInventoryCommand))
            .AddComponent<ExhibitionInventoryCommand>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        if (_nextKeyIndex > 0 &&
            Time.unscaledTime - _lastInputTime > InputTimeoutSeconds)
        {
            _nextKeyIndex = 0;
        }

        if (!keyboard.anyKey.wasPressedThisFrame)
        {
            return;
        }

        foreach (KeyControl key in keyboard.allKeys)
        {
            if (!key.wasPressedThisFrame)
            {
                continue;
            }

            AcceptKey(key.keyCode);
            return;
        }
    }

    private void AcceptKey(Key pressedKey)
    {
        _lastInputTime = Time.unscaledTime;

        if (pressedKey == CommandSequence[_nextKeyIndex])
        {
            _nextKeyIndex++;

            if (_nextKeyIndex >= CommandSequence.Length)
            {
                _nextKeyIndex = 0;
                FillInventory();
            }

            return;
        }

        _nextKeyIndex = pressedKey == CommandSequence[0] ? 1 : 0;
    }

    private static void FillInventory()
    {
        InventoryModelProvider provider =
            FindFirstObjectByType<InventoryModelProvider>(
                FindObjectsInactive.Include);
        InventoryModel inventory = provider != null ? provider.Model : null;

        if (inventory == null)
        {
            Debug.LogWarning(
                "[ExhibitionInventoryCommand] インベントリが見つかりませんでした。");
            return;
        }

        int filledCount = inventory.FillExhibitionInventory();

        if (filledCount <= 0)
        {
            Debug.LogWarning(
                "[ExhibitionInventoryCommand] 展示用トラップカタログが空です。");
            return;
        }

        IhoneHint.Show(
            $"展示用コマンド！\n全{filledCount}種類のトラップを20個ずつ補充したよ！");
        Debug.Log(
            $"[ExhibitionInventoryCommand] 全{filledCount}種類の罠を20個ずつ補充しました。" +
            "（最大スタックが20未満の罠は上限まで）");
    }
}
