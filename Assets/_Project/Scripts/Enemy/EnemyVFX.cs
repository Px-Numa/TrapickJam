using System.Collections;
using UnityEngine;

[RequireComponent(typeof(EnemyController))]
public class EnemyVFX : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private ParticleSystem _deathEffect;
    [SerializeField] private FeedbackCue _damageFeedback;
    [SerializeField] private FeedbackCue _deathFeedback;
    [SerializeField] private float _flashDuration = 0.08f;
    [SerializeField] private Color _flashPeakColor = Color.white;
    [SerializeField] private Color _flashAfterglowColor = new Color(1f, 0.24f, 0.12f);
    [SerializeField, Min(0f)] private float _flashPeakEmission = 2.4f;
    [SerializeField, Min(0f)] private float _flashAfterglowEmission = 0.85f;
    [SerializeField, Min(0f)] private float _flashAfterglowDuration = 0.11f;
    [Header("Hit Reaction")]
    [SerializeField] private Transform _reactionRoot;
    [SerializeField] private Vector3 _hitSquashScaleMultiplier = new Vector3(1.15f, 0.85f, 1.15f);
    [SerializeField, Min(0f)] private float _hitSquashDuration = 0.06f;
    [SerializeField, Min(0f)] private float _hitRecoverDuration = 0.1f;
    [SerializeField, Min(0f)] private float _hitLift = 0.08f;

    private EnemyController _enemy;
    private Renderer[] _renderers;
    private Material[][] _originalMaterials;
    private MaterialPropertyBlock _flashProperties;
    private Coroutine _flashCoroutine;
    private Coroutine _reactionCoroutine;
    private Vector3 _originalLocalPosition;
    private Vector3 _originalLocalScale;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        CacheRenderers();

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

        _flashCoroutine = StartCoroutine(FlashRoutine(combo));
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

    private IEnumerator FlashRoutine(int combo)
    {
        float comboBoost = combo > 1 ? Mathf.Min((combo - 1) * 0.12f, 0.6f) : 0f;
        float peakDuration = Mathf.Max(0.001f, _flashDuration * (1f + comboBoost * 0.25f));
        float afterglowDuration = Mathf.Max(0.001f, _flashAfterglowDuration * (1f + comboBoost * 0.5f));
        float peakEmission = _flashPeakEmission * (1f + comboBoost);
        float afterglowEmission = _flashAfterglowEmission * (1f + comboBoost);

        ApplyFlash(_flashPeakColor, peakEmission);
        yield return new WaitForSecondsRealtime(peakDuration);

        float elapsed = 0f;
        while (elapsed < afterglowDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / afterglowDuration);
            float intensity = 1f - t;
            Color flashColor = Color.Lerp(Color.white, _flashAfterglowColor, intensity);
            float emission = Mathf.Lerp(0f, afterglowEmission, intensity);
            ApplyFlash(flashColor, emission);
            yield return null;
        }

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

    private void ApplyFlash(Color color, float emissionIntensity)
    {
        if (_renderers == null) return;

        _flashProperties ??= new MaterialPropertyBlock();
        Color emissionColor = color * emissionIntensity;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null) continue;

            _flashProperties.Clear();
            _flashProperties.SetColor(BaseColorId, color);
            _flashProperties.SetColor(ColorId, color);
            _flashProperties.SetColor(EmissionColorId, emissionColor);
            target.SetPropertyBlock(_flashProperties);
        }
    }

    private void RestoreOriginal()
    {
        if (_renderers == null) return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null) continue;

            if (_originalMaterials != null && i < _originalMaterials.Length)
            {
                target.sharedMaterials = _originalMaterials[i];
            }

            target.SetPropertyBlock(null);
        }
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

    private void CacheRenderers()
    {
        _renderers = GetComponentsInChildren<Renderer>();
        _originalMaterials = new Material[_renderers.Length][];

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null) continue;

            _originalMaterials[i] = target.sharedMaterials;
            if (_reactionRoot == null)
            {
                _reactionRoot = target.transform;
            }
        }
    }
}
