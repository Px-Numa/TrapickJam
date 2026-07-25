using System;
using UnityEngine;

[Serializable]
public class TrapSlot
{
    // 在庫・ホットバーの1スロットを罠Prefab参照+所持数で統一
    // Spriteだけを保存すると配置不可なため、必ずTrapInstanceを保持
    /// <summary>
    /// スロットが保持している罠
    /// </summary>
    [SerializeField] private TrapInstance _trapPrefab;
    /// <summary>
    /// スロット中の罠の所持数
    /// </summary>
    [SerializeField] private int _count;

    public TrapInstance TrapPrefab => _trapPrefab;
    public int Count => _count;
    /// <summary>
    /// スロットに罠があるかどうか。
    /// </summary>
    public bool IsEmpty => _trapPrefab == null || _count <= 0;

    public void Set(TrapInstance trapPrefab, int count)
    {
        _trapPrefab = trapPrefab;
        _count = trapPrefab != null ? Mathf.Clamp(count, 0, trapPrefab.MaxStack) : 0;

        if(_count == 0)
        {
            _trapPrefab = null; //在庫が0ならPrefabもnullにして空スロットにする
        }
    }

    // 同じ罠ならスタック可能とする（異なる罠はスタック不可）
    public bool CanStack(TrapInstance trapPrefab)
    {
        return !IsEmpty && _trapPrefab == trapPrefab && _count < _trapPrefab.MaxStack; // 同じ罠ならスタック可能
    }

    // 在庫を増減させる。減らす場合は負の値を渡す。減らす場合、在庫が足りないときは0にする。
    public int Add(int amount)
    {
        int before = _count;
        int maximum = _trapPrefab != null ? _trapPrefab.MaxStack : int.MaxValue;
        _count = Mathf.Clamp(_count + amount, 0, maximum);
        return _count - before;
    }

    // 在庫を消費する。消費に成功したらtrue、在庫が足りない場合はfalseを返す。
    public bool TryConsume(int amount)
    {
        // 在庫が足りない場合は何もしない
        if(amount <= 0 || _count < amount)
        {
            return false;
        }

        _count -= amount;

        if(_count == 0)
        {
            _trapPrefab = null; //在庫が0ならPrefabもnullにして空スロットにする
        }

        return true;
    }

    public TrapSlot Clone()
    {
        // InventoryModel.assetを直接変更せず、Play中専用の在庫スロットへ複製する。
        // TrapInstance参照はPrefab参照なので共有し、Countだけランタイム側で変化させる。
        TrapSlot clone = new TrapSlot();
        clone.Set(_trapPrefab, _count);
        return clone;
    }
}
