using UnityEngine;

[DisallowMultipleComponent]
public sealed class IhoneCompanionLight : MonoBehaviour
{
    [Header("Follow")]
    [SerializeField] private Vector3 _anchorOffset = new Vector3(0.65f, 1.45f, -0.35f);
    [Min(0.01f)] [SerializeField] private float _followSmoothTime = 0.18f;

    [Header("Float")]
    [SerializeField] private Vector3 _floatAmplitude = new Vector3(0.08f, 0.12f, 0.05f);
    [Min(0f)] [SerializeField] private float _floatFrequency = 0.8f;
    [Min(0f)] [SerializeField] private float _pulseAmount = 0.08f;

    [Header("Light")]
    [SerializeField] private Color _coreColor = new Color(0.8f, 1.0f, 0.62f, 1.0f);
    [SerializeField] private Color _sparkColor = new Color(0.55f, 1.0f, 0.76f, 0.65f);
    [Min(0.01f)] [SerializeField] private float _orbSize = 0.12f;
    [Min(0f)] [SerializeField] private float _lightRange = 2.2f;
    [Min(0f)] [SerializeField] private float _lightIntensity = 1.1f;

    [Header("Talk Reaction")]
    [SerializeField] [Min(0.05f)] private float _talkBounceDuration = 1.05f;
    [SerializeField] [Min(0f)] private float _talkBounceHeight = 0.95f;
    [SerializeField] [Min(0f)] private float _talkSideMovement = 0.42f;
    [SerializeField] [Min(1f)] private float _talkScale = 2.6f;
    [SerializeField] [Min(0)] private int _talkSparkCount = 50;

    private Transform _orbRoot;
    private Light _pointLight;
    private ParticleSystem _sparkles;
    private Vector3 _followVelocity;
    private float _phase;
    private float _talkBounceRemaining;

    private void Awake()
    {
        _phase = Random.value * Mathf.PI * 2f;
        EnsureVisual();

        Vector3 startPosition = GetDesiredWorldPosition();
        _orbRoot.position = startPosition;
    }

    private void LateUpdate()
    {
        if (_orbRoot == null)
        {
            return;
        }

        Vector3 desiredPosition = GetDesiredWorldPosition();
        if (_talkBounceRemaining > 0f)
        {
            _talkBounceRemaining = Mathf.Max(0f, _talkBounceRemaining - Time.unscaledDeltaTime);
            float progress = 1f - _talkBounceRemaining / Mathf.Max(0.01f, _talkBounceDuration);
            float tripleHop = Mathf.Abs(Mathf.Sin(progress * Mathf.PI * 3f));
            float sideWiggle = Mathf.Sin(progress * Mathf.PI * 6f);
            desiredPosition += Vector3.up * tripleHop * _talkBounceHeight;
            desiredPosition += transform.right * sideWiggle * _talkSideMovement;
        }

        _orbRoot.position = Vector3.SmoothDamp(
            _orbRoot.position,
            desiredPosition,
            ref _followVelocity,
            _followSmoothTime
        );

        float pulse = 1f + Mathf.Sin((Time.time + _phase) * Mathf.PI * 2f * _floatFrequency * 0.6f) * _pulseAmount;
        float talkScale = 1f;
        if (_talkBounceRemaining > 0f)
        {
            float progress = 1f - _talkBounceRemaining / Mathf.Max(0.01f, _talkBounceDuration);
            talkScale = Mathf.Lerp(1f, _talkScale, Mathf.Sin(progress * Mathf.PI));
        }

        _orbRoot.localScale = Vector3.one * (_orbSize * pulse * talkScale);
        if (_talkBounceRemaining > 0f)
        {
            float progress = 1f - _talkBounceRemaining / Mathf.Max(0.01f, _talkBounceDuration);
            _orbRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(progress * Mathf.PI * 6f) * 24f);
        }
        else
        {
            _orbRoot.localRotation = Quaternion.identity;
        }

        if (_pointLight != null)
        {
            float talkIntensity = _talkBounceRemaining > 0f ? 2.2f : 1f;
            _pointLight.intensity = _lightIntensity * (0.9f + (pulse - 1f) * 0.8f) * talkIntensity;
        }
    }

    public void PlayTalkReaction()
    {
        EnsureVisual();
        _talkBounceRemaining = _talkBounceDuration;

        if (_sparkles != null && _talkSparkCount > 0)
        {
            _sparkles.Emit(_talkSparkCount);
        }
    }

    private Vector3 GetDesiredWorldPosition()
    {
        float time = Time.time + _phase;
        float vertical = Mathf.Sin(time * Mathf.PI * 2f * _floatFrequency) * _floatAmplitude.y;
        float side = Mathf.Sin(time * Mathf.PI * 2f * _floatFrequency * 0.55f + 1.2f) * _floatAmplitude.x;
        float forward = Mathf.Cos(time * Mathf.PI * 2f * _floatFrequency * 0.45f) * _floatAmplitude.z;

        Vector3 localOffset = _anchorOffset + new Vector3(side, vertical, forward);
        return transform.TransformPoint(localOffset);
    }

    private void EnsureVisual()
    {
        Transform existing = transform.Find("Ihone Companion Light");
        if (existing != null)
        {
            _orbRoot = existing;
            _pointLight = _orbRoot.GetComponentInChildren<Light>();
            _sparkles = _orbRoot.GetComponentInChildren<ParticleSystem>();
            return;
        }

        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "Ihone Companion Light";
        orb.transform.SetParent(transform, false);
        orb.transform.localScale = Vector3.one * _orbSize;
        _orbRoot = orb.transform;

        Collider orbCollider = orb.GetComponent<Collider>();
        if (orbCollider != null)
        {
            Destroy(orbCollider);
        }

        MeshRenderer renderer = orb.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            Material orbMaterial = CreateOrbMaterial();
            if (orbMaterial != null)
            {
                renderer.sharedMaterial = orbMaterial;
            }
        }

        _pointLight = orb.AddComponent<Light>();
        _pointLight.type = LightType.Point;
        _pointLight.color = _coreColor;
        _pointLight.range = _lightRange;
        _pointLight.intensity = _lightIntensity;
        _pointLight.shadows = LightShadows.None;

        _sparkles = CreateSparkles(orb.transform);
    }

    private Material CreateOrbMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Unlit/Color");
        }

        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            return null;
        }

        Material material = new Material(shader)
        {
            name = "Ihone Companion Light Runtime"
        };

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", _coreColor);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", _coreColor);
        }

        return material;
    }

    private ParticleSystem CreateSparkles(Transform parent)
    {
        GameObject sparklesObject = new GameObject("Ihone Sparkles");
        sparklesObject.transform.SetParent(parent, false);

        ParticleSystem particles = sparklesObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(_coreColor, _sparkColor);
        main.maxParticles = 90;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 8f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.75f;

        ParticleSystem.NoiseModule noise = particles.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.5f;
        noise.scrollSpeed = 0.2f;

        ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;

        return particles;
    }
}
