using UnityEngine;

[ExecuteAlways]
public class WallTopShadowBounds : MonoBehaviour
{
    static readonly int CenterID = Shader.PropertyToID("_ObjectCenterXZ");
    static readonly int HalfSizeID = Shader.PropertyToID("_ObjectHalfSizeXZ");

    Renderer r;
    MaterialPropertyBlock mpb;

    void OnEnable()
    {
        r = GetComponent<Renderer>();
        mpb = new MaterialPropertyBlock();
        UpdateValues();
    }

    void Update()
    {
        UpdateValues();
    }

    void UpdateValues()
    {
        if (!r) return;

        Bounds b = r.bounds;

        r.GetPropertyBlock(mpb);
        mpb.SetVector(CenterID, new Vector4(b.center.x, b.center.z, 0, 0));
        mpb.SetVector(HalfSizeID, new Vector4(b.extents.x, b.extents.z, 0, 0));
        r.SetPropertyBlock(mpb);
    }
}