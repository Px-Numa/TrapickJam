using UnityEngine;

// TrapOutlineApplier のアウトライン付与から、この GameObject 以下を除外するマーカー。
// 発光ギミックや装飾など、輪郭線を出すと形が読みにくくなる部位に付ける。
// 除外は「線の太さ 0 を書き込む」ことで実現するため、Renderer 単位で確実に効く。
// TrapPreviewExcluded と同じ、付けるだけで効く運用のマーカーコンポーネント。
public sealed class TrapOutlineExcluded : MonoBehaviour
{
}
