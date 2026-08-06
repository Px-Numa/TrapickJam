using UnityEngine;

[CreateAssetMenu(fileName = "FeedbackCue", menuName = "TrapCollector/Feedback/Feedback Cue")]
public class FeedbackCue : ScriptableObject
{
    [Header("Sound")]
    [Tooltip("Played once when this cue is triggered.")]
    [SerializeField] private AudioClip _audioClip;
    [Tooltip("Volume used for the one-shot sound.")]
    [SerializeField, Range(0f, 2f)] private float _volume = 1f;
    [Tooltip("0 is 2D sound, 1 is fully 3D positional sound.")]
    [SerializeField, Range(0f, 1f)] private float _spatialBlend = 0f;
    [Tooltip("Random pitch range. Use (1, 1) for no variation.")]
    [SerializeField] private Vector2 _pitchRange = Vector2.one;

    [Header("Effect")]
    [Tooltip("Particle prefab spawned when this cue is triggered.")]
    [SerializeField] private ParticleSystem _effectPrefab;
    [Tooltip("World-space offset applied to the spawned effect.")]
    [SerializeField] private Vector3 _effectOffset;
    [Tooltip("Align the spawned effect to the caller-provided direction.")]
    [SerializeField] private bool _rotateEffectToDirection = true;
    [Tooltip("生成したパーティクルに FeedbackEffectSettings の倍率（大きさ・不透明度など）を掛ける。" +
             "ヒットエフェクトを見やすくするための強調で、プレハブ側は変更しない。")]
    [InspectorLabel("ヒット強調を適用")]
    [SerializeField] private bool _applyHitEmphasis;

    [Header("Light Pulse")]
    [Tooltip("Short-lived point light spawned at the feedback position.")]
    [SerializeField] private bool _spawnLightPulse;
    [Tooltip("Color of the short-lived point light.")]
    [SerializeField] private Color _lightPulseColor = Color.white;
    [Tooltip("Peak intensity of the short-lived point light.")]
    [SerializeField, Min(0f)] private float _lightPulseIntensity;
    [Tooltip("Range of the short-lived point light.")]
    [SerializeField, Min(0f)] private float _lightPulseRange = 4f;
    [Tooltip("Duration of the short-lived point light in unscaled seconds.")]
    [SerializeField, Min(0f)] private float _lightPulseDuration = 0.14f;
    [Tooltip("World-space offset applied to the spawned light.")]
    [SerializeField] private Vector3 _lightPulseOffset = new Vector3(0f, 0.65f, 0f);
    [Tooltip("Additional light intensity added per combo above the start value.")]
    [SerializeField, Min(0f)] private float _lightPulseBonusPerCombo;
    [Tooltip("Maximum additional light intensity from combo scaling.")]
    [SerializeField, Min(0f)] private float _maxLightPulseBonus;

    [Header("Hit Stop")]
    [Tooltip("Temporary time-scale slowdown duration in unscaled seconds.")]
    [SerializeField, Min(0f)] private float _hitStopDuration;
    [Tooltip("Time scale used during hit stop.")]
    [SerializeField, Range(0f, 1f)] private float _hitStopTimeScale = 0.05f;

    [Header("Camera Shake")]
    [Tooltip("Camera shake duration in unscaled seconds.")]
    [SerializeField, Min(0f)] private float _cameraShakeDuration;
    [Tooltip("Camera shake world-space offset strength.")]
    [SerializeField, Min(0f)] private float _cameraShakeStrength;
    [Tooltip("Camera shake noise speed.")]
    [SerializeField, Min(1f)] private float _cameraShakeFrequency = 35f;

    [Header("Impact Zoom")]
    [Tooltip("Temporary camera zoom duration in unscaled seconds.")]
    [SerializeField, Min(0f)] private float _cameraZoomDuration;
    [Tooltip("Zoom-in amount. Perspective cameras reduce field of view; orthographic cameras reduce orthographic size.")]
    [SerializeField, Min(0f)] private float _cameraZoomAmount;

    [Header("Combo Scaling")]
    [Tooltip("Combo count required before this cue starts becoming stronger.")]
    [SerializeField, Min(1)] private int _comboScalingStart = 2;
    [Tooltip("Additional hit stop duration added per combo above the start value.")]
    [SerializeField, Min(0f)] private float _hitStopBonusPerCombo = 0.005f;
    [Tooltip("Maximum additional hit stop duration from combo scaling.")]
    [SerializeField, Min(0f)] private float _maxHitStopBonus = 0.04f;
    [Tooltip("Additional camera shake strength added per combo above the start value.")]
    [SerializeField, Min(0f)] private float _cameraShakeBonusPerCombo = 0.02f;
    [Tooltip("Maximum additional camera shake strength from combo scaling.")]
    [SerializeField, Min(0f)] private float _maxCameraShakeBonus = 0.12f;

    public AudioClip AudioClip => _audioClip;
    public float Volume => _volume;
    public float SpatialBlend => _spatialBlend;
    public Vector2 PitchRange => _pitchRange;
    public ParticleSystem EffectPrefab => _effectPrefab;
    public Vector3 EffectOffset => _effectOffset;
    public bool RotateEffectToDirection => _rotateEffectToDirection;
    public bool ApplyHitEmphasis => _applyHitEmphasis;
    public Color LightPulseColor => _lightPulseColor;
    public float LightPulseRange => _lightPulseRange;
    public float LightPulseDuration => _lightPulseDuration;
    public Vector3 LightPulseOffset => _lightPulseOffset;
    public float HitStopDuration => _hitStopDuration;
    public float HitStopTimeScale => _hitStopTimeScale;
    public float CameraShakeDuration => _cameraShakeDuration;
    public float CameraShakeStrength => _cameraShakeStrength;
    public float CameraShakeFrequency => _cameraShakeFrequency;
    public float CameraZoomDuration => _cameraZoomDuration;
    public float CameraZoomAmount => _cameraZoomAmount;

    public bool HasAudio => _audioClip != null;
    public bool HasEffect => _effectPrefab != null;
    public bool HasLightPulse => _spawnLightPulse && _lightPulseIntensity > 0f && _lightPulseDuration > 0f && _lightPulseRange > 0f;
    public bool HasHitStop => _hitStopDuration > 0f;
    public bool HasCameraShake => _cameraShakeDuration > 0f && _cameraShakeStrength > 0f;
    public bool HasCameraZoom => _cameraZoomDuration > 0f && _cameraZoomAmount > 0f;

    public float GetHitStopDuration(int combo)
    {
        return _hitStopDuration + GetComboBonus(combo, _hitStopBonusPerCombo, _maxHitStopBonus);
    }

    public float GetCameraShakeStrength(int combo)
    {
        return _cameraShakeStrength + GetComboBonus(combo, _cameraShakeBonusPerCombo, _maxCameraShakeBonus);
    }

    public float GetLightPulseIntensity(int combo)
    {
        return _lightPulseIntensity + GetComboBonus(combo, _lightPulseBonusPerCombo, _maxLightPulseBonus);
    }

    private float GetComboBonus(int combo, float bonusPerCombo, float maxBonus)
    {
        if (combo < _comboScalingStart)
        {
            return 0f;
        }

        int comboSteps = combo - _comboScalingStart + 1;
        return Mathf.Min(maxBonus, comboSteps * bonusPerCombo);
    }

    private void OnValidate()
    {
        _pitchRange.x = Mathf.Clamp(_pitchRange.x, 0.01f, 3f);
        _pitchRange.y = Mathf.Clamp(_pitchRange.y, 0.01f, 3f);
    }
}
