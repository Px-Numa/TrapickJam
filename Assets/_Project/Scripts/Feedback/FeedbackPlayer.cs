using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class FeedbackPlayer : MonoBehaviour
{
    private static FeedbackPlayer _instance;
    private Coroutine _hitStopRoutine;

    public static FeedbackPlayer Instance
    {
        get
        {
            if (_instance == null)
            {
                FeedbackPlayer existing = FindFirstObjectByType<FeedbackPlayer>();
                if (existing != null)
                {
                    _instance = existing;
                }
                else
                {
                    GameObject playerObject = new GameObject(nameof(FeedbackPlayer));
                    _instance = playerObject.AddComponent<FeedbackPlayer>();
                }
            }

            return _instance;
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public static void Play(FeedbackCue cue, Vector3 position)
    {
        Play(cue, position, Vector3.forward);
    }

    public static void Play(FeedbackCue cue, Vector3 position, Vector3 direction)
    {
        if (cue == null)
        {
            return;
        }

        Instance.PlayCue(cue, position, direction);
    }

    public void PlayCue(FeedbackCue cue, Vector3 position, Vector3 direction)
    {
        if (cue == null)
        {
            return;
        }

        if (cue.HasAudio)
        {
            PlayAudio(cue, position);
        }

        if (cue.HasEffect)
        {
            PlayEffect(cue, position, direction);
        }

        if (cue.HasHitStop)
        {
            PlayHitStop(cue.HitStopDuration, cue.HitStopTimeScale);
        }
    }

    private void PlayAudio(FeedbackCue cue, Vector3 position)
    {
        GameObject audioObject = new GameObject($"FeedbackAudio_{cue.AudioClip.name}");
        audioObject.transform.position = position;

        AudioSource source = audioObject.AddComponent<AudioSource>();
        source.clip = cue.AudioClip;
        source.volume = cue.Volume;
        source.spatialBlend = cue.SpatialBlend;
        source.pitch = GetPitch(cue.PitchRange);
        source.Play();

        float lifetime = cue.AudioClip.length / Mathf.Max(0.01f, Mathf.Abs(source.pitch));
        Destroy(audioObject, lifetime);
    }

    private void PlayEffect(FeedbackCue cue, Vector3 position, Vector3 direction)
    {
        Quaternion rotation = Quaternion.identity;
        if (cue.RotateEffectToDirection && direction.sqrMagnitude > 0.001f)
        {
            rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        ParticleSystem effect = Instantiate(
            cue.EffectPrefab,
            position + cue.EffectOffset,
            rotation
        );

        Destroy(effect.gameObject, GetParticleLifetime(effect));
    }

    private void PlayHitStop(float duration, float hitStopTimeScale)
    {
        if (duration <= 0f || TimeController.IsPaused)
        {
            return;
        }

        if (_hitStopRoutine != null)
        {
            StopCoroutine(_hitStopRoutine);
        }

        _hitStopRoutine = StartCoroutine(HitStopRoutine(duration, hitStopTimeScale));
    }

    private IEnumerator HitStopRoutine(float duration, float hitStopTimeScale)
    {
        float previousTimeScale = Time.timeScale;
        Time.timeScale = Mathf.Clamp01(hitStopTimeScale);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!TimeController.IsPaused)
        {
            Time.timeScale = previousTimeScale;
        }

        _hitStopRoutine = null;
    }

    private static float GetPitch(Vector2 pitchRange)
    {
        float min = Mathf.Min(pitchRange.x, pitchRange.y);
        float max = Mathf.Max(pitchRange.x, pitchRange.y);
        return Mathf.Approximately(min, max) ? min : Random.Range(min, max);
    }

    private static float GetParticleLifetime(ParticleSystem effect)
    {
        ParticleSystem.MainModule main = effect.main;
        return main.duration + main.startLifetime.constantMax;
    }
}
