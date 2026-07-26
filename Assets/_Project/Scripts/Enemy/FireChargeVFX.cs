using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FireChargeVFX : MonoBehaviour
{
    [Header("Particle")]
    [SerializeField]
    private Material _particleMaterial;
    [SerializeField]
    private Vector3 _localCenter =
        new Vector3(0f, 1.1f, 0f);
    [SerializeField, Min(0.1f)]
    private float _emitterRadius = 0.9f;
    [SerializeField, Min(1f)]
    private float _emissionRate = 55f;
    [SerializeField, Min(0.05f)]
    private float _particleLifetime = 0.55f;
    [SerializeField, Min(0f)]
    private float _particleRiseSpeed = 1.2f;
    [SerializeField, Min(0.01f)]
    private float _particleSize = 0.55f;
    [SerializeField]
    private Color _particleColor =
        new Color(1f, 0.24f, 0.03f, 0.9f);
    [SerializeField, Min(1)]
    private int _maxFlameParticles = 160;
    [SerializeField, Min(0f)]
    private float _flameNoiseStrength = 0.8f;

    [Header("Embers")]
    [SerializeField, Min(0f)]
    private float _emberEmissionRate = 34f;
    [SerializeField, Min(0.05f)]
    private float _emberLifetime = 0.42f;
    [SerializeField, Min(0f)]
    private float _emberSpeed = 4.5f;
    [SerializeField, Min(0.01f)]
    private float _emberSize = 0.16f;
    [SerializeField, Min(1)]
    private int _maxEmberParticles = 72;
    [SerializeField]
    private Color _emberColor =
        new Color(1f, 0.72f, 0.08f, 1f);

    [Header("Charge Light")]
    [SerializeField]
    private Color _lightColor =
        new Color(1f, 0.18f, 0.02f);
    [SerializeField, Min(0f)]
    private float _lightIntensity = 4.5f;
    [SerializeField, Min(0f)]
    private float _lightRange = 5f;
    [SerializeField, Range(0f, 1f)]
    private float _lightPulseMinimum = 0.55f;

    [Header("DOTween")]
    [SerializeField, Min(0.01f)]
    private float _fadeInDuration = 0.16f;
    [SerializeField, Min(0.01f)]
    private float _fadeOutDuration = 0.2f;
    [SerializeField, Min(1f)]
    private float _pulseScale = 1.12f;
    [SerializeField, Min(0.05f)]
    private float _pulseDuration = 0.22f;

    private Transform _effectRoot;
    private ParticleSystem _particles;
    private ParticleSystem _embers;
    private Light _chargeLight;
    private Tween _scaleTween;
    private Tween _pulseTween;
    private Tween _lightTween;
    private bool _isActive;

    private void Awake()
    {
        EnsureEffectCreated();
        StopImmediate();
    }

    public void BeginCharge()
    {
        EnsureEffectCreated();
        KillTweens();

        _isActive = true;
        _effectRoot.gameObject.SetActive(true);
        _effectRoot.localScale = Vector3.zero;
        _particles.Play(true);
        _embers.Play(true);
        _chargeLight.enabled = true;
        _chargeLight.intensity = 0f;

        _scaleTween =
            _effectRoot.DOScale(
                    Vector3.one,
                    _fadeInDuration
                )
                .SetEase(Ease.OutBack)
                .SetLink(gameObject)
                .OnComplete(StartPulse);
        _lightTween = DOTween.To(
                () => _chargeLight.intensity,
                value => _chargeLight.intensity = value,
                _lightIntensity,
                _fadeInDuration
            )
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject);
    }

    public void EndCharge()
    {
        if (!_isActive || _effectRoot == null)
        {
            return;
        }

        _isActive = false;
        KillTweens();
        _particles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmitting
        );
        _embers.Stop(
            true,
            ParticleSystemStopBehavior.StopEmitting
        );

        _scaleTween =
            _effectRoot.DOScale(
                    Vector3.zero,
                    _fadeOutDuration
                )
                .SetEase(Ease.InQuad)
                .SetLink(gameObject)
                .OnComplete(DeactivateEffect);
        _lightTween = DOTween.To(
                () => _chargeLight.intensity,
                value => _chargeLight.intensity = value,
                0f,
                _fadeOutDuration
            )
            .SetEase(Ease.InQuad)
            .SetLink(gameObject);
    }

    public void StopImmediate()
    {
        _isActive = false;
        KillTweens();

        if (_particles != null)
        {
            _particles.Stop(
                true,
                ParticleSystemStopBehavior
                    .StopEmittingAndClear
            );
        }

        if (_embers != null)
        {
            _embers.Stop(
                true,
                ParticleSystemStopBehavior
                    .StopEmittingAndClear
            );
        }

        if (_chargeLight != null)
        {
            _chargeLight.intensity = 0f;
            _chargeLight.enabled = false;
        }

        if (_effectRoot != null)
        {
            _effectRoot.localScale =
                Vector3.zero;
            _effectRoot.gameObject.SetActive(false);
        }
    }

    private void StartPulse()
    {
        if (!_isActive || _effectRoot == null)
        {
            return;
        }

        _pulseTween =
            _effectRoot.DOScale(
                    Vector3.one * _pulseScale,
                    _pulseDuration
                )
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetLink(gameObject);
        _lightTween = DOTween.To(
                () => _chargeLight.intensity,
                value => _chargeLight.intensity = value,
                _lightIntensity * _lightPulseMinimum,
                _pulseDuration
            )
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(gameObject);
    }

    private void DeactivateEffect()
    {
        if (_isActive || _effectRoot == null)
        {
            return;
        }

        _particles.Stop(
            true,
            ParticleSystemStopBehavior
                .StopEmittingAndClear
        );
        _embers.Stop(
            true,
            ParticleSystemStopBehavior
                .StopEmittingAndClear
        );
        _chargeLight.intensity = 0f;
        _chargeLight.enabled = false;
        _effectRoot.gameObject.SetActive(false);
    }

    private void EnsureEffectCreated()
    {
        if (_effectRoot != null)
        {
            return;
        }

        GameObject effectObject =
            new GameObject("ChargeFireAura");
        _effectRoot = effectObject.transform;
        _effectRoot.SetParent(transform, false);
        _effectRoot.localPosition = _localCenter;

        _particles =
            effectObject.AddComponent<ParticleSystem>();
        ConfigureParticles();

        GameObject emberObject =
            new GameObject("ChargeEmbers");
        emberObject.transform.SetParent(
            _effectRoot,
            false
        );
        _embers =
            emberObject.AddComponent<ParticleSystem>();
        ConfigureEmbers();

        _chargeLight =
            effectObject.AddComponent<Light>();
        ConfigureLight();
    }

    private void ConfigureParticles()
    {
        ParticleSystem.MainModule main =
            _particles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = _particleLifetime;
        main.startSpeed = _particleRiseSpeed;
        main.startSize = _particleSize;
        main.startColor = _particleColor;
        main.simulationSpace =
            ParticleSystemSimulationSpace.World;
        main.maxParticles = _maxFlameParticles;

        ParticleSystem.EmissionModule emission =
            _particles.emission;
        emission.rateOverTime = _emissionRate;

        ParticleSystem.ShapeModule shape =
            _particles.shape;
        shape.enabled = true;
        shape.shapeType =
            ParticleSystemShapeType.Sphere;
        shape.radius = _emitterRadius;
        shape.radiusThickness = 1f;

        ParticleSystem.ColorOverLifetimeModule
            colorOverLifetime =
                _particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color =
            new ParticleSystem.MinMaxGradient(
                CreateColorGradient()
            );

        ParticleSystem.SizeOverLifetimeModule
            sizeOverLifetime =
                _particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size =
            new ParticleSystem.MinMaxCurve(
                1f,
                new AnimationCurve(
                    new Keyframe(0f, 0.35f),
                    new Keyframe(0.25f, 1f),
                    new Keyframe(1f, 0f)
                )
            );

        ParticleSystem.NoiseModule noise =
            _particles.noise;
        noise.enabled = _flameNoiseStrength > 0f;
        noise.quality =
            ParticleSystemNoiseQuality.Low;
        noise.strength = _flameNoiseStrength;
        noise.frequency = 0.75f;
        noise.scrollSpeed = 0.6f;

        ParticleSystemRenderer particleRenderer =
            _particles.GetComponent<
                ParticleSystemRenderer
            >();
        particleRenderer.renderMode =
            ParticleSystemRenderMode.Billboard;
        particleRenderer.sortingFudge = 2f;

        if (_particleMaterial != null)
        {
            particleRenderer.sharedMaterial =
                _particleMaterial;
        }
    }

    private void ConfigureEmbers()
    {
        ParticleSystem.MainModule main =
            _embers.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = _emberLifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(
            _emberSpeed * 0.55f,
            _emberSpeed
        );
        main.startSize = new ParticleSystem.MinMaxCurve(
            _emberSize * 0.45f,
            _emberSize
        );
        main.startColor = _emberColor;
        main.simulationSpace =
            ParticleSystemSimulationSpace.World;
        main.maxParticles = _maxEmberParticles;

        ParticleSystem.EmissionModule emission =
            _embers.emission;
        emission.rateOverTime = _emberEmissionRate;

        ParticleSystem.ShapeModule shape =
            _embers.shape;
        shape.enabled = true;
        shape.shapeType =
            ParticleSystemShapeType.Sphere;
        shape.radius = _emitterRadius * 0.75f;
        shape.radiusThickness = 1f;

        ParticleSystem.ColorOverLifetimeModule
            colorOverLifetime =
                _embers.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color =
            new ParticleSystem.MinMaxGradient(
                CreateEmberGradient()
            );

        ParticleSystem.SizeOverLifetimeModule
            sizeOverLifetime =
                _embers.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size =
            new ParticleSystem.MinMaxCurve(
                1f,
                AnimationCurve.EaseInOut(
                    0f,
                    1f,
                    1f,
                    0f
                )
            );

        ParticleSystemRenderer particleRenderer =
            _embers.GetComponent<
                ParticleSystemRenderer
            >();
        particleRenderer.renderMode =
            ParticleSystemRenderMode
                .Stretch;
        particleRenderer.velocityScale = 0.18f;
        particleRenderer.lengthScale = 2.2f;
        particleRenderer.sortingFudge = 3f;

        if (_particleMaterial != null)
        {
            particleRenderer.sharedMaterial =
                _particleMaterial;
        }
    }

    private void ConfigureLight()
    {
        _chargeLight.type = LightType.Point;
        _chargeLight.color = _lightColor;
        _chargeLight.range = _lightRange;
        _chargeLight.intensity = 0f;
        _chargeLight.shadows = LightShadows.None;
        _chargeLight.enabled = false;
    }

    private Gradient CreateColorGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(
                    new Color(1f, 0.9f, 0.25f),
                    0f
                ),
                new GradientColorKey(
                    _particleColor,
                    0.45f
                ),
                new GradientColorKey(
                    new Color(0.4f, 0.01f, 0f),
                    1f
                )
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(
                    _particleColor.a,
                    0.15f
                ),
                new GradientAlphaKey(0f, 1f)
            }
        );
        return gradient;
    }

    private Gradient CreateEmberGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(
                    Color.white,
                    0f
                ),
                new GradientColorKey(
                    _emberColor,
                    0.25f
                ),
                new GradientColorKey(
                    new Color(1f, 0.08f, 0f),
                    1f
                )
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.08f),
                new GradientAlphaKey(1f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        return gradient;
    }

    private void KillTweens()
    {
        _scaleTween?.Kill();
        _scaleTween = null;
        _pulseTween?.Kill();
        _pulseTween = null;
        _lightTween?.Kill();
        _lightTween = null;
    }

    private void OnDisable()
    {
        StopImmediate();
    }

    private void OnDestroy()
    {
        KillTweens();
    }
}
