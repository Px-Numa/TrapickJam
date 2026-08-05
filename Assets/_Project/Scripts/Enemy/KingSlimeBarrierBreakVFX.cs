using UnityEngine;
using UnityEngine.Rendering;

public sealed class KingSlimeBarrierBreakVFX : MonoBehaviour
{
    private Material _material;

    public static void Spawn(
        Vector3 position,
        Color color)
    {
        KingSlimeBarrierBlockVFX.Spawn(
            position,
            new Color(color.r, color.g, color.b, 0.95f),
            0.18f
        );

        GameObject effect = new GameObject(
            "KingSlimeBarrierBreak"
        );
        effect.transform.position = position;

        ParticleSystem particles =
            effect.AddComponent<ParticleSystem>();
        particles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );

        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.12f;
        main.loop = false;
        main.startLifetime =
            new ParticleSystem.MinMaxCurve(0.4f, 0.75f);
        main.startSpeed =
            new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSize =
            new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        main.startColor = color;
        main.gravityModifier = 0.35f;
        main.simulationSpace =
            ParticleSystemSimulationSpace.World;
        main.maxParticles = 48;

        ParticleSystem.EmissionModule emission =
            particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, 40)
        });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 3.15f;
        shape.radiusThickness = 0.08f;

        ParticleSystem.ColorOverLifetimeModule colorOverLife =
            particles.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(color, 0.18f),
                new GradientColorKey(color, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLife.color = gradient;

        KingSlimeBarrierBreakVFX lifecycle =
            effect.AddComponent<KingSlimeBarrierBreakVFX>();
        lifecycle.ConfigureRenderer(particles);
        particles.Play();
        Destroy(effect, 1.2f);
    }

    private void ConfigureRenderer(
        ParticleSystem particles)
    {
        ParticleSystemRenderer renderer =
            particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode =
            ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 2.6f;

        Shader shader = Shader.Find(
            "Universal Render Pipeline/Unlit"
        );
        if (shader == null)
        {
            shader = Shader.Find("Particles/Standard Unlit");
        }
        if (shader == null)
        {
            return;
        }

        _material = new Material(shader);
        _material.renderQueue = 3100;
        if (_material.HasProperty("_Surface"))
        {
            _material.SetFloat("_Surface", 1f);
        }
        if (_material.HasProperty("_SrcBlend"))
        {
            _material.SetFloat(
                "_SrcBlend",
                (float)BlendMode.SrcAlpha
            );
        }
        if (_material.HasProperty("_DstBlend"))
        {
            _material.SetFloat(
                "_DstBlend",
                (float)BlendMode.One
            );
        }
        if (_material.HasProperty("_ZWrite"))
        {
            _material.SetFloat("_ZWrite", 0f);
        }
        _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        renderer.sharedMaterial = _material;
    }

    private void OnDestroy()
    {
        if (_material != null)
        {
            Destroy(_material);
            _material = null;
        }
    }
}
