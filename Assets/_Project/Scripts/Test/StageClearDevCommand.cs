using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// 開発者向けのステージ即クリアコマンド。
/// 既定では B + H + U の同時押しで、未クリアのステージを1つだけクリア状態にする。
/// 押すたびに名前順で次のステージへ進む。
/// エディタでのみ入力を受け付け、ビルドでは Update ごと除外される。
/// </summary>
[DisallowMultipleComponent]
public sealed class StageClearDevCommand : MonoBehaviour
{
    private static StageClearDevCommand _instance;

#if UNITY_EDITOR
    [Header("Dev Command Keys")]
    // 3つとも押されている間だけ発火させる。通常操作で同時に押さない組み合わせを既定値にしている。
    [SerializeField] private Key _clearKey0 = Key.B;
    [SerializeField] private Key _clearKey1 = Key.H;
    [SerializeField] private Key _clearKey2 = Key.U;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        _instance = null;
    }

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (_instance != null)
        {
            return;
        }

        new GameObject(nameof(StageClearDevCommand))
            .AddComponent<StageClearDevCommand>();
    }
#endif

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

#if UNITY_EDITOR
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        KeyControl key0 = ResolveKey(keyboard, _clearKey0);
        KeyControl key1 = ResolveKey(keyboard, _clearKey1);
        KeyControl key2 = ResolveKey(keyboard, _clearKey2);

        if (key0 == null || key1 == null || key2 == null)
        {
            return;
        }

        // 3つとも押されていることが前提条件。
        if (!key0.isPressed || !key1.isPressed || !key2.isPressed)
        {
            return;
        }

        // 押しっぱなしで毎フレーム発火しないよう、「最後の1つが押された瞬間」だけを拾う。
        if (!key0.wasPressedThisFrame
            && !key1.wasPressedThisFrame
            && !key2.wasPressedThisFrame)
        {
            return;
        }

        ClearNextStage();
    }
#endif

    /// <summary>
    /// 未クリアのステージのうち、名前順で最も先頭のものを1つクリアする。
    /// </summary>
    private static void ClearNextStage()
    {
        StageEnemyClearController[] controllers =
            FindObjectsByType<StageEnemyClearController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        if (controllers.Length == 0)
        {
            Debug.Log(
                "[StageClearDevCommand] ステージクリア管理が見つかりませんでした。");
            return;
        }

        // 取得順は不定のため、StageClearSystem_1 → _2 → _3 の順に進むよう名前で並べ替える。
        Array.Sort(
            controllers,
            (left, right) => string.CompareOrdinal(left.name, right.name));

        foreach (StageEnemyClearController controller in controllers)
        {
            if (controller == null || controller.IsCleared)
            {
                continue;
            }

            controller.ForceClear();
            Debug.Log(
                "[StageClearDevCommand] 開発者コマンドで " +
                $"{controller.name} をクリアしました。",
                controller);
            return;
        }

        Debug.Log(
            "[StageClearDevCommand] 未クリアのステージはありません。");
    }

#if UNITY_EDITOR
    /// <summary>
    /// キー割り当てから <see cref="KeyControl"/> を取得する。
    /// Keyboard のインデクサは範囲外の値で例外を投げるため、事前に範囲を確認する。
    /// </summary>
    private static KeyControl ResolveKey(Keyboard keyboard, Key key)
    {
        // インデクサの実体は allKeys[(int)key - 1] なので、1 以上かつ要素数以内であること。
        int keyIndex = (int)key - 1;

        if (keyIndex < 0 || keyIndex >= keyboard.allKeys.Count)
        {
            return null;
        }

        return keyboard[key];
    }
#endif
}
