using UnityEngine;

[CreateAssetMenu(menuName = "Game/InventoryModel")]
public class InventoryModel: ScriptableObject
{
    [SerializeField] Sprite[] _itembarItems = new Sprite[9]; 
    [SerializeField] Sprite[] _inventoryItems = new Sprite[27];

    public Sprite[] ItembarItems
    {
        get => _itembarItems;
        set => _itembarItems = value;
    }

    public Sprite[] InventoryItems
    {
        get => _inventoryItems;
        set => _inventoryItems = value;
    }
}
