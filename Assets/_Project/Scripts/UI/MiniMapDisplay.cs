using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public sealed class MiniMapDisplay : MonoBehaviour
{
    [SerializeField] private GameObject _hudCanvas;
    [Header("Layout")]
    [SerializeField] private Vector2 _size = new(292f, 292f);
    [SerializeField] private Vector2 _screenMargin = new(24f, 24f);
    [SerializeField, Min(1f)] private float _worldRange = 42f;

    [Header("Walls")]
    [SerializeField] private LayerMask _wallLayerMask = 1 << 3;
    [SerializeField, Min(0.1f)] private float _minimumWallHeight = 0.6f;
    [SerializeField, Min(1)] private int _maxVisibleWalls = 160;
    [SerializeField] private string _enemiesRootName = "Enemies";

    [Header("Height Map")]
    [SerializeField] private LayerMask _heightMapLayerMask = (1 << 3) | (1 << 6);
    [SerializeField, Range(32, 256)] private int _heightMapResolution = 96;
    [SerializeField, Range(1, 32)] private int _heightMapRowsPerFrame = 8;
    [SerializeField, Min(0.1f)] private float _heightRayPadding = 8f;
    [SerializeField, Range(0f, 1f)] private float _heightShadingStrength = 0.72f;
    [SerializeField] private Color _heightLowColor = new(0.50f, 0.58f, 0.56f, 0.76f);
    [SerializeField] private Color _heightHighColor = new(0.16f, 0.30f, 0.32f, 0.96f);

    [Header("Dots")]
    [SerializeField, Min(2f)] private float _playerDotSize = 14f;
    [SerializeField, Min(2f)] private float _enemyDotSize = 10f;
    [SerializeField, Min(2f)] private float _trapDotSize = 8f;
    [SerializeField, Min(1)] private int _maxEnemyDots = 24;
    [SerializeField, Min(1)] private int _maxTrapDots = 32;
    [SerializeField, Min(0.1f)] private float _enemyRefreshInterval = 1.0f;
    [SerializeField, Min(0.05f)] private float _trapRefreshInterval = 0.25f;
    [SerializeField] private LayerMask _trapLayerMask = (1 << 7) | (1 << 9);

    [Header("Colors")]
    [SerializeField] private Color _backgroundColor = new(0.72f, 0.78f, 0.74f, 0.78f);
    [SerializeField] private Color _innerRingColor = new(1.0f, 0.93f, 0.72f, 0.92f);
    [SerializeField] private Color _outerRingColor = new(0.35f, 0.50f, 0.50f, 1.0f);
    [SerializeField] private Color _wallColor = new(0.12f, 0.18f, 0.20f, 1.0f);
    [SerializeField] private Color _playerColor = new(0.45f, 0.95f, 1.0f, 1.0f);
    [SerializeField] private Color _enemyColor = new(1.0f, 0.30f, 0.35f, 1.0f);
    [SerializeField] private Color _trapColor = new(1.0f, 0.92f, 0.05f, 1.0f);

    [Header("Tracking Alert")]
    [SerializeField] private Color _trackingOverlayColor =
        new(0.78f, 0.02f, 0.02f, 0.09f);
    [SerializeField, Min(0.01f)] private float _trackingFadeInDuration = 0.2f;
    [SerializeField, Min(0.01f)] private float _trackingFadeOutDuration = 0.35f;

    private RectTransform _mapRect;
    private RectTransform _clipRoot;
    private RectTransform _wallRoot;
    private RectTransform _heightRect;
    private RectTransform _dotRoot;
    private RectTransform _playerDot;
    private CanvasGroup _trackingOverlayGroup;
    private RectTransform[] _wallRects;
    private RectTransform[] _enemyDots;
    private RectTransform[] _trapDots;
    private PlayerMovement _player;
    private EnemyController[] _enemies = System.Array.Empty<EnemyController>();
    private TrapInstance[] _traps = System.Array.Empty<TrapInstance>();
    private readonly List<Bounds> _wallBounds = new();
    private readonly List<Bounds> _heightSurfaceBounds = new();
    private readonly HashSet<Collider> _heightMapColliders = new();
    private readonly HashSet<EnemySightSurpriseVFX> _trackingEnemies = new();
    private readonly RaycastHit[] _heightRaycastHits = new RaycastHit[64];
    private Texture2D _heightTexture;
    private Coroutine _heightMapBuildRoutine;
    private Transform _enemiesRoot;
    private float _enemyRefreshTimer;
    private float _trapRefreshTimer;

    private float MapRadius => Mathf.Min(_size.x, _size.y) * 0.5f;
    private float DotRadius => Mathf.Max(Mathf.Max(_playerDotSize, _enemyDotSize), _trapDotSize) * 0.5f;
    private float WorldRange => Mathf.Max(1f, _worldRange);
    private float MapScale => Mathf.Max(0f, MapRadius - 12f) / WorldRange;

    private void Awake()
    {
        BuildUi();
    }

    private void OnEnable()
    {
        EnemySightSurpriseVFX.TrackingPlayerChanged +=
            HandleTrackingPlayerChanged;
        RefreshTrackingEnemies();
    }

    private void OnDisable()
    {
        EnemySightSurpriseVFX.TrackingPlayerChanged -=
            HandleTrackingPlayerChanged;
        _trackingEnemies.Clear();

        if (_trackingOverlayGroup != null)
        {
            _trackingOverlayGroup.alpha = 0f;
        }
    }

    private void Start()
    {
        ResolveSceneRoots();
        ResolvePlayer();
        _heightMapBuildRoutine = StartCoroutine(BuildHeightMapRoutine());
        BuildWallCache();
        ApplyWallRects();
        RefreshEnemies();
        RefreshTraps();
        RefreshTrackingEnemies();
        SetVisible(true);
        SetDotsVisible(_player != null);
    }

    private void Update()
    {
        UpdateTrackingOverlay();

        if (_player == null)
        {
            ResolvePlayer();
            SetDotsVisible(_player != null);

            if (_player == null)
            {
                return;
            }
        }

        UpdateWallRoot();

        _enemyRefreshTimer -= Time.unscaledDeltaTime;
        if (_enemyRefreshTimer <= 0f)
        {
            RefreshEnemies();
        }

        _trapRefreshTimer -= Time.unscaledDeltaTime;
        if (_trapRefreshTimer <= 0f)
        {
            RefreshTraps();
        }

        UpdateDots();
    }

    private void HandleTrackingPlayerChanged(
        EnemySightSurpriseVFX enemy,
        bool isTracking)
    {
        if (enemy == null)
        {
            return;
        }

        if (isTracking && enemy.ContributesToTrackingAlert)
        {
            _trackingEnemies.Add(enemy);
        }
        else
        {
            _trackingEnemies.Remove(enemy);
        }
    }

    private void RefreshTrackingEnemies()
    {
        _trackingEnemies.Clear();

        EnemySightSurpriseVFX[] enemies =
            FindObjectsByType<EnemySightSurpriseVFX>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        foreach (EnemySightSurpriseVFX enemy in enemies)
        {
            if (enemy.IsTrackingPlayer &&
                enemy.ContributesToTrackingAlert)
            {
                _trackingEnemies.Add(enemy);
            }
        }
    }

    private void UpdateTrackingOverlay()
    {
        if (_trackingOverlayGroup == null)
        {
            return;
        }

        float targetAlpha = _trackingEnemies.Count > 0 ? 1f : 0f;
        float duration = targetAlpha > _trackingOverlayGroup.alpha
            ? _trackingFadeInDuration
            : _trackingFadeOutDuration;

        _trackingOverlayGroup.alpha = Mathf.MoveTowards(
            _trackingOverlayGroup.alpha,
            targetAlpha,
            Time.unscaledDeltaTime / duration
        );
    }

    private void OnDestroy()
    {
        if (_heightMapBuildRoutine != null)
        {
            StopCoroutine(_heightMapBuildRoutine);
        }

        if (_heightTexture != null)
        {
            Destroy(_heightTexture);
        }
    }

    private void ResolvePlayer()
    {
        _player = FindFirstObjectByType<PlayerMovement>();
    }

    private void RefreshEnemies()
    {
        if (_enemiesRoot == null)
        {
            _enemiesRoot = FindSceneRoot(_enemiesRootName);
        }

        _enemies = _enemiesRoot != null
            ? _enemiesRoot.GetComponentsInChildren<EnemyController>(true)
            : FindObjectsByType<EnemyController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _enemyRefreshTimer = _enemyRefreshInterval;
    }

    private void RefreshTraps()
    {
        _traps = FindObjectsByType<TrapInstance>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        _trapRefreshTimer = _trapRefreshInterval;
    }

    private void BuildWallCache()
    {
        _wallBounds.Clear();

        Collider[] colliders = FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Collider collider in colliders)
        {
            if (!IsWallCollider(collider))
            {
                continue;
            }

            _wallBounds.Add(collider.bounds);
        }
    }

    private IEnumerator BuildHeightMapRoutine()
    {
        if (_heightRect == null)
        {
            yield break;
        }

        if (!TryBuildHeightSampleBounds(out Bounds sampleBounds, out int raycastLayerMask))
        {
            _heightRect.gameObject.SetActive(false);
            yield break;
        }

        int resolution = Mathf.Clamp(_heightMapResolution, 32, 256);
        EnsureHeightTexture(resolution);

        float[] heights = new float[resolution * resolution];
        bool[] hasHeight = new bool[heights.Length];
        float minHeight = float.PositiveInfinity;
        float maxHeight = float.NegativeInfinity;
        float rayTop = sampleBounds.max.y + _heightRayPadding;
        float rayDistance = sampleBounds.size.y + _heightRayPadding * 2f;
        int rowsPerFrame = Mathf.Clamp(_heightMapRowsPerFrame, 1, resolution);

        for (int y = 0; y < resolution; y++)
        {
            float z = Mathf.Lerp(sampleBounds.min.z, sampleBounds.max.z, (y + 0.5f) / resolution);

            for (int x = 0; x < resolution; x++)
            {
                float worldX = Mathf.Lerp(sampleBounds.min.x, sampleBounds.max.x, (x + 0.5f) / resolution);
                if (!TrySampleHeight(new Vector3(worldX, rayTop, z), rayDistance, raycastLayerMask, out float height)
                    && !TrySampleHeightSurfaceBounds(worldX, z, out height))
                {
                    continue;
                }

                int index = y * resolution + x;
                hasHeight[index] = true;
                heights[index] = height;
                minHeight = Mathf.Min(minHeight, height);
                maxHeight = Mathf.Max(maxHeight, height);
            }

            if ((y + 1) % rowsPerFrame == 0)
            {
                yield return null;
            }
        }

        if (float.IsPositiveInfinity(minHeight))
        {
            _heightRect.gameObject.SetActive(false);
            yield break;
        }

        float heightRange = Mathf.Max(0.001f, maxHeight - minHeight);
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int index = y * resolution + x;
                Color color = Color.clear;

                if (hasHeight[index])
                {
                    float t = Mathf.InverseLerp(minHeight, minHeight + heightRange, heights[index]);
                    t *= _heightShadingStrength;
                    color = Color.Lerp(_heightLowColor, _heightHighColor, t);
                }

                _heightTexture.SetPixel(x, y, color);
            }

            if ((y + 1) % rowsPerFrame == 0)
            {
                yield return null;
            }
        }

        _heightTexture.Apply(false, false);
        _heightRect.gameObject.SetActive(true);
        _heightRect.anchoredPosition = new Vector2(sampleBounds.center.x, sampleBounds.center.z) * MapScale;
        _heightRect.sizeDelta = new Vector2(
            Mathf.Max(3f, sampleBounds.size.x * MapScale),
            Mathf.Max(3f, sampleBounds.size.z * MapScale));
    }

    private bool TryBuildHeightSampleBounds(out Bounds sampleBounds, out int raycastLayerMask)
    {
        sampleBounds = default;
        raycastLayerMask = 0;
        _heightSurfaceBounds.Clear();
        _heightMapColliders.Clear();

        MiniMapHeightSurface[] surfaces = FindObjectsByType<MiniMapHeightSurface>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        bool hasBounds = false;

        foreach (MiniMapHeightSurface surface in surfaces)
        {
            if (surface == null || surface.transform.IsChildOf(transform))
            {
                continue;
            }

            Collider[] colliders = surface.GetComponentsInChildren<Collider>(true);
            bool addedSurfaceCollider = false;
            foreach (Collider collider in colliders)
            {
                if (!IsHeightMapCollider(collider))
                {
                    continue;
                }

                if (_heightMapColliders.Add(collider))
                {
                    AddHeightSurfaceBounds(collider.bounds, ref sampleBounds, ref hasBounds);
                    addedSurfaceCollider = true;
                    raycastLayerMask |= 1 << collider.gameObject.layer;
                }
            }

            if (addedSurfaceCollider)
            {
                continue;
            }

            Renderer[] renderers = surface.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || !renderer.enabled)
                {
                    continue;
                }

                AddHeightSurfaceBounds(renderer.bounds, ref sampleBounds, ref hasBounds);
            }
        }

        Collider[] sceneColliders = FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Collider collider in sceneColliders)
        {
            if (!IsHeightMapCollider(collider))
            {
                continue;
            }

            if (_heightMapColliders.Add(collider))
            {
                AddHeightSurfaceBounds(collider.bounds, ref sampleBounds, ref hasBounds);
                raycastLayerMask |= 1 << collider.gameObject.layer;
            }
        }

        return hasBounds && _heightMapColliders.Count > 0 && raycastLayerMask != 0;
    }

    private void AddHeightSurfaceBounds(Bounds bounds, ref Bounds sampleBounds, ref bool hasBounds)
    {
        if (bounds.size.x <= 0f || bounds.size.z <= 0f)
        {
            return;
        }

        _heightSurfaceBounds.Add(bounds);

        if (!hasBounds)
        {
            sampleBounds = bounds;
            hasBounds = true;
        }
        else
        {
            sampleBounds.Encapsulate(bounds);
        }
    }

    private bool TrySampleHeight(Vector3 rayOrigin, float rayDistance, int raycastLayerMask, out float height)
    {
        height = 0f;
        int hitCount = Physics.RaycastNonAlloc(
            rayOrigin,
            Vector3.down,
            _heightRaycastHits,
            rayDistance,
            raycastLayerMask,
            QueryTriggerInteraction.Ignore);

        float bestDistance = float.PositiveInfinity;
        bool hasHeight = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _heightRaycastHits[i];

            if (!_heightMapColliders.Contains(hit.collider) || hit.distance >= bestDistance)
            {
                continue;
            }

            bestDistance = hit.distance;
            height = hit.point.y;
            hasHeight = true;
        }

        return hasHeight;
    }

    private bool TrySampleHeightSurfaceBounds(float worldX, float worldZ, out float height)
    {
        height = 0f;
        bool hasHeight = false;

        for (int i = 0; i < _heightSurfaceBounds.Count; i++)
        {
            Bounds bounds = _heightSurfaceBounds[i];

            if (worldX < bounds.min.x || worldX > bounds.max.x || worldZ < bounds.min.z || worldZ > bounds.max.z)
            {
                continue;
            }

            height = hasHeight ? Mathf.Max(height, bounds.max.y) : bounds.max.y;
            hasHeight = true;
        }

        return hasHeight;
    }

    private void EnsureHeightTexture(int resolution)
    {
        if (_heightTexture != null && _heightTexture.width == resolution && _heightTexture.height == resolution)
        {
            return;
        }

        if (_heightTexture != null)
        {
            Destroy(_heightTexture);
        }

        _heightTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            name = "MiniMapHeightTexture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        RawImage image = _heightRect.GetComponent<RawImage>();
        image.texture = _heightTexture;
    }

    private void ApplyWallRects()
    {
        if (_wallRects == null)
        {
            return;
        }

        int usedWalls = Mathf.Min(_wallBounds.Count, _wallRects.Length);

        for (int i = 0; i < usedWalls; i++)
        {
            Bounds bounds = _wallBounds[i];
            Vector2 wallCenter = new(bounds.center.x, bounds.center.z);

            RectTransform wall = _wallRects[i];
            wall.gameObject.SetActive(true);
            wall.anchoredPosition = wallCenter * MapScale;
            wall.sizeDelta = new Vector2(
                Mathf.Max(3f, bounds.size.x * MapScale),
                Mathf.Max(3f, bounds.size.z * MapScale));
        }

        for (int i = usedWalls; i < _wallRects.Length; i++)
        {
            _wallRects[i].gameObject.SetActive(false);
        }
    }

    private void UpdateWallRoot()
    {
        if (_wallRoot == null || _player == null)
        {
            return;
        }

        Vector3 playerPosition = _player.transform.position;
        _wallRoot.anchoredPosition = new Vector2(-playerPosition.x, -playerPosition.z) * MapScale;
    }

    private bool IsWallCollider(Collider hit)
    {
        if (!IsMapGeometryCollider(hit))
        {
            return false;
        }

        if ((_wallLayerMask.value & (1 << hit.gameObject.layer)) == 0)
        {
            return false;
        }

        if (hit.GetComponentInParent<MiniMapStair>() != null)
        {
            return false;
        }

        Bounds bounds = hit.bounds;
        return bounds.size.y >= _minimumWallHeight;
    }

    private bool IsHeightMapCollider(Collider hit)
    {
        if (!IsMapGeometryCollider(hit))
        {
            return false;
        }

        if ((_heightMapLayerMask.value & (1 << hit.gameObject.layer)) == 0)
        {
            return false;
        }

        bool isStairs = hit.GetComponentInParent<MiniMapStair>() != null;
        if (isStairs)
        {
            return hit is MeshCollider;
        }

        return hit.gameObject.layer == LayerMask.NameToLayer("Ground")
            || hit.GetComponentInParent<MiniMapHeightSurface>() != null;
    }

    private bool IsMapGeometryCollider(Collider hit)
    {
        if (hit == null || hit.isTrigger)
        {
            return false;
        }

        return hit.GetComponentInParent<PlayerMovement>() == null
            && hit.GetComponentInParent<EnemyController>() == null
            && hit.GetComponentInParent<TrapInstance>() == null
            && hit.GetComponentInParent<TrapDropPickup>() == null
            && hit.GetComponentInParent<DecoyController>() == null;
    }

    private void UpdateDots()
    {
        Vector3 playerPosition = _player.transform.position;
        _playerDot.anchoredPosition = Vector2.zero;

        int usedDots = 0;
        float maxRadius = Mathf.Max(0f, MapRadius - DotRadius - 8f);

        int usedTrapDots = 0;

        for (int i = 0; i < _traps.Length && usedTrapDots < _trapDots.Length; i++)
        {
            TrapInstance trap = _traps[i];

            if (!ShouldShowTrapDot(trap))
            {
                continue;
            }

            RectTransform dot = _trapDots[usedTrapDots];
            dot.gameObject.SetActive(true);
            dot.anchoredPosition = GetClampedMapPosition(trap.transform.position, playerPosition, maxRadius);
            usedTrapDots++;
        }

        for (int i = usedTrapDots; i < _trapDots.Length; i++)
        {
            _trapDots[i].gameObject.SetActive(false);
        }

        for (int i = 0; i < _enemies.Length && usedDots < _enemyDots.Length; i++)
        {
            EnemyController enemy = _enemies[i];

            if (enemy == null || !enemy.gameObject.activeInHierarchy)
            {
                continue;
            }

            RectTransform dot = _enemyDots[usedDots];
            dot.gameObject.SetActive(true);
            dot.anchoredPosition = GetClampedMapPosition(enemy.transform.position, playerPosition, maxRadius);
            usedDots++;
        }

        for (int i = usedDots; i < _enemyDots.Length; i++)
        {
            _enemyDots[i].gameObject.SetActive(false);
        }
    }

    private bool ShouldShowTrapDot(TrapInstance trap)
    {
        if (trap == null || !trap.gameObject.activeInHierarchy)
        {
            return false;
        }

        return (_trapLayerMask.value & (1 << trap.gameObject.layer)) != 0;
    }

    private Vector2 GetClampedMapPosition(Vector3 worldPosition, Vector3 playerPosition, float maxRadius)
    {
        Vector3 offset = worldPosition - playerPosition;
        Vector2 mapPosition = new(offset.x, offset.z);
        mapPosition = mapPosition / WorldRange * maxRadius;

        if (mapPosition.sqrMagnitude > maxRadius * maxRadius)
        {
            mapPosition = mapPosition.normalized * maxRadius;
        }

        return mapPosition;
    }

    private void BuildUi()
    {
        //GameObject canvasObject = new("MiniMapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        GameObject canvasObject = _hudCanvas;
        canvasObject.transform.SetParent(transform, false);

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.anchorMin = Vector2.zero;
        canvasRect.anchorMax = Vector2.one;
        canvasRect.pivot = new Vector2(0.5f, 0.5f);
        canvasRect.anchoredPosition = Vector2.zero;
        canvasRect.sizeDelta = Vector2.zero;
        canvasRect.localScale = Vector3.one;

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        //canvas.sortingOrder = (int)CanvasLayer.HUD + 1;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _mapRect = CreateRect("MiniMap", canvasObject.transform.GetChild(0), _size);
        _mapRect.anchorMin = Vector2.one;
        _mapRect.anchorMax = Vector2.one;
        _mapRect.pivot = Vector2.one;
        _mapRect.anchoredPosition = new Vector2(-_screenMargin.x, -_screenMargin.y);

        CreateCircle("Background", _mapRect, _size, _backgroundColor, 0f);
        CreateRing("OuterRing", _mapRect, _size + Vector2.one * 6f, _outerRingColor, 7f);
        CreateRing("InnerRing", _mapRect, _size - Vector2.one * 10f, _innerRingColor, 4f);

        _clipRoot = CreateCircle("ClipMask", _mapRect, _size - Vector2.one * 12f, Color.white, 0f);
        Mask mask = _clipRoot.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        _wallRoot = CreateRect("MiniMapWalls", _clipRoot, _size);
        _wallRoot.anchorMin = new Vector2(0.5f, 0.5f);
        _wallRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _wallRoot.pivot = new Vector2(0.5f, 0.5f);
        _wallRoot.anchoredPosition = Vector2.zero;

        _heightRect = CreateHeightMapImage(_wallRoot, _size);

        _dotRoot = CreateRect("Dots", _clipRoot, _size);
        _dotRoot.anchorMin = new Vector2(0.5f, 0.5f);
        _dotRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _dotRoot.pivot = new Vector2(0.5f, 0.5f);
        _dotRoot.anchoredPosition = Vector2.zero;

        BuildWallRects();

        _playerDot = CreateCircle("PlayerDot", _dotRoot, Vector2.one * _playerDotSize, _playerColor, 0f);
        _trapDots = new RectTransform[_maxTrapDots];
        _enemyDots = new RectTransform[_maxEnemyDots];

        for (int i = 0; i < _trapDots.Length; i++)
        {
            RectTransform dot = CreateCircle($"TrapDot_{i:00}", _dotRoot, Vector2.one * _trapDotSize, _trapColor, 0f);
            dot.gameObject.SetActive(false);
            _trapDots[i] = dot;
        }

        for (int i = 0; i < _enemyDots.Length; i++)
        {
            RectTransform dot = CreateCircle($"EnemyDot_{i:00}", _dotRoot, Vector2.one * _enemyDotSize, _enemyColor, 0f);
            dot.gameObject.SetActive(false);
            _enemyDots[i] = dot;
        }

        RectTransform trackingOverlay = CreateCircle(
            "TrackingAlertOverlay",
            _clipRoot,
            _size - Vector2.one * 12f,
            _trackingOverlayColor,
            0f
        );
        _trackingOverlayGroup =
            trackingOverlay.gameObject.AddComponent<CanvasGroup>();
        _trackingOverlayGroup.alpha = 0f;
        _trackingOverlayGroup.interactable = false;
        _trackingOverlayGroup.blocksRaycasts = false;
    }

    private void BuildWallRects()
    {
        _wallRects = new RectTransform[_maxVisibleWalls];

        for (int i = 0; i < _wallRects.Length; i++)
        {
            RectTransform wall = CreateSquare($"Wall_{i:000}", _wallRoot, Vector2.one * 4f, _wallColor);
            wall.gameObject.SetActive(false);
            _wallRects[i] = wall;
        }
    }

    private static RectTransform CreateRect(string objectName, Transform parent, Vector2 size)
    {
        GameObject rectObject = new(objectName, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);

        RectTransform rect = rectObject.GetComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        return rect;
    }

    private static RectTransform CreateCircle(string objectName, Transform parent, Vector2 size, Color color, float thickness)
    {
        RectTransform rect = CreateRect(objectName, parent, size);
        rect.gameObject.AddComponent<CanvasRenderer>();
        MiniMapCircleGraphic graphic = rect.gameObject.AddComponent<MiniMapCircleGraphic>();
        graphic.color = color;
        graphic.Thickness = thickness;
        graphic.raycastTarget = false;
        return rect;
    }

    private static RectTransform CreateRing(string objectName, Transform parent, Vector2 size, Color color, float thickness)
    {
        return CreateCircle(objectName, parent, size, color, thickness);
    }

    private static RectTransform CreateSquare(string objectName, Transform parent, Vector2 size, Color color)
    {
        RectTransform rect = CreateRect(objectName, parent, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform CreateHeightMapImage(Transform parent, Vector2 size)
    {
        RectTransform rect = CreateRect("HeightMap", parent, size);
        RawImage image = rect.gameObject.AddComponent<RawImage>();
        image.color = Color.white;
        image.raycastTarget = false;
        rect.gameObject.SetActive(false);
        return rect;
    }

    private void SetVisible(bool visible)
    {
        if (_mapRect != null)
        {
            _mapRect.gameObject.SetActive(visible);
        }
    }

    private void SetDotsVisible(bool visible)
    {
        if (_dotRoot != null)
        {
            _dotRoot.gameObject.SetActive(visible);
        }
    }

    private void ResolveSceneRoots()
    {
        _enemiesRoot = FindSceneRoot(_enemiesRootName);
    }

    private Transform FindSceneRoot(string rootName)
    {
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Transform candidate in transforms)
        {
            if (candidate == null || candidate.name != rootName || candidate.IsChildOf(transform))
            {
                continue;
            }

            return candidate;
        }

        return null;
    }
}
