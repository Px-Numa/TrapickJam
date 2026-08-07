using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns a splash while the player or an enemy moves across this water floor.
/// Uses the same collider bounds as WaterStatusArea; no trigger is required.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public sealed class WaterSplashArea : MonoBehaviour
{
    [SerializeField] private GameObject _waterSplashPrefab;
    [SerializeField] private LayerMask _actorLayers = (1 << 0) | (1 << 8);
    [Tooltip("Height above the water surface that counts as touching water.")]
    [SerializeField, Min(0.02f)] private float _contactHeight = 0.5f;
    [Tooltip("Small overlap below the surface so a grounded CharacterController is detected.")]
    [SerializeField, Min(0f)] private float _contactDepth = 0.1f;
    [SerializeField, Min(0.02f)] private float _detectionInterval = 0.05f;
    [SerializeField, Min(0.01f)] private float _splashInterval = 0.4f;
    [Tooltip("Minimum horizontal movement between detection checks.")]
    [SerializeField, Min(0f)] private float _minimumMovementDistance = 0.03f;
    [SerializeField] private Vector3 _spawnOffset;
    [SerializeField] private Vector3 _rotationOffset;
    [Tooltip("Multiplier applied to the original effect prefab scale.")]
    [SerializeField, Min(0.01f)] private float _effectScale = 2f;
    [Tooltip("Generated Epic Toon FX objects are destroyed after this many seconds.")]
    [SerializeField, Min(0.1f)] private float _effectLifetime = 3f;
    [Header("Feedback")]
    [SerializeField] private FeedbackCue _splashFeedback;
    [Tooltip("Minimum sound interval for the player.")]
    [SerializeField, Min(0.01f)] private float _playerSoundInterval = 0.4f;
    [Tooltip("Minimum sound interval shared by all enemies on all water floors.")]
    [SerializeField, Min(0.01f)] private float _enemySoundInterval = 1f;
    [Tooltip("Short global interval that prevents nearly simultaneous sounds from stacking.")]
    [SerializeField, Min(0.01f)] private float _feedbackInterval = 0.15f;
    [Tooltip("Enemy splashes are audible while the player is on this water floor or within this distance.")]
    [SerializeField, Min(0f)] private float _audibleDistance = 10f;

    private static readonly Dictionary<CharacterController, float>
        NextSplashTimes = new();
    private static float _nextFeedbackTime;
    private static float _nextPlayerFeedbackTime;
    private static float _nextEnemyFeedbackTime;

    private readonly Collider[] _overlaps = new Collider[128];
    private readonly Dictionary<CharacterController, Vector3>
        _previousPositions = new();
    private readonly HashSet<CharacterController> _detectedActors = new();
    private readonly List<CharacterController> _actorsToRemove = new();
    private Collider _areaCollider;
    private PlayerMovement _player;
    private CharacterController _playerController;
    private float _nextDetectionTime;

    private void Awake()
    {
        _areaCollider = GetComponent<Collider>();
    }

    private void FixedUpdate()
    {
        if (_waterSplashPrefab == null
            || _areaCollider == null
            || Time.time < _nextDetectionTime)
        {
            return;
        }

        _nextDetectionTime = Time.time + _detectionInterval;
        DetectActors();
        RemoveActorsThatLeft();
    }

    private void DetectActors()
    {
        Bounds bounds = _areaCollider.bounds;
        Bounds detectionBounds = GetDetectionBounds(bounds);

        int count = Physics.OverlapBoxNonAlloc(
            detectionBounds.center,
            detectionBounds.extents,
            _overlaps,
            Quaternion.identity,
            _actorLayers,
            QueryTriggerInteraction.Collide);

        _detectedActors.Clear();
        for (int i = 0; i < count; i++)
        {
            CharacterController controller =
                _overlaps[i].GetComponentInParent<CharacterController>();
            if (!IsValidActor(controller)
                || !_detectedActors.Add(controller))
            {
                continue;
            }

            Vector3 currentPosition = controller.transform.position;
            if (!_previousPositions.TryGetValue(
                    controller,
                    out Vector3 previousPosition))
            {
                _previousPositions.Add(controller, currentPosition);
                continue;
            }

            _previousPositions[controller] = currentPosition;
            Vector3 movement = currentPosition - previousPosition;
            movement.y = 0f;

            if (!controller.isGrounded
                || movement.sqrMagnitude
                    < _minimumMovementDistance * _minimumMovementDistance
                || !IsIntentionallyMoving(controller)
                || !CanSpawnSplash(controller))
            {
                continue;
            }

            SpawnSplash(controller, currentPosition, bounds.max.y);
        }
    }

    private static bool IsValidActor(CharacterController controller)
    {
        if (controller == null
            || !controller.enabled
            || !controller.gameObject.activeInHierarchy)
        {
            return false;
        }

        PlayerMovement player =
            controller.GetComponentInParent<PlayerMovement>();
        if (player != null)
        {
            return true;
        }

        EnemyController enemy =
            controller.GetComponentInParent<EnemyController>();
        return enemy != null && !enemy.IsDead;
    }

    private static bool IsIntentionallyMoving(
        CharacterController controller)
    {
        PlayerMovement player =
            controller.GetComponentInParent<PlayerMovement>();

        // PlayerMovement exposes input-driven movement. Enemy movement is
        // determined from its actual position delta above.
        return player == null || player.MoveDirection.sqrMagnitude > 0.001f;
    }

    private bool CanSpawnSplash(CharacterController controller)
    {
        if (NextSplashTimes.TryGetValue(
                controller,
                out float nextSplashTime)
            && Time.time < nextSplashTime)
        {
            return false;
        }

        NextSplashTimes[controller] = Time.time + _splashInterval;
        return true;
    }

    private void SpawnSplash(
        CharacterController controller,
        Vector3 actorPosition,
        float waterSurfaceY)
    {
        Vector3 position = new Vector3(
            actorPosition.x,
            waterSurfaceY,
            actorPosition.z) + _spawnOffset;
        Quaternion rotation = Quaternion.Euler(_rotationOffset);
        GameObject effect = Instantiate(
            _waterSplashPrefab,
            position,
            rotation);
        effect.transform.localScale *= _effectScale;

        Destroy(effect, _effectLifetime);
        PlaySplashFeedback(controller, position);
    }

    private void PlaySplashFeedback(
        CharacterController controller,
        Vector3 position)
    {
        if (_splashFeedback == null
            || !IsSplashAudibleToPlayer(controller, position)
            || Time.time < _nextFeedbackTime)
        {
            return;
        }

        bool isEnemy =
            controller.GetComponentInParent<EnemyController>() != null;
        float nextActorTypeFeedbackTime = isEnemy
            ? _nextEnemyFeedbackTime
            : _nextPlayerFeedbackTime;
        if (Time.time < nextActorTypeFeedbackTime)
        {
            return;
        }

        if (isEnemy)
        {
            _nextEnemyFeedbackTime = Time.time + _enemySoundInterval;
        }
        else
        {
            _nextPlayerFeedbackTime = Time.time + _playerSoundInterval;
        }

        _nextFeedbackTime = Time.time + _feedbackInterval;
        FeedbackPlayer.Play(_splashFeedback, position);
    }

    private bool IsSplashAudibleToPlayer(
        CharacterController source,
        Vector3 position)
    {
        // The player's own footsteps should never be suppressed by a
        // listener-distance check.
        if (source.GetComponentInParent<PlayerMovement>() != null)
        {
            return true;
        }

        ResolvePlayer();
        if (_player == null || _playerController == null)
        {
            return false;
        }

        float audibleDistanceSqr = _audibleDistance * _audibleDistance;
        if ((_player.transform.position - position).sqrMagnitude
            <= audibleDistanceSqr)
        {
            return true;
        }

        Bounds detectionBounds = GetDetectionBounds(_areaCollider.bounds);
        return detectionBounds.Intersects(_playerController.bounds);
    }

    private void ResolvePlayer()
    {
        if (_player != null && _playerController != null)
        {
            return;
        }

        _player = FindFirstObjectByType<PlayerMovement>();
        _playerController = _player != null
            ? _player.GetComponent<CharacterController>()
            : null;
    }

    private Bounds GetDetectionBounds(Bounds areaBounds)
    {
        float detectionHeight = _contactHeight + _contactDepth;
        Vector3 center = areaBounds.center;
        center.y =
            areaBounds.max.y
            + (_contactHeight - _contactDepth) * 0.5f;

        return new Bounds(
            center,
            new Vector3(
                areaBounds.size.x,
                detectionHeight,
                areaBounds.size.z));
    }

    private void RemoveActorsThatLeft()
    {
        _actorsToRemove.Clear();
        foreach (CharacterController actor in _previousPositions.Keys)
        {
            if (actor == null || !_detectedActors.Contains(actor))
            {
                _actorsToRemove.Add(actor);
            }
        }

        for (int i = 0; i < _actorsToRemove.Count; i++)
        {
            CharacterController actor = _actorsToRemove[i];
            _previousPositions.Remove(actor);

            if (actor == null)
            {
                NextSplashTimes.Remove(actor);
            }
        }
    }

    private void OnDisable()
    {
        _previousPositions.Clear();
        _detectedActors.Clear();
        _actorsToRemove.Clear();
    }

    private void OnDrawGizmosSelected()
    {
        Collider area = GetComponent<Collider>();
        if (area == null)
        {
            return;
        }

        Bounds detectionBounds = GetDetectionBounds(area.bounds);

        Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.35f);
        Gizmos.DrawWireCube(
            detectionBounds.center,
            detectionBounds.size);
    }
}
