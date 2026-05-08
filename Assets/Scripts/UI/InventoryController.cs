using UnityEngine;
using UnityEngine.UI;

public class InventoryController: MonoBehaviour
{
    [SerializeField] GameObject slotPrefab;
    [SerializeField] ItembarModel model;
    [SerializeField] Transform gridParentInventory;
    [SerializeField] Transform gridParentItembar;
    [SerializeField] int inventorySlotCount = 27; //9×3 
    [SerializeField] int itembarSlotCount = 9; 
    Slot[] inventorySlots;
    Slot[] itembarSlots;

    void Start()
    {
        // --- インベントリスロット生成 ---
        inventorySlots = new Slot[inventorySlotCount]; //空のスロット
        for (int i = 0; i < inventorySlotCount; i++)
        {
            // Slotをアタッチした状態でスロットオブジェクトを生成
            Slot slot = Instantiate(slotPrefab, gridParentInventory).GetComponent<Slot>();
            Debug.Log(slot.image); //nullと出る
            slot.SetInfo(model, i, false);
            inventorySlots[i] = slot;
        }

        // --- アイテムバースロット生成 ---
        itembarSlots = new Slot[itembarSlotCount];
        for (int i = 0; i < itembarSlotCount; i++)
        {
            // Slotをアタッチした状態でスロットオブジェクトを生成
            Slot slot = Instantiate(slotPrefab, gridParentItembar).GetComponent<Slot>();
            slot.SetInfo(model, i, true);
            itembarSlots[i] = slot;
        }

        Refresh();
    }

    void Refresh()
    {
        foreach (var slot in inventorySlots)
            slot.Refresh();

        foreach (var slot in itembarSlots)
            slot.Refresh();
    }
}
