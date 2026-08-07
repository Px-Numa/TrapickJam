using UnityEngine;
using System;

/// <summary>
/// インベントリのアイテムを管理するためのScriptableObject。
/// </summary>
[CreateAssetMenu(menuName = "Game/InventoryModel")]
public class InventoryModel: ScriptableObject
{
    // ホットバー・インベントリを同じTrapSlot型に統一
    // 罠Prefab参照と所持数を同じ経由で管理
    [Header("インベントリのスロットの行列数")]
    [SerializeField] private int _rows = 3;
    [SerializeField] private int _columns = 9;
    [Header("アイテムバーのスロットの数")]
    [SerializeField] private int _counts = 9;
    [SerializeField] private TrapSlot[] _hotbarSlots;
    [SerializeField] private TrapSlot[] _inventorySlots;

    [Header("展示用トラップカタログ")]
    [Tooltip("展示用コマンドで20個（上限が20未満なら上限まで）補充する罠Prefabの一覧。")]
    [SerializeField] private TrapInstance[] _exhibitionTrapCatalog;

    private const int ExhibitionTrapCount = 20;

    ///<summary>
    /// フィニッシュトラップ用の枠画像。スロットの分類枠 Image に差し込まれる（赤系）。
    /// </summary>
    [Header("分類枠の画像")]
    [SerializeField] private Sprite _finishBorderSprite;
    /// <summary>
    /// ムーブトラップ用の枠画像（水色系）。
    /// </summary>
    [SerializeField] private Sprite _moveBorderSprite;

    public event Action<bool, int> OnSlotChanged; // bool = isHotbar, int = index
    public event Action<TrapInstance, int> OnTrapAdded;

    //配列を読み取る
    public TrapSlot[] HotbarSlots => _hotbarSlots;
    public TrapSlot[] InventorySlots => _inventorySlots;

    //スロット数を返す
    public int HotbarSlotCount => _counts;
    public int InventorySlotCount => _rows*_columns;
    public int InventorySlotRow => _rows;
    public int InventorySlotColumn => _columns;

    /// <summary>
    /// 展示用カタログに登録された全罠を20個ずつ所持させる。
    /// 最大スタックが20未満の罠は、その最大数まで補充する。
    /// 既存内容を消去してからホットバー、インベントリの順に配置する。
    /// </summary>
    public int FillExhibitionInventory()
    {
        EnsureSlots();

        if (_exhibitionTrapCatalog == null || _exhibitionTrapCatalog.Length == 0)
        {
            return 0;
        }

        for (int i = 0; i < _hotbarSlots.Length; i++)
        {
            SetSlot(true, i, null, 0);
        }

        for (int i = 0; i < _inventorySlots.Length; i++)
        {
            SetSlot(false, i, null, 0);
        }

        int totalSlotCount = _hotbarSlots.Length + _inventorySlots.Length;
        int filledCount = 0;

        for (int i = 0; i < _exhibitionTrapCatalog.Length && i < totalSlotCount; i++)
        {
            TrapInstance trapPrefab = _exhibitionTrapCatalog[i];

            if (trapPrefab == null)
            {
                continue;
            }

            int count = Mathf.Min(ExhibitionTrapCount, trapPrefab.MaxStack);

            if (filledCount < _hotbarSlots.Length)
            {
                SetSlot(true, filledCount, trapPrefab, count);
            }
            else
            {
                SetSlot(
                    false,
                    filledCount - _hotbarSlots.Length,
                    trapPrefab,
                    count);
            }

            filledCount++;
        }

        return filledCount;
    }

    //インデックスを指定して特定のアイテムを読み取る
    public TrapSlot GetHotbarSlot(int index) => _hotbarSlots[index];
    public TrapSlot GetInventorySlot(int index) => _inventorySlots[index];

    /// <summary>
    /// インスペクター上でサイズ変更があったときに呼ばれる。
    /// </summary>
    private void OnValidate()
    {
        //不正な値を修正
        _rows = Mathf.Max(1, _rows);
        _columns = Mathf.Max(1, _columns);
        _counts = Mathf.Max(1, _counts);

        int newSize = _rows * _columns;
        if (_inventorySlots == null || _inventorySlots.Length != newSize)
        {
            TrapSlot[] old = _inventorySlots; //古い配列を保持
            _inventorySlots = new TrapSlot[newSize]; //新しい配列を生成

            if (old != null)
            {
                for (int i = 0; i < Mathf.Min(old.Length, newSize); i++)
                {
                    _inventorySlots[i] = old[i];
                }
            }
        }

        newSize = _counts;
        if (_hotbarSlots == null || _hotbarSlots.Length != newSize)
        {
            TrapSlot[] old = _hotbarSlots;
            _hotbarSlots = new TrapSlot[newSize];

            if (old != null)
            {
                for (int i = 0; i < Mathf.Min(old.Length, newSize); i++)
                {
                    _hotbarSlots[i] = old[i];
                }
            }
        }
    }

    /// <summary>
    /// 罠の分類に応じた枠画像を返す。UI スロット（HUDSlot／InventorySlot）が分類枠の表示に使用する。
    /// 枠画像を差し替えたい場合はこの SO の _finishBorderSprite／_moveBorderSprite を変更すれば全スロットへ反映される。
    /// </summary>    
    public Sprite GetCategoryBorderSprite(TrapInstance.TrapCategory category)
    {
        switch (category)
        {
            case TrapInstance.TrapCategory.Finish: return _finishBorderSprite;
            case TrapInstance.TrapCategory.Move:   return _moveBorderSprite;
            default:                               return null;
        }
    }

    //インデックスとアイテムを指定して特定のスロット情報を書き換える
    public bool TryConsumeHotbarItem(int index)
    {
        EnsureSlots();

        if (!IsValidIndex(_hotbarSlots, index))
        {
            return false;
        }

        bool consumed = _hotbarSlots[index].TryConsume(1);
        if (consumed)
        {
            OnSlotChanged?.Invoke(true, index);
        }

        return consumed;
    }

    // 罠を在庫に加える。まず同種の罠スロットへ加算し、なければ空スロットへ追加する。どちらもできない場合はfalseを返す。
    public bool TryAddTrap(TrapInstance trapPrefab, int amount = 1)
    {
        if (trapPrefab == null || amount <= 0)
        {
            return false;
        }

        EnsureSlots();

        int availableCapacity = GetAvailableCapacity(_hotbarSlots, trapPrefab)
            + GetAvailableCapacity(_inventorySlots, trapPrefab);
        if (availableCapacity < amount)
        {
            return false;
        }

        int remaining = AddToSlots(_hotbarSlots, true, trapPrefab, amount);
        remaining = AddToSlots(_inventorySlots, false, trapPrefab, remaining);
        bool added = remaining == 0;

        if (added)
        {
            OnTrapAdded?.Invoke(trapPrefab, amount);
        }

        return added;
    }

    /// <summary>
    /// 2スロット間のアイテムを入れ替える。
    /// 今のところドラッグアンドドロップでのみよばれる。
    /// </summary>
    public void SwapSlots(bool fromIsHotbar, int fromIndex, bool toIsHotbar, int toIndex)
    {
        EnsureSlots();

        TrapSlot[] fromSlots = fromIsHotbar ? _hotbarSlots : _inventorySlots;
        TrapSlot[] toSlots = toIsHotbar ? _hotbarSlots : _inventorySlots;

        if (!IsValidIndex(fromSlots, fromIndex) || !IsValidIndex(toSlots, toIndex)) return;

        TrapSlot from = fromSlots[fromIndex];
        TrapSlot to = toSlots[toIndex];
        if (fromSlots == toSlots && fromIndex == toIndex) return; //入れ替え先と元が同じなら中止
        if (from.IsEmpty) return; //ドラッグされてきたものが空であれば交換を中止

        //両スロットのアイテムが同種の場合は合算
        if (!to.IsEmpty && to.TrapPrefab == from.TrapPrefab)
        {
            int moved = to.Add(from.Count);
            if (moved <= 0)
            {
                return;
            }
            from.TryConsume(moved);
        }
        //それ以外の場合は普通に入れ替える
        else
        {
            fromSlots[fromIndex] = to;
            toSlots[toIndex] = from;
        }
        OnSlotChanged?.Invoke(fromIsHotbar, fromIndex);
        OnSlotChanged?.Invoke(toIsHotbar, toIndex);
    }

    // スロットの内容を直接設定する。UIからの操作やデバッグ用。通常はTryAddTrapやTryConsumeHotbarItemを使うべき。
    public void SetSlot(bool isHotbar, int index, TrapInstance trapPrefab, int count)
    {
        EnsureSlots();

        TrapSlot[] slots = isHotbar ? _hotbarSlots : _inventorySlots;

        if (!IsValidIndex(slots, index))
        {
            return;
        }

        slots[index].Set(trapPrefab, count);
        OnSlotChanged?.Invoke(isHotbar, index);
    }

    // 同種の罠を保持しているスロットへ加算する。対象がなければfalseを返す。
    private static int GetAvailableCapacity(TrapSlot[] slots, TrapInstance trapPrefab)
    {
        int capacity = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty)
            {
                capacity += trapPrefab.MaxStack;
            }
            else if (slots[i].TrapPrefab == trapPrefab)
            {
                capacity += Mathf.Max(0, trapPrefab.MaxStack - slots[i].Count);
            }
        }

        return capacity;
    }

    private int AddToSlots(
        TrapSlot[] slots,
        bool isHotbar,
        TrapInstance trapPrefab,
        int remaining
    )
    {
        for (int i = 0; i < slots.Length && remaining > 0; i++)
        {
            if (!slots[i].CanStack(trapPrefab))
            {
                continue;
            }

            int added = slots[i].Add(remaining);
            remaining -= added;
            OnSlotChanged?.Invoke(isHotbar, i);
        }

        for (int i = 0; i < slots.Length && remaining > 0; i++)
        {
            if (slots[i].IsEmpty)
            {
                int added = Mathf.Min(remaining, trapPrefab.MaxStack);
                slots[i].Set(trapPrefab, added);
                remaining -= added;
                OnSlotChanged?.Invoke(isHotbar, i);
            }
        }

        return remaining;
    }

    // スロット配列の初期化とサイズ保証を行う。必要に応じて呼び出す。
    private void EnsureSlots()
    {
        EnsureSlotArray(ref _hotbarSlots, _counts);
        EnsureSlotArray(ref _inventorySlots, _rows*_columns);
    }

    // スロット配列がnullまたはサイズ不一致の場合に新規作成するユーティリティ関数
    private void EnsureSlotArray(ref TrapSlot[] slots, int size)
    {
        if (slots == null || slots.Length != size)
        {
            slots = new TrapSlot[size];
        }

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null)
            {
                slots[i] = new TrapSlot();
            }
        }
    }

    // 配列とインデックスの有効性をチェックするユーティリティ関数
    private bool IsValidIndex(TrapSlot[] slots, int index)
    {
        return slots != null && index >= 0 && index < slots.Length;
    }

    public InventoryModel CreateRuntimeCopy()
    {
        // ScriptableObject assetを直接消費・追加で変更しないため、
        // Play開始時に同じ初期値を持つランタイム専用InventoryModelを作る。
        InventoryModel clone = CreateInstance<InventoryModel>();
        clone._rows = _rows;
        clone._columns = _columns;
        clone._counts = _counts;
        clone._hotbarSlots = CloneSlots(_hotbarSlots);
        clone._inventorySlots = CloneSlots(_inventorySlots);
        clone._exhibitionTrapCatalog = _exhibitionTrapCatalog;
        //上記ItemSlot複製と共にCategoryborderSprite複製
        clone._finishBorderSprite = _finishBorderSprite;
        clone._moveBorderSprite = _moveBorderSprite;
        return clone;
    }

    private TrapSlot[] CloneSlots(TrapSlot[] source)
    {
        if (source == null)
        {
            return Array.Empty<TrapSlot>();
        }

        TrapSlot[] clone = new TrapSlot[source.Length];

        for (int i = 0; i < source.Length; i++)
        {
            clone[i] = source[i] != null ? source[i].Clone() : new TrapSlot();
        }

        return clone;
    }
}
