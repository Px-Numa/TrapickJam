using UnityEngine;
using UnityEngine.UI;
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
    [SerializeField] private string _wallsRootName = "Walls";
    [SerializeField] private string _floorsRootName = "Floors";
    [SerializeField] private string _enemiesRootName = "Enemies";

    [Header("Elevation")]
    [SerializeField] private bool _showStairs = true;
    [SerializeField] private bool _showElevatedFloors = true;
    [SerializeField, Min(0.05f)] private float _elevatedFloorThreshold = 0.35f;
    [SerializeField, Min(1)] private int _maxVisibleElevationRects = 96;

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
    [SerializeField] private Color _elevationColor = new(0.36f, 0.46f, 0.48f, 0.82f);
    [SerializeField] private Color _playerColor = new(0.45f, 0.95f, 1.0f, 1.0f);
    [SerializeField] private Color _enemyColor = new(1.0f, 0.30f, 0.35f, 1.0f);
    [SerializeField] private Color _trapColor = new(1.0f, 0.92f, 0.05f, 1.0f);

    private RectTransform _mapRect;
    private RectTransform _clipRoot;
    private RectTransform _wallRoot;
    private RectTransform _dotRoot;
    private RectTransform _playerDot;
    private RectTransform[] _elevationRects;
    private RectTransform[] _wallRects;
    private RectTransform[] _enemyDots;
    private RectTransform[] _trapDots;
    private PlayerMovement _player;
    private EnemyController[] _enemies = System.Array.Empty<EnemyController>();
    private TrapInstance[] _traps = System.Array.Empty<TrapInstance>();
    private readonly List<Bounds> _wallBounds = new();
    private readonly List<Bounds> _elevationBounds = new();
    private readonly HashSet<Collider> _elevationColliders = new();
    private Transform _wallsRoot;
    private Transform _floorsRoot;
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

    private void Start()
    {
        ResolveSceneRoots();
        ResolvePlayer();
        BuildWallCache();
        BuildElevationCache();
        ApplyElevationRects();
        ApplyWallRects();
        RefreshEnemies();
        RefreshTraps();
        SetVisible(true);
        SetDotsVisible(_player != null);
    }

    private void Update()
    {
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

        Collider[] colliders = _wallsRoot != null
            ? _wallsRoot.GetComponentsInChildren<Collider>(true)
            : FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Collider collider in colliders)
        {
            if (!IsWallCollider(collider))
            {
                continue;
            }

            _wallBounds.Add(collider.bounds);
        }
    }

    private void BuildElevationCache()
    {
        _elevationBounds.Clear();
        _elevationColliders.Clear();

        if (_showElevatedFloors)
        {
            AddElevatedFloorBounds();
        }

        if (_showStairs)
        {
            AddStairBounds();
        }
    }

    private void AddElevatedFloorBounds()
    {
        if (_floorsRoot == null)
        {
            _floorsRoot = FindSceneRoot(_floorsRootName);
        }

        if (_floorsRoot == null)
        {
            return;
        }

        Collider[] colliders = _floorsRoot.GetComponentsInChildren<Collider>(true);
        float baselineTop = float.PositiveInfinity;

        foreach (Collider collider in colliders)
        {
            if (!IsMapGeometryCollider(collider))
            {
                continue;
            }

            baselineTop = Mathf.Min(baselineTop, collider.bounds.max.y);
        }

        if (float.IsPositiveInfinity(baselineTop))
        {
            return;
        }

        float elevatedTop = baselineTop + _elevatedFloorThreshold;
        foreach (Collider collider in colliders)
        {
            if (!IsMapGeometryCollider(collider) || collider.bounds.max.y < elevatedTop)
            {
                continue;
            }

            AddElevationBounds(collider);
        }
    }

    private void AddStairBounds()
    {
        Collider[] colliders = FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Collider collider in colliders)
        {
            if (!IsMapGeometryCollider(collider) || !IsStairsTransform(collider.transform))
            {
                continue;
            }

            AddElevationBounds(collider);
        }
    }

    private void AddElevationBounds(Collider collider)
    {
        if (_elevationColliders.Add(collider))
        {
            _elevationBounds.Add(collider.bounds);
        }
    }

    private void ApplyElevationRects()
    {
        if (_elevationRects == null)
        {
            return;
        }

        int usedRects = Mathf.Min(_elevationBounds.Count, _elevationRects.Length);

        for (int i = 0; i < usedRects; i++)
        {
            Bounds bounds = _elevationBounds[i];
            Vector2 center = new(bounds.center.x, bounds.center.z);

            RectTransform rect = _elevationRects[i];
            rect.gameObject.SetActive(true);
            rect.anchoredPosition = center * MapScale;
            rect.sizeDelta = new Vector2(
                Mathf.Max(3f, bounds.size.x * MapScale),
                Mathf.Max(3f, bounds.size.z * MapScale));
        }

        for (int i = usedRects; i < _elevationRects.Length; i++)
        {
            _elevationRects[i].gameObject.SetActive(false);
        }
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

        Bounds bounds = hit.bounds;
        return bounds.size.y >= _minimumWallHeight;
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

    private static bool IsStairsTransform(Transform current)
    {
        while (current != null)
        {
            if (current.name.IndexOf("Stairs", System.StringComparison.OrdinalIgnoreCase) >= 0
                || current.name.IndexOf("Stair", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            current = current.parent;
        }

        return false;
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

        _dotRoot = CreateRect("Dots", _clipRoot, _size);
        _dotRoot.anchorMin = new Vector2(0.5f, 0.5f);
        _dotRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _dotRoot.pivot = new Vector2(0.5f, 0.5f);
        _dotRoot.anchoredPosition = Vector2.zero;

        BuildElevationRects();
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

    private void BuildElevationRects()
    {
        _elevationRects = new RectTransform[_maxVisibleElevationRects];

        for (int i = 0; i < _elevationRects.Length; i++)
        {
            RectTransform rect = CreateSquare($"Elevation_{i:000}", _wallRoot, Vector2.one * 4f, _elevationColor);
            rect.gameObject.SetActive(false);
            _elevationRects[i] = rect;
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
        _wallsRoot = FindSceneRoot(_wallsRootName);
        _floorsRoot = FindSceneRoot(_floorsRootName);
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
