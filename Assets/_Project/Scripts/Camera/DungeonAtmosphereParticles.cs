using UnityEngine;

[DisallowMultipleComponent]
public class DungeonAtmosphereParticles : MonoBehaviour
{
    private const string DustName = "Toybox Light Dust";
    private const string WispName = "Purple Torch Wisps";
    private const string SparkleName = "Tiny Gold Sparkles";
    private static Material _generatedParticleMaterial;
    private static Texture2D _softParticleTexture;

    [SerializeField] private bool _enableParticles = true;
    [SerializeField] private bool _followMainCamera = true;
    [SerializeField, Min(0.0f)] private float _cameraForwardDistance = 12.0f;
    [SerializeField] private float _cameraUpOffset = 0.0f;
    [SerializeField] private Material _particleMaterial;

    [Header("Light Dust")]
    [SerializeField, Min(0.0f)] private float _dustRate = 12.0f;
    [SerializeField] private Color _dustColorA = new Color(1.0f, 0.92f, 0.58f, 0.24f);
    [SerializeField] private Color _dustColorB = new Color(0.9f, 0.82f, 1.0f, 0.18f);

    [Header("Purple Wisps")]
    [SerializeField, Min(0.0f)] private float _wispRate = 3.5f;
    [SerializeField] private Color _wispColorA = new Color(0.92f, 0.46f, 1.0f, 0.28f);
    [SerializeField] private Color _wispColorB = new Color(0.54f, 0.82f, 1.0f, 0.2f);

    [Header("Sparkles")]
    [SerializeField, Min(0.0f)] private float _sparkleRate = 1.4f;
    [SerializeField] private Color _sparkleColorA = new Color(1.0f, 0.88f, 0.42f, 0.5f);
    [SerializeField] private Color _sparkleColorB = new Color(1.0f, 0.58f, 0.95f, 0.36f);

    private ParticleSystem _dust;
    private ParticleSystem _wisps;
    private ParticleSystem _sparkles;

    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        EnsureParticles();
        ApplyEnabledState();
    }

    private void Start()
    {
        EnsureParticles();
        ApplyEnabledState();
    }

    private void LateUpdate()
    {
        if (_followMainCamera && Camera.main != null)
        {
            Transform cameraTransform = Camera.main.transform;
            transform.position =
                cameraTransform.position +
                cameraTransform.forward * _cameraForwardDistance +
                cameraTransform.up * _cameraUpOffset;
        }
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            EnsureParticles();
            ApplyEnabledState();
        }
    }

    [ContextMenu("Reset Rich Atmosphere Defaults")]
    public void ResetRichAtmosphereDefaults()
    {
        _enableParticles = true;
        _cameraForwardDistance = 12.0f;
        _cameraUpOffset = 0.0f;
        _dustRate = 12.0f;
        _dustColorA = new Color(1.0f, 0.92f, 0.58f, 0.24f);
        _dustColorB = new Color(0.9f, 0.82f, 1.0f, 0.18f);
        _wispRate = 3.5f;
        _wispColorA = new Color(0.92f, 0.46f, 1.0f, 0.28f);
        _wispColorB = new Color(0.54f, 0.82f, 1.0f, 0.2f);
        _sparkleRate = 1.4f;
        _sparkleColorA = new Color(1.0f, 0.88f, 0.42f, 0.5f);
        _sparkleColorB = new Color(1.0f, 0.58f, 0.95f, 0.36f);
        EnsureParticles();
        ApplyEnabledState();
    }

    private void EnsureParticles()
    {
        if (!gameObject.scene.IsValid())
        {
            return;
        }

        _dust = GetOrCreateParticleSystem(DustName);
        _wisps = GetOrCreateParticleSystem(WispName);
        _sparkles = GetOrCreateParticleSystem(SparkleName);

        ConfigureDust(_dust);
        ConfigureWisps(_wisps);
        ConfigureSparkles(_sparkles);
    }

    private ParticleSystem GetOrCreateParticleSystem(string systemName)
    {
        Transform child = transform.Find(systemName);
        if (child != null && child.TryGetComponent(out ParticleSystem existing))
        {
            return existing;
        }

        GameObject particleObject = new GameObject(systemName);
        particleObject.transform.SetParent(transform, false);
        return particleObject.AddComponent<ParticleSystem>();
    }

    private void ConfigureDust(ParticleSystem particles)
    {
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(_dustColorA, _dustColorB);
        main.maxParticles = 90;
        ApplySoftFade(particles);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = _dustRate;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(22.0f, 4.0f, 14.0f);

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.015f, 0.08f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = GetParticleMaterial();
        renderer.sortingFudge = 0.1f;
    }

    private void ConfigureWisps(ParticleSystem particles)
    {
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.46f);
        main.startColor = new ParticleSystem.MinMaxGradient(_wispColorA, _wispColorB);
        main.maxParticles = 40;
        ApplySoftFade(particles);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = _wispRate;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(20.0f, 4.0f, 14.0f);

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

        ParticleSystem.NoiseModule noise = particles.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.2f;

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = GetParticleMaterial();
        renderer.sortingFudge = 0.15f;
    }

    private void ConfigureSparkles(ParticleSystem particles)
    {
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(_sparkleColorA, _sparkleColorB);
        main.maxParticles = 12;
        ApplySoftFade(particles);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = _sparkleRate;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(18.0f, 4.0f, 12.0f);

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(
            1.0f,
            new AnimationCurve(
                new Keyframe(0.0f, 0.0f),
                new Keyframe(0.25f, 1.0f),
                new Keyframe(1.0f, 0.0f)
            )
        );

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = GetParticleMaterial();
        renderer.sortingFudge = 0.2f;
    }

    private void ApplyEnabledState()
    {
        SetParticleState(_dust, _enableParticles);
        SetParticleState(_wisps, _enableParticles);
        SetParticleState(_sparkles, _enableParticles);
    }

    private Material GetParticleMaterial()
    {
        if (_generatedParticleMaterial == null)
        {
            if (_particleMaterial != null)
            {
                _generatedParticleMaterial = new Material(_particleMaterial);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null)
                {
                    shader = Shader.Find("Sprites/Default");
                }

                _generatedParticleMaterial = new Material(shader);
            }

            _generatedParticleMaterial.name = "Generated Dungeon Atmosphere Particle";
            _generatedParticleMaterial.hideFlags = HideFlags.HideAndDontSave;
        }

        EnsureSoftParticleTexture(_generatedParticleMaterial);
        return _generatedParticleMaterial;
    }

    private static void ApplySoftFade(ParticleSystem particles)
    {
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(
            new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(Color.white, 0.0f),
                    new GradientColorKey(Color.white, 1.0f)
                },
                alphaKeys = new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(1.0f, 0.18f),
                    new GradientAlphaKey(0.8f, 0.7f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            }
        );
    }

    private static void EnsureSoftParticleTexture(Material material)
    {
        if (material == null)
        {
            return;
        }

        if (_softParticleTexture == null)
        {
            _softParticleTexture = CreateSoftParticleTexture();
        }

        material.mainTexture = _softParticleTexture;

        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", _softParticleTexture);
        }
    }

    private static Texture2D CreateSoftParticleTexture()
    {
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Generated Soft Particle",
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2.0f - 1.0f;
                float v = (y + 0.5f) / size * 2.0f - 1.0f;
                float distance = Mathf.Sqrt(u * u + v * v);
                float alpha = Mathf.Clamp01(1.0f - distance);
                alpha *= alpha;
                texture.SetPixel(x, y, new Color(1.0f, 1.0f, 1.0f, alpha));
            }
        }

        texture.Apply(false, true);
        return texture;
    }

    private static void SetParticleState(ParticleSystem particles, bool shouldPlay)
    {
        if (particles == null)
        {
            return;
        }

        if (shouldPlay)
        {
            if (!particles.isPlaying)
            {
                particles.Play();
            }
        }
        else
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
