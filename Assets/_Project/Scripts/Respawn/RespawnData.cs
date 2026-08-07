using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;

public readonly struct RespawnData
{
    public string SceneName { get; }
    public Vector3 Position { get; }
    public Quaternion Rotation { get; }
    public bool TutorialCompleted { get; }
    public CheckpointStateSnapshot StateSnapshot { get; }

    public RespawnData(
        string sceneName,
        Vector3 position,
        Quaternion rotation,
        bool tutorialCompleted,
        CheckpointStateSnapshot stateSnapshot)
    {
        SceneName = sceneName;
        Position = position;
        Rotation = rotation;
        TutorialCompleted = tutorialCompleted;
        StateSnapshot = stateSnapshot;
    }
}

public sealed class CheckpointStateSnapshot
{
    private readonly InventorySlotSnapshot[] _hotbarSlots;
    private readonly InventorySlotSnapshot[] _inventorySlots;
    private readonly int _selectedHotbarSlot;
    private readonly List<PlacedTrapSnapshot> _placedTraps;
    private readonly HashSet<string> _existingSceneTrapKeys;
    private readonly HashSet<string> _knownSceneTrapKeys;
    private readonly List<TrapDropSnapshot> _trapDrops;
    private readonly Dictionary<string, EnemySnapshot> _aliveEnemies;
    private readonly HashSet<string> _knownEnemyKeys;
    private readonly HashSet<string> _clearedStages;
    private readonly DecoySnapshot? _decoy;
    private readonly float _decoyCooldownRemaining;
    private readonly GameplayResultSnapshot _gameplayResult;
    private readonly bool _hasGameplayResult;

    private CheckpointStateSnapshot(
        InventorySlotSnapshot[] hotbarSlots,
        InventorySlotSnapshot[] inventorySlots,
        int selectedHotbarSlot,
        List<PlacedTrapSnapshot> placedTraps,
        HashSet<string> existingSceneTrapKeys,
        HashSet<string> knownSceneTrapKeys,
        List<TrapDropSnapshot> trapDrops,
        Dictionary<string, EnemySnapshot> aliveEnemies,
        HashSet<string> knownEnemyKeys,
        HashSet<string> clearedStages,
        DecoySnapshot? decoy,
        float decoyCooldownRemaining,
        GameplayResultSnapshot gameplayResult,
        bool hasGameplayResult)
    {
        _hotbarSlots = hotbarSlots;
        _inventorySlots = inventorySlots;
        _selectedHotbarSlot = selectedHotbarSlot;
        _placedTraps = placedTraps;
        _existingSceneTrapKeys = existingSceneTrapKeys;
        _knownSceneTrapKeys = knownSceneTrapKeys;
        _trapDrops = trapDrops;
        _aliveEnemies = aliveEnemies;
        _knownEnemyKeys = knownEnemyKeys;
        _clearedStages = clearedStages;
        _decoy = decoy;
        _decoyCooldownRemaining = decoyCooldownRemaining;
        _gameplayResult = gameplayResult;
        _hasGameplayResult = hasGameplayResult;
    }

    public static CheckpointStateSnapshot Capture(string sceneName)
    {
        InventoryModel inventory = FindInventory();
        List<PlacedTrapSnapshot> placedTraps = new();
        HashSet<string> existingSceneTrapKeys = new(StringComparer.Ordinal);
        List<TrapDropSnapshot> trapDrops = new();
        Dictionary<string, EnemySnapshot> aliveEnemies = new(StringComparer.Ordinal);
        HashSet<string> clearedStages = new(StringComparer.Ordinal);

        foreach (TrapInstance trap in UnityEngine.Object.FindObjectsByType<TrapInstance>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (trap == null
                || trap.SourcePrefab == null
                || !IsInScene(trap.gameObject, sceneName))
            {
                continue;
            }

            if (trap.WasPlacedByPlayer)
            {
                placedTraps.Add(new PlacedTrapSnapshot(
                    trap.SourcePrefab,
                    trap.transform.position,
                    trap.transform.rotation));
                continue;
            }

            existingSceneTrapKeys.Add(CheckpointObjectKey.For(trap.transform));
        }

        foreach (TrapDropPickup drop in UnityEngine.Object.FindObjectsByType<TrapDropPickup>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (drop == null
                || drop.TrapPrefab == null
                || !IsInScene(drop.gameObject, sceneName))
            {
                continue;
            }

            Rigidbody body = drop.GetComponent<Rigidbody>();
            trapDrops.Add(new TrapDropSnapshot(
                drop.TrapPrefab,
                drop.transform.position,
                drop.transform.rotation,
                body != null ? body.linearVelocity : Vector3.zero,
                body != null && body.isKinematic));
        }

        foreach (EnemyController enemy in UnityEngine.Object.FindObjectsByType<EnemyController>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (enemy == null
                || enemy.IsDead
                || enemy.CurrentHp <= 0
                || !IsInScene(enemy.gameObject, sceneName))
            {
                continue;
            }

            string key = CheckpointObjectKey.For(enemy.transform);
            EnemyElementStatus elementStatus = enemy.GetComponent<EnemyElementStatus>();
            aliveEnemies[key] = new EnemySnapshot(
                enemy.CurrentHp,
                enemy.transform.position,
                enemy.transform.rotation,
                enemy.gameObject.activeSelf,
                elementStatus != null ? elementStatus.CurrentElement : null,
                elementStatus != null ? elementStatus.RemainingDuration : 0f);
        }

        foreach (StageEnemyClearController stage in
                 UnityEngine.Object.FindObjectsByType<StageEnemyClearController>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (stage != null
                && stage.IsCleared
                && IsInScene(stage.gameObject, sceneName))
            {
                clearedStages.Add(CheckpointObjectKey.For(stage.transform));
            }
        }

        GameplayResultTracker resultTracker = GameplayResultTracker.Instance;
        HUDController hud =
            UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
        DecoySpawner decoySpawner =
            UnityEngine.Object.FindFirstObjectByType<DecoySpawner>(FindObjectsInactive.Include);
        DecoySnapshot? decoy = CaptureDecoy(sceneName);

        return new CheckpointStateSnapshot(
            CaptureSlots(inventory != null ? inventory.HotbarSlots : null),
            CaptureSlots(inventory != null ? inventory.InventorySlots : null),
            hud != null ? hud.CurrentSlotIndex : 0,
            placedTraps,
            existingSceneTrapKeys,
            RespawnSession.GetKnownSceneTrapKeys(sceneName),
            trapDrops,
            aliveEnemies,
            RespawnSession.GetKnownEnemyKeys(sceneName),
            clearedStages,
            decoy,
            decoySpawner != null ? decoySpawner.CooldownRemaining : 0f,
            resultTracker != null ? resultTracker.CurrentResult : default,
            resultTracker != null);
    }

    public void Restore(string sceneName)
    {
        RestoreInventory();
        RestoreEnemies(sceneName);
        RestoreClearedStages(sceneName);
        RestoreSceneTraps(sceneName);
        RestorePlacedTraps();
        RestoreTrapDrops(sceneName);
        RestoreDecoy();

        if (_hasGameplayResult && GameplayResultTracker.Instance != null)
        {
            GameplayResultTracker.Instance.RestoreCheckpoint(_gameplayResult);
        }
    }

    private void RestoreInventory()
    {
        InventoryModel inventory = FindInventory();
        if (inventory == null)
        {
            return;
        }

        RestoreSlots(inventory, true, _hotbarSlots, inventory.HotbarSlotCount);
        RestoreSlots(inventory, false, _inventorySlots, inventory.InventorySlotCount);

        HUDController hud =
            UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
        hud?.RestoreSelectedSlot(_selectedHotbarSlot);
    }

    private void RestoreEnemies(string sceneName)
    {
        foreach (EnemyController enemy in UnityEngine.Object.FindObjectsByType<EnemyController>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (enemy == null || !IsInScene(enemy.gameObject, sceneName))
            {
                continue;
            }

            string key = CheckpointObjectKey.For(enemy.transform);
            if (_knownEnemyKeys.Contains(key) && !_aliveEnemies.TryGetValue(key, out EnemySnapshot state))
            {
                enemy.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(enemy.gameObject);
                continue;
            }

            if (!_aliveEnemies.TryGetValue(key, out state))
            {
                continue;
            }

            enemy.gameObject.SetActive(state.Active);
            if (state.Active)
            {
                enemy.RestoreCheckpointState(
                    state.Health,
                    state.Position,
                    state.Rotation,
                    state.Element,
                    state.ElementRemainingDuration);
            }
        }
    }

    private void RestoreClearedStages(string sceneName)
    {
        foreach (StageEnemyClearController stage in
                 UnityEngine.Object.FindObjectsByType<StageEnemyClearController>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (stage == null || !IsInScene(stage.gameObject, sceneName))
            {
                continue;
            }

            if (_clearedStages.Contains(CheckpointObjectKey.For(stage.transform)))
            {
                stage.RestoreClearedCheckpointState();
            }
            else
            {
                stage.RefreshAfterCheckpointRestore();
            }
        }
    }

    private void RestorePlacedTraps()
    {
        TrapPlacementController placement =
            UnityEngine.Object.FindFirstObjectByType<TrapPlacementController>(FindObjectsInactive.Include);
        if (placement == null)
        {
            return;
        }

        foreach (PlacedTrapSnapshot trap in _placedTraps)
        {
            placement.RestorePlacedTrap(trap.Prefab, trap.Position, trap.Rotation);
        }
    }

    private void RestoreSceneTraps(string sceneName)
    {
        foreach (TrapInstance trap in UnityEngine.Object.FindObjectsByType<TrapInstance>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (trap == null
                || trap.WasPlacedByPlayer
                || !IsInScene(trap.gameObject, sceneName))
            {
                continue;
            }

            string key = CheckpointObjectKey.For(trap.transform);
            if (_knownSceneTrapKeys.Contains(key)
                && !_existingSceneTrapKeys.Contains(key))
            {
                trap.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(trap.gameObject);
            }
        }
    }

    private void RestoreTrapDrops(string sceneName)
    {
        TrapDropPickup pickupPrefab = null;
        foreach (EnemyTrapDropper dropper in UnityEngine.Object.FindObjectsByType<EnemyTrapDropper>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (dropper != null && dropper.DropPickupPrefab != null)
            {
                pickupPrefab = dropper.DropPickupPrefab;
                break;
            }
        }

        foreach (TrapDropPickup existing in UnityEngine.Object.FindObjectsByType<TrapDropPickup>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (existing != null && IsInScene(existing.gameObject, sceneName))
            {
                UnityEngine.Object.Destroy(existing.gameObject);
            }
        }

        if (pickupPrefab == null)
        {
            return;
        }

        foreach (TrapDropSnapshot state in _trapDrops)
        {
            TrapDropPickup pickup = UnityEngine.Object.Instantiate(
                pickupPrefab,
                state.Position,
                state.Rotation);
            pickup.Initialize(state.TrapPrefab, state.Velocity);

            if (state.IsKinematic && pickup.TryGetComponent(out Rigidbody body))
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }
    }

    private void RestoreDecoy()
    {
        DecoySpawner spawner =
            UnityEngine.Object.FindFirstObjectByType<DecoySpawner>(FindObjectsInactive.Include);
        if (spawner == null)
        {
            return;
        }

        if (_decoy.HasValue)
        {
            DecoySnapshot state = _decoy.Value;
            spawner.RestoreCheckpointDecoy(
                state.Position,
                state.Rotation,
                state.RemainingLifetime,
                state.CooldownRemaining);
        }
        else
        {
            spawner.RestoreCheckpointWithoutDecoy(_decoyCooldownRemaining);
        }
    }

    private static DecoySnapshot? CaptureDecoy(string sceneName)
    {
        DecoyController decoy =
            UnityEngine.Object.FindFirstObjectByType<DecoyController>(FindObjectsInactive.Exclude);
        if (decoy == null || !IsInScene(decoy.gameObject, sceneName))
        {
            return null;
        }

        DecoySpawner spawner =
            UnityEngine.Object.FindFirstObjectByType<DecoySpawner>(FindObjectsInactive.Include);
        return new DecoySnapshot(
            decoy.transform.position,
            decoy.transform.rotation,
            decoy.RemainingLifetime,
            spawner != null ? spawner.CooldownRemaining : 0f);
    }

    private static InventoryModel FindInventory()
    {
        InventoryModelProvider provider =
            UnityEngine.Object.FindFirstObjectByType<InventoryModelProvider>(FindObjectsInactive.Include);
        return provider != null ? provider.Model : null;
    }

    private static InventorySlotSnapshot[] CaptureSlots(TrapSlot[] slots)
    {
        if (slots == null)
        {
            return Array.Empty<InventorySlotSnapshot>();
        }

        InventorySlotSnapshot[] snapshot = new InventorySlotSnapshot[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            TrapSlot slot = slots[i];
            snapshot[i] = new InventorySlotSnapshot(
                slot != null ? slot.TrapPrefab : null,
                slot != null ? slot.Count : 0);
        }

        return snapshot;
    }

    private static void RestoreSlots(
        InventoryModel inventory,
        bool hotbar,
        InventorySlotSnapshot[] slots,
        int slotCount)
    {
        for (int i = 0; i < slotCount; i++)
        {
            InventorySlotSnapshot state = i < slots.Length ? slots[i] : default;
            inventory.SetSlot(hotbar, i, state.Prefab, state.Count);
        }
    }

    private static bool IsInScene(GameObject target, string sceneName)
    {
        return target.scene.IsValid()
            && string.Equals(target.scene.name, sceneName, StringComparison.Ordinal);
    }

    private readonly struct InventorySlotSnapshot
    {
        public InventorySlotSnapshot(TrapInstance prefab, int count)
        {
            Prefab = prefab;
            Count = count;
        }

        public TrapInstance Prefab { get; }
        public int Count { get; }
    }

    private readonly struct PlacedTrapSnapshot
    {
        public PlacedTrapSnapshot(TrapInstance prefab, Vector3 position, Quaternion rotation)
        {
            Prefab = prefab;
            Position = position;
            Rotation = rotation;
        }

        public TrapInstance Prefab { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
    }

    private readonly struct TrapDropSnapshot
    {
        public TrapDropSnapshot(
            TrapInstance trapPrefab,
            Vector3 position,
            Quaternion rotation,
            Vector3 velocity,
            bool isKinematic)
        {
            TrapPrefab = trapPrefab;
            Position = position;
            Rotation = rotation;
            Velocity = velocity;
            IsKinematic = isKinematic;
        }

        public TrapInstance TrapPrefab { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public Vector3 Velocity { get; }
        public bool IsKinematic { get; }
    }

    private readonly struct EnemySnapshot
    {
        public EnemySnapshot(
            int health,
            Vector3 position,
            Quaternion rotation,
            bool active,
            ElementDefinition element,
            float elementRemainingDuration)
        {
            Health = health;
            Position = position;
            Rotation = rotation;
            Active = active;
            Element = element;
            ElementRemainingDuration = elementRemainingDuration;
        }

        public int Health { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public bool Active { get; }
        public ElementDefinition Element { get; }
        public float ElementRemainingDuration { get; }
    }

    private readonly struct DecoySnapshot
    {
        public DecoySnapshot(
            Vector3 position,
            Quaternion rotation,
            float remainingLifetime,
            float cooldownRemaining)
        {
            Position = position;
            Rotation = rotation;
            RemainingLifetime = remainingLifetime;
            CooldownRemaining = cooldownRemaining;
        }

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public float RemainingLifetime { get; }
        public float CooldownRemaining { get; }
    }
}

internal static class CheckpointObjectKey
{
    private sealed class RuntimeKey
    {
        public RuntimeKey(string value)
        {
            Value = value;
        }

        public string Value { get; }
    }

    private static ConditionalWeakTable<Transform, RuntimeKey> _runtimeKeys = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeKeys()
    {
        _runtimeKeys = new ConditionalWeakTable<Transform, RuntimeKey>();
    }

    public static string For(Transform target)
    {
        if (target == null)
        {
            return string.Empty;
        }

        CheckpointObjectId persistentId = target.GetComponent<CheckpointObjectId>();
        if (persistentId != null && !string.IsNullOrWhiteSpace(persistentId.Value))
        {
            return $"persistent:{persistentId.Value}";
        }

        return _runtimeKeys.GetValue(target, CreateRuntimeKey).Value;
    }

    private static RuntimeKey CreateRuntimeKey(Transform target)
    {
        List<string> segments = new();
        Transform current = target;
        while (current != null)
        {
            segments.Add($"{current.GetSiblingIndex()}:{current.name}");
            current = current.parent;
        }

        segments.Reverse();
        return new RuntimeKey($"runtime:{string.Join("/", segments)}");
    }
}
