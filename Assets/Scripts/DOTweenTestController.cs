using DG.Tweening;
using UnityEngine;

public class DOTweenTestController : MonoBehaviour
{
    [SerializeField] Transform moveTarget;
    [SerializeField] Transform scaleTarget;

    void Start()
    {
        // テスト1: 位置のトゥイーン（X軸往復移動）
        moveTarget.DOMoveX(moveTarget.position.x + 5f, 1.2f)
            .SetLoops(-1, LoopType.Yoyo)
            .SetEase(Ease.InOutSine);

        // テスト2: スケールのトゥイーン（拡縮）
        scaleTarget.DOScale(Vector3.one * 2.5f, 0.8f)
            .SetLoops(-1, LoopType.Yoyo)
            .SetEase(Ease.InOutBounce);
    }

    void OnDestroy()
    {
        DOTween.KillAll();
    }
}
