using UnityEngine;

[DisallowMultipleComponent]
[ExecuteAlways]
public sealed class RimLightApplier : MonoBehaviour
{
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");

    [SerializeField] private RimLightSettings _settings;
    [SerializeField] private bool _includeInactive = true;
    [SerializeField] private bool _ignoreParticleRenderers = true;

    private MaterialPropertyBlock _properties;

    private void OnEnable()
    {
        Apply();
    }

    private void OnValidate()
    {
        Apply();
    }

    public void Apply()
    {
        if (_settings == null)
        {
            return;
        }

        _properties ??= new MaterialPropertyBlock();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(_includeInactive);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer target = renderers[i];
            if (target == null || ShouldSkip(target))
            {
                continue;
            }

            target.GetPropertyBlock(_properties);
            _properties.SetColor(RimColorId, _settings.RimColor);
            _properties.SetFloat(RimStrengthId, _settings.RimStrength);
            _properties.SetFloat(RimPowerId, _settings.RimPower);
            target.SetPropertyBlock(_properties);
        }
    }

    private bool ShouldSkip(Renderer target)
    {
        return _ignoreParticleRenderers && target is ParticleSystemRenderer;
    }
}
