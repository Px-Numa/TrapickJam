using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// 開発者向けのチュートリアル即クリアコマンド。
/// 既定では Y + G + V の同時押しで <see cref="TutorialController.SkipToComplete"/> を呼ぶ。
/// エディタでのみ入力を受け付け、ビルドでは Update ごと除外される。
/// </summary>
[DisallowMultipleComponent]
public sealed class TutorialSkipDevCommand : MonoBehaviour
{
#if UNITY_EDITOR
    [Header("Dev Command Keys")]
    // 3つとも押されている間だけ発火させる。通常操作で同時に押さない組み合わせを既定値にしている。
    [SerializeField] private Key _skipKey0 = Key.Y;
    [SerializeField] private Key _skipKey1 = Key.G;
    [SerializeField] private Key _skipKey2 = Key.V;
#endif

    [Header("Scene References")]
    // 通常は TutorialSceneBootstrap から Configure() で渡される。
    // 手動でシーンに置いた場合に備えて Inspector からも設定できるようにしている。
    [SerializeField] private TutorialController _controller;

    /// <summary>
    /// 実行時に生成された <see cref="TutorialController"/> を紐づける。
    /// </summary>
    public void Configure(TutorialController controller)
    {
        _controller = controller;
    }

    private void Start()
    {
        // Bootstrap 経由でない配置でも動くように、未設定のときだけ一度探索する。
        // 毎フレームの探索は行わないので、ホットパスの負荷にはならない。
        if (_controller == null)
        {
            _controller = FindFirstObjectByType<TutorialController>();
        }
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (_controller == null)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        KeyControl key0 = ResolveKey(keyboard, _skipKey0);
        KeyControl key1 = ResolveKey(keyboard, _skipKey1);
        KeyControl key2 = ResolveKey(keyboard, _skipKey2);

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

        _controller.SkipToComplete();
    }
#endif

#if UNITY_EDITOR
    /// <summary>
    /// キー割り当てから <see cref="KeyControl"/> を取得する。
    /// Keyboard のインデクサは範囲外の値で例外を投げるため、事前に範囲を確認する。
    /// 未割り当て（<see cref="Key.None"/>）や実キーに対応しない値の場合は null を返し、
    /// 呼び出し側で発火を止める。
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
