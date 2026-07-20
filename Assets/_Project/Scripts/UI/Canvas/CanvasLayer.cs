/// <summary>
/// 各キャンバスの描画順序を定義する列挙型
/// </summary>
public enum CanvasLayer
{
    WorldSpace = 0, 
    HUD = 10,
    Inventory = 100,
    Result = 200,
    PauseDisplay = 900,
    Fade = 1000,
}
