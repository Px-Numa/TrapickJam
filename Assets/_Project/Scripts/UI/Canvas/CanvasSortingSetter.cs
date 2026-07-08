using UnityEngine;

/// <summary>
/// キャンバスの描画順序をセットするコンポーネント
/// </summary>
[RequireComponent(typeof(Canvas))]
public sealed class CanvasSortingSetter : MonoBehaviour
{
    [SerializeField] private CanvasLayer _canvasLayer;

    private void Awake()
    {
        Canvas canvas = GetComponent<Canvas>();

        //canvas.overrideSorting = true;
        canvas.sortingOrder = (int)_canvasLayer;
    }
}
