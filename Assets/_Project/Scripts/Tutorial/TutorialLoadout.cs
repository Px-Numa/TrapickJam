using UnityEngine;

/// <summary>
/// チュートリアル終了後にプレイヤーへ持たせるトラップの構成を定義する ScriptableObject。
///
/// チュートリアルの最終ステップでインベントリを一度空にしてから、この内容で埋め直す。
/// ここで設定した所持内容がそのまま本編へ引き継がれる。
///
/// ScriptableObject にしている理由：
/// TutorialController は TutorialSceneBootstrap が実行時に AddComponent で生成するため
/// Inspector を持たず、SerializeField にはコードの初期化子の値しか入らない。
/// トラップ Prefab のようなアセット参照はコードから指定できないため、
/// アセットとして外部に置く必要がある。
///
/// 配置場所は Resources 配下とすること（TutorialGuideMessage と同じ方式で読み込むため）。
/// </summary>
[CreateAssetMenu(
    fileName = "TutorialLoadout",
    menuName = "TrapCollector/Tutorial/Tutorial Loadout")]
public class TutorialLoadout : ScriptableObject
{
    /// <summary>
    /// 付与するトラップ1件分の設定。
    /// </summary>
    [System.Serializable]
    public class Entry
    {
        [SerializeField] private TrapInstance _trapPrefab;
        // 所持数。0 以下のものは適用時に読み飛ばす
        [SerializeField] [Min(0)] private int _count = 1;
        // true でホットバー、false でインベントリへ入れる
        [SerializeField] private bool _isHotbar = true;
        // 入れ先のスロット番号（0 始まり）。範囲外は適用時に読み飛ばす
        [SerializeField] [Min(0)] private int _slotIndex;

        public TrapInstance TrapPrefab => _trapPrefab;
        public int Count => _count;
        public bool IsHotbar => _isHotbar;
        public int SlotIndex => _slotIndex;
    }

    // チュートリアル終了後の所持内容。
    // 同じスロット番号を重複指定した場合は、後の要素で上書きされる。
    [SerializeField] private Entry[] _entries = new Entry[0];

    public Entry[] Entries => _entries;

    /// <summary>
    /// 設定内容をインベントリへ適用する。
    /// 呼び出し側で事前にインベントリを空にしておくこと。
    /// 未設定・範囲外の要素は読み飛ばし、問題のある指定は警告で知らせる。
    /// </summary>
    public void ApplyTo(InventoryModel inventory)
    {
        if (inventory == null || _entries == null)
        {
            return;
        }

        for (int i = 0; i < _entries.Length; i++)
        {
            Entry entry = _entries[i];

            if (entry == null || entry.TrapPrefab == null || entry.Count <= 0)
            {
                continue;
            }

            int slotCount = entry.IsHotbar
                ? inventory.HotbarSlotCount
                : inventory.InventorySlotCount;

            if (entry.SlotIndex >= slotCount)
            {
                Debug.LogWarning(
                    $"[TutorialLoadout] {name} の {i} 番目の指定はスロット番号 {entry.SlotIndex} が" +
                    $"範囲外（{(entry.IsHotbar ? "ホットバー" : "インベントリ")}は {slotCount} 枠）のため無視しました。",
                    this
                );

                continue;
            }

            inventory.SetSlot(entry.IsHotbar, entry.SlotIndex, entry.TrapPrefab, entry.Count);
        }
    }
}
