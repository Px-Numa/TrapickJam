using UnityEngine;


public class InventoryController: MonoBehaviour
{
    [SerializeField] GameObject slotPrefab;
    [SerializeField] Transform gridParentInventory;
    [SerializeField] Transform gridParentItembar;
    [SerializeField] int inventorySlotCount = 27; //9×3 
    [SerializeField] int itembarSlotCount = 9; 
    

    void Start()
    {
        for (int i = 0; i < inventorySlotCount; i++)
        {
            Instantiate(slotPrefab, gridParentInventory);
        }

        for (int i = 0; i < itembarSlotCount; i++)
        {
            Instantiate(slotPrefab, gridParentItembar);
        }
    }
}
