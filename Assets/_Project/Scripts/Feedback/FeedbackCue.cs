using UnityEngine;

[CreateAssetMenu(fileName = "FeedbackCue", menuName = "TrapCollector/Feedback/Feedback Cue")]
public class FeedbackCue : ScriptableObject
{
    [Header("Sound")]
    [Tooltip("Played once when this cue is triggered.")]
    [SerializeField] private AudioClip _audioClip;
    [Tooltip("Volume used for the one-shot sound.")]
    [SerializeField, Range(0f, 1f)] private float _volume = 1f;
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

    [Header("Hit Stop")]
    [Tooltip("Temporary time-scale slowdown duration in unscaled seconds.")]
    [SerializeField, Min(0f)] private float _hitStopDuration;
    [Tooltip("Time scale used during hit stop.")]
    [SerializeField, Range(0f, 1f)] private float _hitStopTimeScale = 0.05f;

    public AudioClip AudioClip => _audioClip;
    public float Volume => _volume;
    public float SpatialBlend => _spatialBlend;
    public Vector2 PitchRange => _pitchRange;
    public ParticleSystem EffectPrefab => _effectPrefab;
    public Vector3 EffectOffset => _effectOffset;
    public bool RotateEffectToDirection => _rotateEffectToDirection;
    public float HitStopDuration => _hitStopDuration;
    public float HitStopTimeScale => _hitStopTimeScale;

    public bool HasAudio => _audioClip != null;
    public bool HasEffect => _effectPrefab != null;
    public bool HasHitStop => _hitStopDuration > 0f;

    private void OnValidate()
    {
        _pitchRange.x = Mathf.Clamp(_pitchRange.x, 0.01f, 3f);
        _pitchRange.y = Mathf.Clamp(_pitchRange.y, 0.01f, 3f);
    }
}
