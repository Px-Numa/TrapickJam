using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class SavePointLightEffect : MonoBehaviour
{
    private static SavePointLightEffect _activeSavePoint;

    [Header("Detection")]
    [SerializeField] private string _playerTag = "Player";

    [Header("Effect References")]
    [SerializeField] private Light _bottomLight;
    [FormerlySerializedAs("_sparkParticles")]
    [FormerlySerializedAs("_needleParticles")]
    [SerializeField] private ParticleSystem _auraParticles;
    [SerializeField] private Transform _magicCircleVisualRoot;

    [Header("Light Settings")]
    [SerializeField] private float _activeLightIntensity = 5.0f;
    [SerializeField] private float _fadeDuration = 0.5f;

    [Header("Outline Aura Settings")]
    [FormerlySerializedAs("_needleBurstCount")]
    [FormerlySerializedAs("_needleCount")]
    [SerializeField] private int _auraBurstCount = 28;
    [FormerlySerializedAs("_needleRadius")]
    [SerializeField] private float _auraRadius = 1.2f;
    [SerializeField] private float _auraRadiusExpansion = 0.25f;
    [FormerlySerializedAs("_needleWidth")]
    [SerializeField] private float _auraWidth = 0.42f;
    [SerializeField] private float _auraFlameHeight = 3f;
    [SerializeField] private float _auraHeightMultiplier = 1.35f;
    [SerializeField] private float _auraLifetime = 0.9f;
    [SerializeField] private float _auraEmissionRate = 42f;
    [ColorUsage(true, true)]
    [FormerlySerializedAs("_needleColor")]
    [SerializeField] private Color _auraColor =
        new Color(1.5f, 4.0f, 6.0f, 1.0f);

    [Header("Emission Settings")]
    [ColorUsage(true, true)]
    [SerializeField]
    private Color _inactiveEmissionColor =
        new Color(0.1f, 0.1f, 0.1f);

    [ColorUsage(true, true)]
    [SerializeField]
    private Color _activeEmissionColor =
        new Color(4.0f, 2.5f, 0.5f);

    private static readonly int EmissionColorId =
        Shader.PropertyToID("_EmissionColor");

    private Material[] _magicCircleMaterials;
    private Material _generatedAuraMaterial;
    private Texture2D _generatedAuraTexture;
    private Coroutine _transitionCoroutine;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActiveSavePoint()
    {
        _activeSavePoint = null;
    }

    private void Awake()
    {
        ConfigureAuraParticles();
        InitializeMagicCircleMaterials();

        if (_bottomLight != null)
        {
            _bottomLight.intensity = 0f;
        }

        if (_auraParticles != null)
        {
            _auraParticles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void InitializeMagicCircleMaterials()
    {
        Transform visualRoot = _magicCircleVisualRoot != null
            ? _magicCircleVisualRoot
            : transform;

        MeshRenderer[] renderers =
            visualRoot.GetComponentsInChildren<MeshRenderer>(true);
        List<Material> emissionMaterials = new List<Material>();

        foreach (MeshRenderer targetRenderer in renderers)
        {
            foreach (Material material in targetRenderer.materials)
            {
                if (!material.HasProperty(EmissionColorId))
                {
                    continue;
                }

                material.EnableKeyword("_EMISSION");
                material.SetColor(
                    EmissionColorId,
                    _inactiveEmissionColor);
                emissionMaterials.Add(material);
            }
        }

        _magicCircleMaterials = emissionMaterials.ToArray();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        if (_activeSavePoint == this)
        {
            return;
        }

        if (_activeSavePoint != null)
        {
            _activeSavePoint.SetEffectActive(false);
        }

        _activeSavePoint = this;
        SetEffectActive(true);
    }

    private bool IsPlayer(Collider other)
    {
        return other.CompareTag(_playerTag)
            || other.GetComponentInParent<PlayerMovement>() != null;
    }

    private void SetEffectActive(bool isActive)
    {
        if (_transitionCoroutine != null)
        {
            StopCoroutine(_transitionCoroutine);
        }

        _transitionCoroutine =
            StartCoroutine(TransitionEffect(isActive));

        if (_auraParticles == null)
        {
            return;
        }

        if (isActive)
        {
            _auraParticles.Clear(true);
            _auraParticles.Play();
            _auraParticles.Emit(Mathf.Max(64, _auraBurstCount));
        }
        else
        {
            _auraParticles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void ConfigureAuraParticles()
    {
        if (_auraParticles == null)
        {
            GameObject auraObject =
                new GameObject("RisingAuraParticles");

            auraObject.transform.SetParent(transform, false);
            auraObject.transform.localPosition =
                new Vector3(0f, 0.05f, 0f);
            _auraParticles =
                auraObject.AddComponent<ParticleSystem>();
        }

        float lifetime = Mathf.Max(0.1f, _auraLifetime);

        ParticleSystem.MainModule main = _auraParticles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(
            lifetime * 0.8f,
            lifetime);
        main.startSpeed = 0f;
        float auraWidth = Mathf.Max(0.36f, _auraWidth);
        float flameHeight =
            Mathf.Max(0.8f, _auraFlameHeight)
            * Mathf.Max(0.1f, _auraHeightMultiplier);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(
            auraWidth * 0.55f,
            auraWidth);
        main.startSizeY = new ParticleSystem.MinMaxCurve(
            flameHeight * 0.48f,
            flameHeight);
        main.startSizeZ = 1f;
        main.startRotation = 0f;
        main.startColor = _auraColor;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = Mathf.Max(
            32,
            Mathf.CeilToInt(_auraEmissionRate * lifetime * 1.5f));

        ParticleSystem.EmissionModule emission =
            _auraParticles.emission;
        emission.enabled = true;
        emission.rateOverTime =
            Mathf.Max(50f, _auraEmissionRate);

        ParticleSystem.ShapeModule shape = _auraParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(
            0f,
            _auraRadius + _auraRadiusExpansion);
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime =
            _auraParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color =
            new ParticleSystem.MinMaxGradient(CreateAuraColorGradient());

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime =
            _auraParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.separateAxes = true;
        sizeOverLifetime.x =
            new ParticleSystem.MinMaxCurve(1f, CreateAuraWidthCurve());
        sizeOverLifetime.y =
            new ParticleSystem.MinMaxCurve(1f, CreateAuraHeightCurve());
        sizeOverLifetime.z = new ParticleSystem.MinMaxCurve(1f);

        ParticleSystem.NoiseModule noise = _auraParticles.noise;
        noise.enabled = false;

        ParticleSystemRenderer particleRenderer =
            _auraParticles.GetComponent<ParticleSystemRenderer>();

        particleRenderer.renderMode =
            ParticleSystemRenderMode.Billboard;
        particleRenderer.alignment =
            ParticleSystemRenderSpace.View;
        particleRenderer.sortMode =
            ParticleSystemSortMode.YoungestInFront;
        particleRenderer.sortingOrder = 10;

        Shader particleShader = Shader.Find("Sprites/Default");

        if (particleShader == null)
        {
            particleShader = Shader.Find(
                "Universal Render Pipeline/Particles/Unlit");
        }

        if (particleShader != null)
        {
            _generatedAuraMaterial = new Material(particleShader);
            _generatedAuraMaterial.name =
                "Runtime SavePoint Aura Material";
            _generatedAuraTexture = CreateAuraTexture();
            _generatedAuraMaterial.SetTexture(
                "_MainTex",
                _generatedAuraTexture);
            _generatedAuraMaterial.SetColor(
                "_Color",
                Color.white);
            particleRenderer.material = _generatedAuraMaterial;
        }

        _auraParticles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private Gradient CreateAuraColorGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.08f),
                new GradientAlphaKey(0.65f, 0.68f),
                new GradientAlphaKey(0f, 1f)
            });
        return gradient;
    }

    private AnimationCurve CreateAuraWidthCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0.15f),
            new Keyframe(0.12f, 1f),
            new Keyframe(0.62f, 0.72f),
            new Keyframe(1f, 0f));
    }

    private AnimationCurve CreateAuraHeightCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0.25f),
            new Keyframe(0.16f, 1f),
            new Keyframe(0.7f, 0.88f),
            new Keyframe(1f, 0.15f));
    }

    private Texture2D CreateAuraTexture()
    {
        const int width = 32;
        const int height = 64;
        Texture2D texture = new Texture2D(
            width,
            height,
            TextureFormat.RGBA32,
            false)
        {
            name = "Runtime SavePoint Aura Texture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            float heightRate = y / (height - 1f);
            float baseFade = Mathf.Clamp01(heightRate / 0.08f);
            float tipFade = Mathf.Clamp01(
                (1f - heightRate) / 0.32f);
            float halfWidth = Mathf.Lerp(
                0.46f,
                0.04f,
                Mathf.Pow(heightRate, 0.75f));

            for (int x = 0; x < width; x++)
            {
                float horizontalRate =
                    Mathf.Abs(x - (width - 1f) * 0.5f)
                    / ((width - 1f) * halfWidth);
                float softFlame = Mathf.Pow(
                    Mathf.Clamp01(1f - horizontalRate),
                    1.65f);
                float alpha = softFlame * baseFade * tipFade;

                pixels[y * width + x] =
                    new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void OnDestroy()
    {
        if (_activeSavePoint == this)
        {
            _activeSavePoint = null;
        }

        if (_magicCircleMaterials != null)
        {
            foreach (Material material in _magicCircleMaterials)
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }
        }

        if (_generatedAuraMaterial != null)
        {
            Destroy(_generatedAuraMaterial);
        }

        if (_generatedAuraTexture != null)
        {
            Destroy(_generatedAuraTexture);
        }
    }

    private IEnumerator TransitionEffect(bool isActive)
    {
        float startIntensity =
            _bottomLight != null ? _bottomLight.intensity : 0f;

        float targetIntensity =
            isActive ? _activeLightIntensity : 0f;

        Color[] startEmissionColors =
            new Color[_magicCircleMaterials.Length];

        Color targetEmission =
            isActive
                ? _activeEmissionColor
                : _inactiveEmissionColor;

        for (int i = 0; i < _magicCircleMaterials.Length; i++)
        {
            startEmissionColors[i] =
                _magicCircleMaterials[i].GetColor(EmissionColorId);
        }

        float duration = Mathf.Max(0.01f, _fadeDuration);
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;

            float rate = Mathf.Clamp01(
                elapsedTime / duration);

            // 徐々に加速して、最後に緩やかに止まる補間
            float easedRate =
                rate * rate * (3f - 2f * rate);

            if (_bottomLight != null)
            {
                _bottomLight.intensity = Mathf.Lerp(
                    startIntensity,
                    targetIntensity,
                    easedRate);
            }

            for (int i = 0; i < _magicCircleMaterials.Length; i++)
            {
                Color emission = Color.Lerp(
                    startEmissionColors[i],
                    targetEmission,
                    easedRate);

                _magicCircleMaterials[i].SetColor(
                    EmissionColorId,
                    emission);
            }

            yield return null;
        }

        _transitionCoroutine = null;
    }
}
