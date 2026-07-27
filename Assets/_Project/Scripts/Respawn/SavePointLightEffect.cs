using System.Collections;
using UnityEngine;

public class SavePointLightEffect : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private string _playerTag = "Player";

    [Header("Effect References")]
    [SerializeField] private Light _bottomLight;
    [SerializeField] private ParticleSystem _sparkParticles;
    [SerializeField] private Renderer _magicCircleRenderer;
    [SerializeField] private Renderer _lightColumnRenderer;

    [Header("Light Settings")]
    [SerializeField] private float _activeLightIntensity = 5.0f;
    [SerializeField] private float _fadeDuration = 0.5f;

    [Header("Spike Light Settings")]
    [SerializeField] private int _spikeBurstCount = 28;
    [SerializeField] private float _spikeRadius = 1.2f;
    [SerializeField] private float _spikeHeight = 3.5f;
    [SerializeField] private float _spikeWidth = 0.18f;
    [SerializeField] private float _spikeLifetime = 0.45f;
    [ColorUsage(true, true)]
    [SerializeField] private Color _spikeColor =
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

    private static readonly int BaseColorId =
        Shader.PropertyToID("_BaseColor");

    private Material _magicCircleMaterial;
    private Material _lightColumnMaterial;
    private Material _generatedSpikeMaterial;
    private Mesh _generatedSpikeMesh;
    private Coroutine _transitionCoroutine;

    private void Awake()
    {
        ConfigureSpikeParticles();

        if (_magicCircleRenderer != null)
        {
            _magicCircleMaterial = _magicCircleRenderer.material;
            _magicCircleMaterial.EnableKeyword("_EMISSION");
            _magicCircleMaterial.SetColor(
                EmissionColorId,
                _inactiveEmissionColor);
        }

        if (_lightColumnRenderer != null)
        {
            _lightColumnMaterial = _lightColumnRenderer.material;

            Color color = _lightColumnMaterial.GetColor(BaseColorId);
            color.a = 0f;
            _lightColumnMaterial.SetColor(BaseColorId, color);
        }

        if (_bottomLight != null)
        {
            _bottomLight.intensity = 0f;
        }

        if (_sparkParticles != null)
        {
            _sparkParticles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        SetEffectActive(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        SetEffectActive(false);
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

        if (_sparkParticles == null)
        {
            return;
        }

        if (isActive)
        {
            _sparkParticles.Emit(
                Mathf.Max(1, _spikeBurstCount));
        }
        else
        {
            _sparkParticles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void ConfigureSpikeParticles()
    {
        if (_sparkParticles == null)
        {
            GameObject spikeObject =
                new GameObject("SpikeLightParticles");

            spikeObject.transform.SetParent(transform, false);
            _sparkParticles =
                spikeObject.AddComponent<ParticleSystem>();
        }

        ParticleSystem.MainModule main = _sparkParticles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = Mathf.Max(0.05f, _spikeLifetime);
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = Mathf.Max(0.01f, _spikeWidth);
        main.startSizeY = new ParticleSystem.MinMaxCurve(
            Mathf.Max(0.01f, _spikeHeight * 0.65f),
            Mathf.Max(0.01f, _spikeHeight));
        main.startSizeZ = 1f;
        main.startColor = _spikeColor;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = Mathf.Max(1, _spikeBurstCount);

        ParticleSystem.EmissionModule emission =
            _sparkParticles.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = _sparkParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(0f, _spikeRadius);
        shape.radiusThickness = 1f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime =
            _sparkParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(
            CreateSpikeColorGradient());

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime =
            _sparkParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.separateAxes = true;
        sizeOverLifetime.x = new ParticleSystem.MinMaxCurve(
            1f,
            CreateSpikeWidthCurve());
        sizeOverLifetime.y = new ParticleSystem.MinMaxCurve(
            1f,
            CreateSpikeHeightCurve());
        sizeOverLifetime.z = new ParticleSystem.MinMaxCurve(1f);

        ParticleSystemRenderer particleRenderer =
            _sparkParticles.GetComponent<ParticleSystemRenderer>();

        particleRenderer.renderMode =
            ParticleSystemRenderMode.Mesh;
        particleRenderer.alignment =
            ParticleSystemRenderSpace.View;

        _generatedSpikeMesh = CreateSpikeMesh();
        particleRenderer.mesh = _generatedSpikeMesh;

        Shader particleShader = Shader.Find(
            "Universal Render Pipeline/Particles/Unlit");

        if (particleShader == null)
        {
            particleShader = Shader.Find("Particles/Standard Unlit");
        }

        if (particleShader != null)
        {
            _generatedSpikeMaterial = new Material(particleShader);
            _generatedSpikeMaterial.name =
                "Runtime SavePoint Spike Material";
            _generatedSpikeMaterial.SetColor(
                BaseColorId,
                _spikeColor);
            particleRenderer.material = _generatedSpikeMaterial;
        }

        _sparkParticles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private Gradient CreateSpikeColorGradient()
    {
        Gradient gradient = new Gradient();
        Color brightColor = _spikeColor;

        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(brightColor, 0f),
                new GradientColorKey(brightColor, 0.35f),
                new GradientColorKey(brightColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.08f),
                new GradientAlphaKey(0.8f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });

        return gradient;
    }

    private AnimationCurve CreateSpikeWidthCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.12f, 1f),
            new Keyframe(0.65f, 0.65f),
            new Keyframe(1f, 0f));
    }

    private AnimationCurve CreateSpikeHeightCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.18f, 1f),
            new Keyframe(0.7f, 0.85f),
            new Keyframe(1f, 0f));
    }

    private Mesh CreateSpikeMesh()
    {
        Mesh mesh = new Mesh
        {
            name = "Runtime SavePoint Spike Mesh",
            vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(0.5f, 0f, 0f),
                new Vector3(0f, 1f, 0f)
            },
            uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 1f)
            },
            triangles = new[] { 0, 1, 2 }
        };

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDestroy()
    {
        if (_generatedSpikeMaterial != null)
        {
            Destroy(_generatedSpikeMaterial);
        }

        if (_generatedSpikeMesh != null)
        {
            Destroy(_generatedSpikeMesh);
        }
    }

    private IEnumerator TransitionEffect(bool isActive)
    {
        float startIntensity =
            _bottomLight != null ? _bottomLight.intensity : 0f;

        float targetIntensity =
            isActive ? _activeLightIntensity : 0f;

        Color startEmission =
            _magicCircleMaterial != null
                ? _magicCircleMaterial.GetColor(EmissionColorId)
                : Color.black;

        Color targetEmission =
            isActive
                ? _activeEmissionColor
                : _inactiveEmissionColor;

        Color startColumnColor = Color.clear;

        if (_lightColumnMaterial != null)
        {
            startColumnColor =
                _lightColumnMaterial.GetColor(BaseColorId);
        }

        float targetColumnAlpha = isActive ? 0.08f : 0f;
        float elapsedTime = 0f;

        while (elapsedTime < _fadeDuration)
        {
            elapsedTime += Time.deltaTime;

            float rate = Mathf.Clamp01(
                elapsedTime / _fadeDuration);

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

            if (_magicCircleMaterial != null)
            {
                Color emission = Color.Lerp(
                    startEmission,
                    targetEmission,
                    easedRate);

                _magicCircleMaterial.SetColor(
                    EmissionColorId,
                    emission);
            }

            if (_lightColumnMaterial != null)
            {
                Color columnColor = startColumnColor;
                columnColor.a = Mathf.Lerp(
                    startColumnColor.a,
                    targetColumnAlpha,
                    easedRate);

                _lightColumnMaterial.SetColor(
                    BaseColorId,
                    columnColor);
            }

            yield return null;
        }

        _transitionCoroutine = null;
    }
}
