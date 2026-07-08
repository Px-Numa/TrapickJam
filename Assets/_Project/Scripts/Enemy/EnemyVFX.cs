using System.Collections;
using UnityEngine;

[RequireComponent(typeof(EnemyController))]
public class EnemyVFX : MonoBehaviour
{
    [SerializeField] private ParticleSystem _deathEffect;
    [SerializeField] private FeedbackCue _damageFeedback;
    [SerializeField] private FeedbackCue _deathFeedback;
    [SerializeField] private Material _flashMaterial;
    [SerializeField] private float _flashDuration = 0.08f;
    [Header("Hit Reaction")]
    [SerializeField] private Transform _reactionRoot;
    [SerializeField] private Vector3 _hitSquashScaleMultiplier = new Vector3(1.15f, 0.85f, 1.15f);
    [SerializeField, Min(0f)] private float _hitSquashDuration = 0.06f;
    [SerializeField, Min(0f)] private float _hitRecoverDuration = 0.1f;
    [SerializeField, Min(0f)] private float _hitLift = 0.08f;

    private EnemyController _enemy;
    private Renderer _renderer;
    private Material[] _originalMaterials;
    private Coroutine _flashCoroutine;
    private Coroutine _reactionCoroutine;
    private Vector3 _originalLocalPosition;
    private Vector3 _originalLocalScale;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        _renderer = GetComponentInChildren<Renderer>();
        if (_renderer != null)
        {
            _originalMaterials = _renderer.sharedMaterials;
            if (_reactionRoot == null)
            {
                _reactionRoot = _renderer.transform;
            }
        }

        if (_reactionRoot != null)
        {
            _originalLocalPosition = _reactionRoot.localPosition;
            _originalLocalScale = _reactionRoot.localScale;
        }

        _enemy.OnDamaged += PlayHitFlash;
        _enemy.OnDied += PlayDeathEffect;
    }

    private void OnDestroy()
    {
        if (_enemy != null)
        {
            _enemy.OnDamaged -= PlayHitFlash;
            _enemy.OnDied -= PlayDeathEffect;
        }
    }

    private void PlayHitFlash()
    {
        int combo = _enemy.ComboTracker != null ? _enemy.ComboTracker.CurrentCombo : 0;
        FeedbackPlayer.Play(_damageFeedback, transform.position, transform.forward, combo);

        if (_flashCoroutine != null)
        {
            StopCoroutine(_flashCoroutine);
        }

        if (_reactionCoroutine != null)
        {
            StopCoroutine(_reactionCoroutine);
            RestoreReactionRoot();
        }

        _flashCoroutine = StartCoroutine(FlashRoutine());
        _reactionCoroutine = StartCoroutine(HitReactionRoutine());
    }

    private void PlayDeathEffect()
    {
        int combo = _enemy.ComboTracker != null ? _enemy.ComboTracker.CurrentCombo : 0;
        if (_deathFeedback != null)
        {
            FeedbackPlayer.Play(_deathFeedback, transform.position, transform.forward, combo);
        }
        else if (_deathEffect != null)
        {
            ParticleSystem effect = Instantiate(_deathEffect, transform.position, Quaternion.identity);
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }
    }

    private IEnumerator FlashRoutine()
    {
        SwapToFlash();
        yield return new WaitForSecondsRealtime(_flashDuration);
        RestoreOriginal();
        _flashCoroutine = null;
    }

    private IEnumerator HitReactionRoutine()
    {
        if (_reactionRoot == null)
        {
            yield break;
        }

        Vector3 liftedPosition = _originalLocalPosition + Vector3.up * _hitLift;
        Vector3 squashScale = Vector3.Scale(_originalLocalScale, _hitSquashScaleMultiplier);
        float squashDuration = Mathf.Max(0.001f, _hitSquashDuration);
        float recoverDuration = Mathf.Max(0.001f, _hitRecoverDuration);

        float elapsed = 0f;
        while (elapsed < squashDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / squashDuration);
            _reactionRoot.localScale = Vector3.Lerp(_originalLocalScale, squashScale, t);
            _reactionRoot.localPosition = Vector3.Lerp(_originalLocalPosition, liftedPosition, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < recoverDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / recoverDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            _reactionRoot.localScale = Vector3.Lerp(squashScale, _originalLocalScale, eased);
            _reactionRoot.localPosition = Vector3.Lerp(liftedPosition, _originalLocalPosition, eased);
            yield return null;
        }

        RestoreReactionRoot();
        _reactionCoroutine = null;
    }

    private void SwapToFlash()
    {
        if (_renderer == null || _flashMaterial == null) return;
        var flashMats = new Material[_renderer.sharedMaterials.Length];
        for (int i = 0; i < flashMats.Length; i++)
            flashMats[i] = _flashMaterial;
        _renderer.sharedMaterials = flashMats;
    }

    private void RestoreOriginal()
    {
        if (_renderer == null || _originalMaterials == null) return;
        _renderer.sharedMaterials = _originalMaterials;
    }

    private void RestoreReactionRoot()
    {
        if (_reactionRoot == null) return;
        _reactionRoot.localPosition = _originalLocalPosition;
        _reactionRoot.localScale = _originalLocalScale;
    }

    private void OnDisable()
    {
        RestoreOriginal();
        RestoreReactionRoot();
    }
}
