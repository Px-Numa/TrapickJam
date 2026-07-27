using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Runtime-only water droplets and a ground ring for the Water status.</summary>
public sealed class EnemyWaterStatusVisual : MonoBehaviour
{
    private static readonly Color WaterColor = new Color(0.15f, 0.72f, 1f, 0.78f);
    private GameObject _root;
    private ParticleSystem _droplets;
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
        ring.startWidth = 0.035f;
        ring.endWidth = 0.035f;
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

        GameObject dropletsObject = new GameObject("WaterDroplets");
        dropletsObject.transform.SetParent(_root.transform, false);
        dropletsObject.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        _droplets = dropletsObject.AddComponent<ParticleSystem>();
        var main = _droplets.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
        main.startColor = WaterColor;
        main.gravityModifier = 0.55f;
        main.maxParticles = 28;
        var emission = _droplets.emission;
        emission.rateOverTime = 12f;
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
