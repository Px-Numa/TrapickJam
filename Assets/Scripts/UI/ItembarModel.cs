using UnityEngine;

[CreateAssetMenu(menuName = "Game/ItembarModel")]
public class ItembarModel: ScriptableObject
{
    public Sprite[] itembarItems = new Sprite[9]; 
    public Sprite[] inventoryItems = new Sprite[27];
}
