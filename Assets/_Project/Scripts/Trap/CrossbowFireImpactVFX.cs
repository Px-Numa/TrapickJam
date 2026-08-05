using UnityEngine;

/// <summary>
/// Short-lived fiery bolt and spark burst shown where a fire crossbow hits.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LineRenderer))]
public sealed class CrossbowFireImpactVFX : MonoBehaviour
{
    [SerializeField, Min(0.05f)]
    private float _duration = 0.65f;
    [SerializeField, Min(0.01f)]
    private float _boltLength = 1.35f;
    [SerializeField, Min(0f)]
    private float _rearLength = 0.25f;
    [SerializeField]
    private ParticleSystem _sparks;

    private LineRenderer _line;
    private Color _startColor;
    private Color _endColor;
    private float _elapsed;
    private float _baseWidth;
    private static Material _sharedMaterial;

    public static void Create(
        Vector3 position,
        Vector3 direction)
    {
        GameObject root = new GameObject(
            "FireCrossbowImpact"
        );
        LineRenderer line =
            root.AddComponent<LineRenderer>();
        line.sharedMaterial = ResolveMaterial();
        line.positionCount = 2;
        line.useWorldSpace = false;
        line.widthMultiplier = 0.11f;
        line.numCapVertices = 4;
        line.numCornerVertices = 2;
        line.startColor =
            new Color(1f, 0.85f, 0.2f, 1f);
        line.endColor =
            new Color(1f, 0.06f, 0.01f, 0.85f);

        CrossbowFireImpactVFX effect =
            root.AddComponent<CrossbowFireImpactVFX>();
        GameObject sparksObject =
            new GameObject("FireSparks");
        sparksObject.transform.SetParent(
            root.transform,
            false
        );
        ParticleSystem sparks =
            sparksObject.AddComponent<ParticleSystem>();
        sparks.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );
        ConfigureSparks(sparks);
        sparks.GetComponent<ParticleSystemRenderer>()
            .sharedMaterial = ResolveMaterial();
        effect._sparks = sparks;
        effect.Show(position, direction);
    }

    private void Awake()
    {
        _line = GetComponent<LineRenderer>();
        _line.useWorldSpace = false;
        _line.enabled = false;
        enabled = false;
    }

    public void Show(Vector3 position, Vector3 direction)
    {
        if (direction.sqrMagnitude <= 0.001f)
        {
            direction = Vector3.forward;
        }

        transform.SetPositionAndRotation(
            position,
            Quaternion.LookRotation(
                direction.normalized,
                Vector3.up
            )
        );

        _line.SetPosition(
            0,
            Vector3.back * _rearLength
        );
        _line.SetPosition(
            1,
            Vector3.forward * _boltLength
        );

        _startColor = _line.startColor;
        _endColor = _line.endColor;
        _baseWidth = _line.widthMultiplier;
        _elapsed = 0f;
        _line.enabled = true;
        enabled = true;

        if (_sparks != null)
        {
            _sparks.Play(true);
        }
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(
            _elapsed / _duration
        );
        float alpha = 1f - progress;

        _line.widthMultiplier =
            _baseWidth *
            Mathf.Lerp(1f, 0.15f, progress);

        Color start = _startColor;
        start.a *= alpha;
        Color end = _endColor;
        end.a *= alpha;
        _line.startColor = start;
        _line.endColor = end;

        if (_elapsed >= _duration)
        {
            Destroy(gameObject);
        }
    }

    private static Material ResolveMaterial()
    {
        if (_sharedMaterial != null)
        {
            return _sharedMaterial;
        }

        Shader shader = Shader.Find(
            "Universal Render Pipeline/Unlit"
        );

        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        _sharedMaterial = new Material(shader)
        {
            name = "FireCrossbowImpact_Runtime",
            hideFlags = HideFlags.HideAndDontSave
        };

        Color color =
            new Color(1f, 0.08f, 0.01f, 1f);

        if (_sharedMaterial.HasProperty("_BaseColor"))
        {
            _sharedMaterial.SetColor("_BaseColor", color);
        }

        if (_sharedMaterial.HasProperty("_Color"))
        {
            _sharedMaterial.SetColor("_Color", color);
        }

        if (_sharedMaterial.HasProperty("_EmissionColor"))
        {
            _sharedMaterial.EnableKeyword("_EMISSION");
            _sharedMaterial.SetColor(
                "_EmissionColor",
                new Color(4f, 0.2f, 0.02f, 1f)
            );
        }

        return _sharedMaterial;
    }

    private static void ConfigureSparks(
        ParticleSystem sparks)
    {
        ParticleSystem.MainModule main = sparks.main;
        main.duration = 0.35f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime =
            new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startSpeed =
            new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
        main.startSize =
            new ParticleSystem.MinMaxCurve(0.045f, 0.13f);
        main.startColor =
            new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.08f, 0.01f, 1f),
                new Color(1f, 0.85f, 0.12f, 1f)
            );
        main.simulationSpace =
            ParticleSystemSimulationSpace.World;
        main.maxParticles = 32;

        ParticleSystem.EmissionModule emission =
            sparks.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(
            new[]
            {
                new ParticleSystem.Burst(0f, 18)
            }
        );

        ParticleSystem.ShapeModule shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = 0.06f;

        ParticleSystem.ColorOverLifetimeModule color =
            sparks.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(
                    new Color(1f, 0.85f, 0.15f),
                    0f
                ),
                new GradientColorKey(
                    new Color(1f, 0.04f, 0.01f),
                    1f
                )
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        color.color = gradient;
    }
}
