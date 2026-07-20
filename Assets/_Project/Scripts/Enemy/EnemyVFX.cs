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
    [SerializeField, Min(0f)] private float _flashPeakEmission = 4.2f;
    [SerializeField, Min(0f)] private float _flashAfterglowEmission = 1.3f;
    [SerializeField, Min(0f)] private float _flashAfterglowDuration = 0.14f;
    [SerializeField, Min(0f)] private float _comboPulseDelay = 0.035f;
    [SerializeField, Min(0f)] private float _comboPulseDuration = 0.045f;
    [SerializeField, Min(2)] private int _comboPulseStart = 3;
    [Header("Hit Reaction")]
    [SerializeField] private Transform _reactionRoot;
    [SerializeField] private Vector3 _hitSquashScaleMultiplier = new Vector3(1.15f, 0.85f, 1.15f);
    [SerializeField, Min(0f)] private float _hitSquashDuration = 0.06f;
    [SerializeField, Min(0f)] private float _hitRecoverDuration = 0.1f;
    [SerializeField, Min(0f)] private float _hitLift = 0.08f;
    [Header("Death Residue")]
    [SerializeField] private bool _spawnDeathResidue = true;
    [SerializeField] private Color _deathResidueColor = new Color(1f, 0.42f, 0.18f, 0.85f);
    [SerializeField, Min(0f)] private float _deathResidueDuration = 0.35f;
    [SerializeField, Min(0f)] private float _deathResidueStartSize = 0.45f;
    [SerializeField, Min(0)] private int _deathResidueBurstCount = 18;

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
        if (!_enemy.ConsumeSuppressNextDamageFeedback())
        {
            FeedbackPlayer.Play(_damageFeedback, transform.position, transform.forward, combo);
        }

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
        _reactionCoroutine = StartCoroutine(HitReactionRoutine(combo));
    }

    private void PlayDeathEffect()
    {
        int combo = _enemy.ComboTracker != null ? _enemy.ComboTracker.CurrentCombo : 0;
        SpawnDeathResidue(combo);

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

        if (combo >= _comboPulseStart)
        {
            ApplyFlash(_flashAfterglowColor, afterglowEmission);
            yield return new WaitForSecondsRealtime(_comboPulseDelay);

            ApplyFlash(_flashPeakColor, peakEmission * 0.75f);
            yield return new WaitForSecondsRealtime(_comboPulseDuration);
        }

        float elapsed = 0f;
        while (elapsed < afterglowDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / afterglowDuration);
            float intensity = 1f - t;
            Color flashColor = _flashAfterglowColor;
            float emission = Mathf.Lerp(0f, afterglowEmission, intensity);
            ApplyFlash(flashColor, emission);
            yield return null;
        }

        RestoreOriginal();
        _flashCoroutine = null;
    }

    private IEnumerator HitReactionRoutine(int combo)
    {
        if (_reactionRoot == null)
        {
            yield break;
        }

        float comboBoost = combo > 1 ? Mathf.Min((combo - 1) * 0.08f, 0.45f) : 0f;
        Vector3 liftedPosition = _originalLocalPosition + Vector3.up * (_hitLift * (1f + comboBoost));
        Vector3 boostedMultiplier = Vector3.Lerp(_hitSquashScaleMultiplier, _hitSquashScaleMultiplier * 1.08f, comboBoost);
        Vector3 squashScale = Vector3.Scale(_originalLocalScale, boostedMultiplier);
        float squashDuration = Mathf.Max(0.001f, _hitSquashDuration * (1f + comboBoost * 0.25f));
        float recoverDuration = Mathf.Max(0.001f, _hitRecoverDuration * (1f + comboBoost * 0.35f));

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

    private void SpawnDeathResidue(int combo)
    {
        if (!_spawnDeathResidue || _deathResidueDuration <= 0f || _deathResidueBurstCount <= 0)
        {
            return;
        }

        float comboBoost = combo > 1 ? Mathf.Min((combo - 1) * 0.08f, 0.5f) : 0f;
        GameObject residueObject = new GameObject("EnemyDeathResidue");
        residueObject.transform.position = transform.position + Vector3.up * 0.6f;

        ParticleSystem particles = residueObject.AddComponent<ParticleSystem>();

        // AddComponent 直後のパーティクルは自動再生中のため、再生中に duration を設定すると
        // コンソールに「Setting the duration while system is still playing」エラーが出る。
        // 演出自体は正常に動作しており実害はないが、エラー表示による混乱を防ぐため、
        // いったん停止してから設定し、末尾で明示的に再生し直す。
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.08f;
        main.loop = false;
        main.startLifetime = _deathResidueDuration * (1f + comboBoost * 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f + comboBoost);
        main.startSize = _deathResidueStartSize * (1f + comboBoost * 0.35f);
        main.startColor = _deathResidueColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(_deathResidueBurstCount * (1f + comboBoost)))
        });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.18f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(_deathResidueColor, 0f),
                new GradientColorKey(Color.white, 0.25f),
                new GradientColorKey(_deathResidueColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(_deathResidueColor.a, 0f),
                new GradientAlphaKey(_deathResidueColor.a * 0.8f, 0.3f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.4f),
            new Keyframe(0.25f, 1f),
            new Keyframe(1f, 0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        // 冒頭で停止させたぶんをここで再生開始する（バーストは time 0 のため即座に放出される）
        particles.Play();

        Destroy(residueObject, _deathResidueDuration * (1.6f + comboBoost * 0.4f));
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
