using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Runtime-only water droplets and a ground ring for the Water status.</summary>
public sealed class EnemyWaterStatusVisual : MonoBehaviour
{
    private static readonly Color WaterColor = new Color(0.15f, 0.72f, 1f, 0.78f);
    private static readonly Color HighlightColor = new Color(0.78f, 0.96f, 1f, 0.92f);
    private GameObject _root;
    private ParticleSystem _droplets;
    private Transform[] _waterBands;
    private Material _ringMaterial;
    private Material _particleMaterial;

    public void SetWet(bool wet)
    {
        EnsureVisual();
        if (_root != null)
        {
            _root.SetActive(wet);
        }
        if (_droplets == null)
        {
            return;
        }
        if (wet && !_droplets.isPlaying)
        {
            _droplets.Play(true);
        }
        else if (!wet)
        {
            _droplets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void EnsureVisual()
    {
        if (_root != null)
        {
            return;
        }

        _root = new GameObject("WaterStatusVisual");
        _root.transform.SetParent(transform, false);

        GameObject ringObject = new GameObject("WaterRing");
        ringObject.transform.SetParent(_root.transform, false);
        ringObject.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        LineRenderer ring = ringObject.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = 48;
        ring.startWidth = 0.065f;
        ring.endWidth = 0.065f;
        ring.startColor = WaterColor;
        ring.endColor = WaterColor;
        ring.shadowCastingMode = ShadowCastingMode.Off;
        ring.receiveShadows = false;
        Shader ringShader = Shader.Find("Sprites/Default");
        if (ringShader != null)
        {
            _ringMaterial = new Material(ringShader);
            ring.sharedMaterial = _ringMaterial;
        }
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / ring.positionCount;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * 0.72f, 0f, Mathf.Sin(angle) * 0.72f));
        }

        CreateWaterBands();

        GameObject dropletsObject = new GameObject("WaterDroplets");
        dropletsObject.transform.SetParent(_root.transform, false);
        dropletsObject.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        _droplets = dropletsObject.AddComponent<ParticleSystem>();
        var main = _droplets.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.065f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            HighlightColor,
            WaterColor);
        // Keep already-emitted droplets attached during hops and knockback.
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.gravityModifier = 0.55f;
        main.maxParticles = 48;
        var emission = _droplets.emission;
        emission.rateOverTime = 22f;
        var shape = _droplets.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.62f;
        ParticleSystemRenderer particleRenderer = _droplets.GetComponent<ParticleSystemRenderer>();
        particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        Shader particleShader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
        if (particleShader != null)
        {
            _particleMaterial = new Material(particleShader);
            particleRenderer.sharedMaterial = _particleMaterial;
        }

        _root.SetActive(false);
    }

    private void CreateWaterBands()
    {
        _waterBands = new Transform[3];
        for (int bandIndex = 0; bandIndex < _waterBands.Length; bandIndex++)
        {
            GameObject bandObject =
                new GameObject($"WaterBand_{bandIndex + 1}");
            bandObject.transform.SetParent(_root.transform, false);
            bandObject.transform.localPosition =
                Vector3.up * (0.42f + bandIndex * 0.42f);
            bandObject.transform.localRotation = Quaternion.Euler(
                18f + bandIndex * 19f,
                bandIndex * 57f,
                8f - bandIndex * 12f);

            LineRenderer band =
                bandObject.AddComponent<LineRenderer>();
            band.useWorldSpace = false;
            band.loop = true;
            band.positionCount = 40;
            band.startWidth = 0.045f;
            band.endWidth = 0.075f;
            band.startColor = HighlightColor;
            band.endColor = WaterColor;
            band.shadowCastingMode = ShadowCastingMode.Off;
            band.receiveShadows = false;
            if (_ringMaterial != null)
            {
                band.sharedMaterial = _ringMaterial;
            }

            float radius = 0.62f - bandIndex * 0.06f;
            for (int i = 0; i < band.positionCount; i++)
            {
                float angle =
                    i * Mathf.PI * 2f / band.positionCount;
                float ripple =
                    Mathf.Sin(angle * 3f + bandIndex) * 0.045f;
                band.SetPosition(
                    i,
                    new Vector3(
                        Mathf.Cos(angle) * (radius + ripple),
                        Mathf.Sin(angle * 2f + bandIndex) * 0.055f,
                        Mathf.Sin(angle) * (radius + ripple)));
            }

            _waterBands[bandIndex] = bandObject.transform;
        }
    }

    private void Update()
    {
        if (_root == null
            || !_root.activeSelf
            || _waterBands == null)
        {
            return;
        }

        for (int i = 0; i < _waterBands.Length; i++)
        {
            Transform band = _waterBands[i];
            if (band == null)
            {
                continue;
            }

            float direction = i % 2 == 0 ? 1f : -1f;
            band.Rotate(
                Vector3.up,
                direction * (75f + i * 22f) * Time.deltaTime,
                Space.Self);
            float pulse = 1f
                + Mathf.Sin(Time.time * 4.5f + i * 1.7f)
                * 0.055f;
            band.localScale = Vector3.one * pulse;
        }
    }

    private void OnDestroy()
    {
        if (_ringMaterial != null)
        {
            Destroy(_ringMaterial);
        }
        if (_particleMaterial != null)
        {
            Destroy(_particleMaterial);
        }
    }
}
