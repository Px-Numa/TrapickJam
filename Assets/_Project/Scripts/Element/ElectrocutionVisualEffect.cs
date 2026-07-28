using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Runtime presentation for electrocution. It deliberately owns no gameplay:
/// damage, stun and chain selection remain in ElectrocutionReactionDefinition.
/// </summary>
public sealed class ElectrocutionVisualEffect : MonoBehaviour
{
    private enum EffectKind
    {
        Target,
        Chain
    }

    private EffectKind _kind;
    private Transform _first;
    private Transform _second;
    private Vector3 _firstFallback;
    private Vector3 _secondFallback;
    private float _delay;
    private float _duration;
    private float _auraDuration;
    private float _scale;
    private float _width;
    private Color _electricColor;
    private Color _coreColor;

    public static void PlayTarget(
        EnemyController target,
        float delay,
        float auraDuration,
        float scale,
        Color electricColor,
        Color coreColor)
    {
        if (target == null)
        {
            return;
        }

        GameObject effectObject =
            new GameObject("ElectrocutionTargetEffect");
        ElectrocutionVisualEffect effect =
            effectObject.AddComponent<ElectrocutionVisualEffect>();
        effect._kind = EffectKind.Target;
        effect._first = target.transform;
        effect._firstFallback = target.transform.position;
        effect._delay = Mathf.Max(0f, delay);
        effect._auraDuration = Mathf.Max(0f, auraDuration);
        effect._scale = Mathf.Max(0.1f, scale);
        effect._electricColor = electricColor;
        effect._coreColor = coreColor;
        effect.StartCoroutine(effect.Run());
    }

    public static void PlayChain(
        EnemyController origin,
        EnemyController target,
        float delay,
        float duration,
        float width,
        Color electricColor,
        Color coreColor)
    {
        if (origin == null || target == null)
        {
            return;
        }

        GameObject effectObject =
            new GameObject("ElectrocutionChainEffect");
        ElectrocutionVisualEffect effect =
            effectObject.AddComponent<ElectrocutionVisualEffect>();
        effect._kind = EffectKind.Chain;
        effect._first = origin.transform;
        effect._second = target.transform;
        effect._firstFallback = origin.transform.position;
        effect._secondFallback = target.transform.position;
        effect._delay = Mathf.Max(0f, delay);
        effect._duration = Mathf.Max(0.01f, duration);
        effect._width = Mathf.Max(0.01f, width);
        effect._electricColor = electricColor;
        effect._coreColor = coreColor;
        effect.StartCoroutine(effect.Run());
    }

    private IEnumerator Run()
    {
        if (_delay > 0f)
        {
            float elapsedDelay = 0f;
            while (elapsedDelay < _delay)
            {
                elapsedDelay += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        if (_kind == EffectKind.Target)
        {
            yield return PlayTargetEffect();
        }
        else
        {
            yield return PlayChainEffect();
        }

        Destroy(gameObject);
    }

    private IEnumerator PlayTargetEffect()
    {
        SpawnBurst(_first, _firstFallback);
        SpawnLight(_first, _firstFallback);

        ParticleSystem aura = CreateAura(_first, _firstFallback);
        if (aura != null)
        {
            aura.Play(true);
        }

        float elapsed = 0f;
        float lifetime = Mathf.Max(0.35f, _auraDuration);
        while (elapsed < lifetime)
        {
            elapsed += Time.unscaledDeltaTime;
            if (_first == null && elapsed >= 0.35f)
            {
                break;
            }

            yield return null;
        }

        if (aura != null)
        {
            aura.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(aura.gameObject, 0.5f);
        }
    }

    private IEnumerator PlayChainEffect()
    {
        LineRenderer outer = CreateLine(
            "ElectricArcOuter",
            _electricColor,
            _width);
        LineRenderer core = CreateLine(
            "ElectricArcCore",
            _coreColor,
            _width * 0.36f);

        const int pointCount = 14;
        outer.positionCount = pointCount;
        core.positionCount = pointCount;

        float elapsed = 0f;
        while (elapsed < _duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / _duration);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, progress);
            outer.widthMultiplier = fade;
            core.widthMultiplier = fade;
            UpdateArc(outer, core, pointCount, elapsed);
            yield return null;
        }

        Destroy(outer.gameObject);
        Destroy(core.gameObject);
    }

    private void UpdateArc(
        LineRenderer outer,
        LineRenderer core,
        int pointCount,
        float time)
    {
        Vector3 start = GetPosition(_first, _firstFallback)
            + Vector3.up * 0.8f;
        Vector3 end = GetPosition(_second, _secondFallback)
            + Vector3.up * 0.8f;
        Vector3 direction = end - start;
        Vector3 side = Vector3.Cross(
            direction.sqrMagnitude > 0.001f
                ? direction.normalized
                : Vector3.forward,
            Vector3.up);
        if (side.sqrMagnitude < 0.001f)
        {
            side = Vector3.right;
        }

        for (int i = 0; i < pointCount; i++)
        {
            float t = i / (float)(pointCount - 1);
            float envelope = Mathf.Sin(t * Mathf.PI);
            float noiseA = Mathf.PerlinNoise(
                i * 0.73f,
                time * 42f) - 0.5f;
            float noiseB = Mathf.PerlinNoise(
                i * 0.41f + 9f,
                time * 37f) - 0.5f;
            Vector3 point = Vector3.Lerp(start, end, t)
                + side * (noiseA * 0.55f * envelope)
                + Vector3.up * (noiseB * 0.35f * envelope);
            outer.SetPosition(i, point);
            core.SetPosition(i, point);
        }
    }

    private void SpawnBurst(
        Transform target,
        Vector3 fallback)
    {
        ParticleSystem burst = CreateParticleSystem(
            "ElectrocutionBurst",
            target,
            fallback,
            Vector3.up * 0.8f);
        ParticleSystem.MainModule main = burst.main;
        main.loop = false;
        main.duration = 0.18f;
        main.startLifetime =
            new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startSpeed =
            new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
        main.startSize =
            new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor =
            new ParticleSystem.MinMaxGradient(
                _coreColor,
                _electricColor);
        main.simulationSpace =
            ParticleSystemSimulationSpace.Local;
        main.maxParticles = 64;

        ParticleSystem.EmissionModule emission = burst.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, 42)
        });

        ParticleSystem.ShapeModule shape = burst.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.28f * _scale;

        ParticleSystemRenderer renderer =
            burst.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 4f;
        renderer.velocityScale = 0.25f;

        burst.Play(true);
        Destroy(burst.gameObject, 1f);
    }

    private ParticleSystem CreateAura(
        Transform target,
        Vector3 fallback)
    {
        ParticleSystem aura = CreateParticleSystem(
            "ElectrocutionStunAura",
            target,
            fallback,
            Vector3.up * 0.8f);
        ParticleSystem.MainModule main = aura.main;
        main.loop = true;
        main.duration = 0.5f;
        main.startLifetime =
            new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
        main.startSpeed =
            new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
        main.startSize =
            new ParticleSystem.MinMaxCurve(0.045f, 0.13f);
        main.startColor =
            new ParticleSystem.MinMaxGradient(
                _coreColor,
                _electricColor);
        main.simulationSpace =
            ParticleSystemSimulationSpace.Local;
        main.maxParticles = 48;

        ParticleSystem.EmissionModule emission = aura.emission;
        emission.rateOverTime = 36f;
        ParticleSystem.ShapeModule shape = aura.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.75f * _scale;

        ParticleSystemRenderer renderer =
            aura.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 2.5f;
        renderer.velocityScale = 0.15f;
        return aura;
    }

    private ParticleSystem CreateParticleSystem(
        string objectName,
        Transform target,
        Vector3 fallback,
        Vector3 localOffset)
    {
        GameObject particleObject = new GameObject(objectName);
        if (target != null)
        {
            particleObject.transform.SetParent(target, false);
            particleObject.transform.localPosition = localOffset;
        }
        else
        {
            particleObject.transform.position = fallback + localOffset;
        }
        ParticleSystem particles =
            particleObject.AddComponent<ParticleSystem>();
        particles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystemRenderer renderer =
            particles.GetComponent<ParticleSystemRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = CreateMaterial(_electricColor);
        return particles;
    }

    private void SpawnLight(
        Transform target,
        Vector3 fallback)
    {
        GameObject lightObject =
            new GameObject("ElectrocutionBurstLight");
        if (target != null)
        {
            lightObject.transform.SetParent(target, false);
            lightObject.transform.localPosition =
                Vector3.up * 0.8f;
        }
        else
        {
            lightObject.transform.position =
                fallback + Vector3.up * 0.8f;
        }
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = _coreColor;
        light.intensity = 7f * _scale;
        light.range = 5f * _scale;
        light.shadows = LightShadows.None;
        ElectrocutionLightFade fade =
            lightObject.AddComponent<ElectrocutionLightFade>();
        fade.Initialize(0.22f);
    }

    private LineRenderer CreateLine(
        string objectName,
        Color color,
        float width)
    {
        GameObject lineObject = new GameObject(objectName);
        lineObject.transform.SetParent(transform, false);
        LineRenderer line =
            lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.startWidth = width;
        line.endWidth = width * 0.7f;
        line.numCornerVertices = 2;
        line.numCapVertices = 2;
        line.startColor = color;
        line.endColor = color;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = CreateMaterial(color);
        return line;
    }

    private static Material CreateMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default")
            ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material material = shader != null
            ? new Material(shader)
            : null;
        if (material != null)
        {
            material.color = color;
        }
        return material;
    }

    private static Vector3 GetPosition(
        Transform target,
        Vector3 fallback)
    {
        return target != null ? target.position : fallback;
    }
}

/// <summary>Small self-contained unscaled fade used by the reaction flash.</summary>
public sealed class ElectrocutionLightFade : MonoBehaviour
{
    private Light _light;
    private float _duration;
    private float _initialIntensity;

    public void Initialize(float duration)
    {
        _light = GetComponent<Light>();
        _duration = Mathf.Max(0.01f, duration);
        _initialIntensity = _light != null ? _light.intensity : 0f;
        StartCoroutine(Fade());
    }

    private IEnumerator Fade()
    {
        float elapsed = 0f;
        while (elapsed < _duration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (_light != null)
            {
                _light.intensity = _initialIntensity
                    * (1f - Mathf.Clamp01(elapsed / _duration));
            }
            yield return null;
        }

        Destroy(gameObject);
    }
}
