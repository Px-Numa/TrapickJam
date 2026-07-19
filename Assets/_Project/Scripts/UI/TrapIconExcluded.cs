using UnityEngine;

// TrapIconProvider のアイコン撮影時に、この GameObject をサブツリーごと破棄して
// 撮影範囲（Renderer バウンズ）から除外するためのマーカーコンポーネント。
// クロスボウの中心線点線のような長大なビジュアルが写り込むと、
// バウンズが引き伸ばされて本体が小さく写ってしまうのを防ぐ。
// TrapGhostPreview（設置ゴースト）では通常の MonoBehaviour として剥がされるだけで、
// ゴーストの見た目には影響しない（除外はアイコン撮影のみ）。
public class TrapIconExcluded : MonoBehaviour
{
}
