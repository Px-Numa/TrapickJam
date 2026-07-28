using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TrapIconProvider
{
    private const int IconSize = 256;
    private const int CaptureLayer = 31;
    private const float CaptureSpacing = 1000f;
    private static readonly Dictionary<TrapInstance, Sprite> GeneratedIcons = new Dictionary<TrapInstance, Sprite>();
    private static int _captureSequence;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ClearCache();
        _captureSequence = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneCallbacks()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    public static Sprite GetIcon(TrapInstance trapPrefab)
    {
        if (trapPrefab == null)
        {
            return null;
        }

        if (GeneratedIcons.TryGetValue(trapPrefab, out Sprite cachedIcon))
        {
            return cachedIcon != null ? cachedIcon : trapPrefab.Icon;
        }

        Sprite generatedIcon = GenerateIcon(trapPrefab);
        if (generatedIcon != null)
        {
            GeneratedIcons[trapPrefab] = generatedIcon;
            return generatedIcon;
        }

        return trapPrefab.Icon;
    }

    public static void ClearCache()
    {
        foreach (Sprite generatedIcon in GeneratedIcons.Values)
        {
            DestroyGeneratedIcon(generatedIcon);
        }

        GeneratedIcons.Clear();
    }

    private static void OnActiveSceneChanged(Scene oldScene, Scene newScene)
    {
        ClearCache();
    }

    private static Sprite GenerateIcon(TrapInstance trapPrefab)
    {
        GameObject sourceRoot = trapPrefab.transform.root.gameObject;
        GameObject captureRoot = new GameObject("TrapIconCaptureRoot");
        captureRoot.SetActive(false);

        GameObject visualCopy = null;
        Camera captureCamera = null;
        RenderTexture renderTexture = null;
        RenderTexture previousActive = RenderTexture.active;

        try
        {
            captureRoot.hideFlags = HideFlags.HideAndDontSave;
            captureRoot.transform.position = GetCapturePosition();

            visualCopy = Object.Instantiate(sourceRoot, captureRoot.transform);

            // TrapIconExcluded 付きのオブジェクトをサブツリーごと破棄して撮影範囲から除外する。
            // StripNonVisualComponents が先に走るとマーカー自体が剥がされて検索不能になるため、必ずこの順序で呼ぶ
            DestroyIconExcludedObjects(visualCopy);
            StripNonVisualComponents(visualCopy);
            SetLayerRecursively(visualCopy, CaptureLayer);
            captureRoot.SetActive(true);

            Renderer[] renderers = visualCopy.GetComponentsInChildren<Renderer>(true);
            if (!TryGetRendererBounds(renderers, out Bounds bounds))
            {
                Debug.LogWarning($"[TrapIconProvider] {trapPrefab.name} has no renderers for icon generation.", trapPrefab);
                return null;
            }

            GameObject cameraObject = new GameObject("TrapIconCaptureCamera");
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            captureCamera = cameraObject.AddComponent<Camera>();
            SetupCamera(captureCamera, bounds);
            AddCaptureLight(cameraObject, captureCamera.transform.rotation);

            renderTexture = RenderTexture.GetTemporary(IconSize, IconSize, 24, RenderTextureFormat.ARGB32);
            captureCamera.targetTexture = renderTexture;
            captureCamera.Render();

            RenderTexture.active = renderTexture;

            Texture2D texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            texture.name = trapPrefab.name + "_GeneratedIcon";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
            texture.Apply();

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                IconSize
            );
            sprite.name = trapPrefab.name + "_GeneratedIcon";
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
        finally
        {
            RenderTexture.active = previousActive;

            if (captureCamera != null)
            {
                captureCamera.targetTexture = null;
                Object.DestroyImmediate(captureCamera.gameObject);
            }

            if (renderTexture != null)
            {
                RenderTexture.ReleaseTemporary(renderTexture);
            }

            if (captureRoot != null)
            {
                Object.DestroyImmediate(captureRoot);
            }
        }
    }

    private static void DestroyGeneratedIcon(Sprite generatedIcon)
    {
        if (generatedIcon == null)
        {
            return;
        }

        Texture texture = generatedIcon.texture;
        DestroyUnityObject(generatedIcon);

        if (texture != null)
        {
            DestroyUnityObject(texture);
        }
    }

    private static void DestroyUnityObject(Object target)
    {
        if (Application.isPlaying)
        {
            Object.Destroy(target);
        }
        else
        {
            Object.DestroyImmediate(target);
        }
    }

    private static void SetupCamera(Camera camera, Bounds bounds)
    {
        Vector3 viewOffset = new Vector3(0.2f, 1f, -0.2f).normalized;
        float boundsSize = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
        float distance = Mathf.Max(2f, boundsSize * 4f);

        camera.transform.position = bounds.center + viewOffset * distance;
        camera.transform.rotation = Quaternion.LookRotation(bounds.center - camera.transform.position, Vector3.up);
        camera.orthographic = true;
        camera.orthographicSize = Mathf.Max(0.5f, bounds.extents.magnitude * 0.85f);
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = distance + bounds.extents.magnitude * 3f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.cullingMask = 1 << CaptureLayer;
        camera.allowHDR = false;
        camera.allowMSAA = true;
        camera.forceIntoRenderTexture = true;
    }

    private static Vector3 GetCapturePosition()
    {
        int sequence = _captureSequence++;
        return new Vector3(
            10000f + sequence * CaptureSpacing,
            10000f,
            10000f
        );
    }

    private static void AddCaptureLight(GameObject cameraObject, Quaternion cameraRotation)
    {
        Light keyLight = cameraObject.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.intensity = 1.25f;
        keyLight.cullingMask = 1 << CaptureLayer;
        keyLight.transform.rotation = cameraRotation;
    }

    private static bool TryGetRendererBounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null
                || !renderer.enabled
                || renderer is ParticleSystemRenderer
                || renderer is TrailRenderer
                || renderer is LineRenderer)
            {
                continue;
            }

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    // TrapIconExcluded マーカーが付いた GameObject をサブツリーごと破棄する。
    // クロスボウの中心線点線のような長大なビジュアルが Renderer バウンズを引き伸ばし、
    // アイコンのフレーミングで本体が小さく写ってしまうのを防ぐ
    private static void DestroyIconExcludedObjects(GameObject target)
    {
        TrapIconExcluded[] excludedMarkers = target.GetComponentsInChildren<TrapIconExcluded>(true);

        for (int i = 0; i < excludedMarkers.Length; i++)
        {
            // マーカー付きオブジェクトが入れ子になっている場合、先に親側を破棄した時点で
            // 子側のマーカーも一緒に消えている。破棄済みマーカーの gameObject へアクセスすると
            // MissingReferenceException になるため、Unity の破棄チェック（== null）で必ずスキップする
            if (excludedMarkers[i] == null)
            {
                continue;
            }

            Object.DestroyImmediate(excludedMarkers[i].gameObject);
        }
    }

    private static void StripNonVisualComponents(GameObject target)
    {
        MonoBehaviour[] behaviours = target.GetComponentsInChildren<MonoBehaviour>(true);

        for (int i = 0; i < behaviours.Length; i++)
        {
            Object.DestroyImmediate(behaviours[i]);
        }

        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < colliders.Length; i++)
        {
            Object.DestroyImmediate(colliders[i]);
        }

        Rigidbody[] rigidbodies = target.GetComponentsInChildren<Rigidbody>(true);

        for (int i = 0; i < rigidbodies.Length; i++)
        {
            Object.DestroyImmediate(rigidbodies[i]);
        }
    }

    private static void SetLayerRecursively(GameObject target, int layer)
    {
        target.layer = layer;

        for (int i = 0; i < target.transform.childCount; i++)
        {
            SetLayerRecursively(target.transform.GetChild(i).gameObject, layer);
        }
    }
}
