using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal; // URPの場合

public class BlurController : MonoBehaviour
{
    [SerializeField] private Volume _volume;
    DepthOfField dof; // ぼかしに使う

    void Start()
    {
        _volume.profile.TryGet(out dof);
    }

    public void EnableBlur()
    {
        dof.active = true;
        dof.gaussianStart.value = 0f;
        dof.gaussianEnd.value = 10f; // 強めのぼかし
        Debug.Log("aaaaaaaaaaaaaaaaaaaaaaaaaaaa");
    }

    public void DisableBlur()
    {
        dof.active = false;
    }
}

