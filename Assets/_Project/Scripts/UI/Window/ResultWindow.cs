using UnityEngine;

/// <summary>
/// リザルト画面を管理するクラス。
/// </summary>
public class ResultWindow : UIWindowBase
{
    public override bool Open()
    {
        if(base.Open())
        {
            TimeController.Pause();
            return true;
        }
        else return false;
    }
}