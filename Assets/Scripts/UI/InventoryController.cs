using UnityEngine;
using UnityEngine.UI;

public class InventoryController: MonoBehaviour
{
    [SerializeField] GameObject slotPrefab;
    [SerializeField] ItembarModel model;
    Image[] ItembarItemsImage; //アイテムバーのアイテム画像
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

        ItembarItemsImage = new Image[itembarSlotCount];
        for (int i = 0; i < itembarSlotCount; i++)
        {
            ItembarItemsImage[i] = Instantiate(slotPrefab, gridParentItembar).transform.GetChild(0).GetComponent<Image>();
        }
        Refresh();
    }

    void Refresh()
    {
        for (int i = 0; i < itembarSlotCount; i++)
        {
            Sprite item = model.itembarItems[i];
            ItembarItemsImage[i].sprite = item;
            ItembarItemsImage[i].enabled = (item != null);
        }
    }
}
