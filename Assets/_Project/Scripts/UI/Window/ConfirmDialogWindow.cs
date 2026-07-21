using UnityEngine;

public class ConfirmDialogWindow: UIWindowBase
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

    public override bool Close()
    {
        if(base.Close())
        {
            TimeController.Resume();
            return true;
        }
        else return false;
    }
}
