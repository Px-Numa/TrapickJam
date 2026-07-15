using UnityEngine;
using UnityEngine.Rendering.Universal;

[ExecuteAlways]
[DisallowMultipleComponent]
public class DungeonAtmosphereApplier : MonoBehaviour
{
    [SerializeField] private bool _enableOnAwake = true;
    [SerializeField] private bool _applyToAllBaseCameras = true;
    [SerializeField] private bool _enableCameraPolish = true;
    [SerializeField] private AntialiasingMode _antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
    [SerializeField] private AntialiasingQuality _antialiasingQuality = AntialiasingQuality.High;
    [SerializeField] private bool _enableStopNaN = true;
    [SerializeField] private bool _enableDithering = true;

    private void Awake()
    {
        if (_enableOnAwake)
        {
            Apply();
        }
    }

    private void OnEnable()
    {
        if (_enableOnAwake)
        {
            Apply();
        }
    }

    private void Start()
    {
        if (_enableOnAwake)
        {
            Apply();
        }
    }

    private void OnValidate()
    {
        if (_enableOnAwake && isActiveAndEnabled)
        {
            Apply();
        }
    }

    [ContextMenu("Apply Dungeon Atmosphere")]
    public void Apply()
    {
        if (!gameObject.scene.IsValid())
        {
            return;
        }

        if (_applyToAllBaseCameras)
        {
            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                ApplyToCamera(cameras[i]);
            }

            return;
        }

        ApplyToCamera(Camera.main);
    }

    private void ApplyToCamera(Camera targetCamera)
    {
        if (targetCamera == null)
        {
            return;
        }

        UniversalAdditionalCameraData cameraData = targetCamera.GetUniversalAdditionalCameraData();
        if (cameraData.renderType != CameraRenderType.Base)
        {
            return;
        }

        cameraData.renderPostProcessing = true;

        if (!_enableCameraPolish)
        {
            return;
        }

        cameraData.antialiasing = _antialiasing;
        cameraData.antialiasingQuality = _antialiasingQuality;
        cameraData.stopNaN = _enableStopNaN;
        cameraData.dithering = _enableDithering;
    }
}
