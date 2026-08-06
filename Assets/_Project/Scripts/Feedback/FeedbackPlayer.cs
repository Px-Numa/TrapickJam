using System.Collections;
using UnityEngine;

[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public class FeedbackPlayer : MonoBehaviour
{
    private static FeedbackPlayer _instance;
    private Coroutine _hitStopRoutine;
    private float _timeScaleBeforeHitStop = 1f;
    private float _shakeRemaining;
    private float _shakeDuration;
    private float _shakeStrength;
    private float _shakeFrequency;
    private float _shakeSeed;
    private Camera _shakeCamera;
    private Vector3 _lastShakeOffset;
    private float _zoomRemaining;
    private float _zoomDuration;
    private float _zoomAmount;
    private Camera _zoomCamera;
    private float _baseFieldOfView;
    private float _baseOrthographicSize;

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
        Play(cue, position, direction, 0);
    }

    public static void Play(FeedbackCue cue, Vector3 position, Vector3 direction, int combo)
    {
        Play(cue, position, direction, combo, true);
    }

    public static void Play(
        FeedbackCue cue,
        Vector3 position,
        Vector3 direction,
        int combo,
        bool playHitStop)
    {
        if (cue == null)
        {
            return;
        }

        Instance.PlayCue(cue, position, direction, combo, playHitStop);
    }

    public void PlayCue(FeedbackCue cue, Vector3 position, Vector3 direction)
    {
        PlayCue(cue, position, direction, 0);
    }

    public void PlayCue(FeedbackCue cue, Vector3 position, Vector3 direction, int combo)
    {
        PlayCue(cue, position, direction, combo, true);
    }

    public void PlayCue(
        FeedbackCue cue,
        Vector3 position,
        Vector3 direction,
        int combo,
        bool playHitStop)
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

        if (cue.HasLightPulse)
        {
            PlayLightPulse(cue, position, combo);
        }

        if (playHitStop && cue.HasHitStop)
        {
            PlayHitStop(cue.GetHitStopDuration(combo), cue.HitStopTimeScale);
        }

        if (cue.HasCameraShake)
        {
            PlayCameraShake(
                cue.CameraShakeDuration,
                cue.GetCameraShakeStrength(combo),
                cue.CameraShakeFrequency
            );
        }

        if (cue.HasCameraZoom)
        {
            PlayCameraZoom(cue.CameraZoomDuration, cue.CameraZoomAmount);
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

        if (cue.ApplyHitEmphasis)
        {
            ApplyHitEmphasis(effect);
        }

        // 寿命倍率を掛けたあとに破棄時間を測る必要があるため、強調の適用より後で計算する。
        Destroy(effect.gameObject, GetParticleLifetime(effect));
    }

    // 生成したインスタンスにだけ FeedbackEffectSettings の倍率を掛ける。
    // 共有されているプレハブ・マテリアルには触らないため、他の演出へ波及しない。
    private static void ApplyHitEmphasis(ParticleSystem effect)
    {
        FeedbackEffectSettings settings = FeedbackEffectSettings.Resolve();

        // 対象パーティクルはすべて scalingMode = Hierarchy のため、
        // ルートを拡大すれば粒のサイズも一緒に大きくなる。
        effect.transform.localScale *= settings.ScaleMultiplier;

        ParticleSystem[] systems = effect.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem system = systems[i];

            ParticleSystem.MainModule main = system.main;
            main.startColor = BoostGradient(main.startColor, settings);

            if (!Mathf.Approximately(settings.LifetimeMultiplier, 1f))
            {
                main.startLifetimeMultiplier *= settings.LifetimeMultiplier;
            }

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
            if (colorOverLifetime.enabled)
            {
                colorOverLifetime.color = BoostGradient(colorOverLifetime.color, settings);
            }
        }
    }

    // MinMaxGradient は色1つ・色2つ・グラデーション1つ・グラデーション2つの4形態を取りうるため、
    // 形態ごとに中身を取り出して倍率を掛け直す。
    private static ParticleSystem.MinMaxGradient BoostGradient(
        ParticleSystem.MinMaxGradient source,
        FeedbackEffectSettings settings)
    {
        switch (source.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(BoostColor(source.color, settings));

            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(
                    BoostColor(source.colorMin, settings),
                    BoostColor(source.colorMax, settings));

            case ParticleSystemGradientMode.Gradient:
                return new ParticleSystem.MinMaxGradient(BoostGradientKeys(source.gradient, settings));

            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(
                    BoostGradientKeys(source.gradientMin, settings),
                    BoostGradientKeys(source.gradientMax, settings));

            default:
                return source;
        }
    }

    private static Color BoostColor(Color color, FeedbackEffectSettings settings)
    {
        // アルファは 1 で頭打ち。RGB は加算合成のパーツを濃く見せるための明るさ調整。
        return new Color(
            color.r * settings.BrightnessBoost,
            color.g * settings.BrightnessBoost,
            color.b * settings.BrightnessBoost,
            Mathf.Clamp01(color.a * settings.OpacityBoost)
        );
    }

    private static Gradient BoostGradientKeys(Gradient source, FeedbackEffectSettings settings)
    {
        if (source == null)
        {
            return null;
        }

        GradientColorKey[] colorKeys = source.colorKeys;
        for (int i = 0; i < colorKeys.Length; i++)
        {
            Color boosted = colorKeys[i].color * settings.BrightnessBoost;
            colorKeys[i] = new GradientColorKey(boosted, colorKeys[i].time);
        }

        GradientAlphaKey[] alphaKeys = source.alphaKeys;
        for (int i = 0; i < alphaKeys.Length; i++)
        {
            float boosted = Mathf.Clamp01(alphaKeys[i].alpha * settings.OpacityBoost);
            alphaKeys[i] = new GradientAlphaKey(boosted, alphaKeys[i].time);
        }

        Gradient result = new Gradient();
        result.mode = source.mode;
        result.SetKeys(colorKeys, alphaKeys);
        return result;
    }

    private void PlayLightPulse(FeedbackCue cue, Vector3 position, int combo)
    {
        GameObject lightObject = new GameObject("FeedbackLightPulse");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.position = position + cue.LightPulseOffset;

        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = cue.LightPulseColor;
        light.range = cue.LightPulseRange;
        light.intensity = cue.GetLightPulseIntensity(combo);
        light.shadows = LightShadows.None;

        StartCoroutine(LightPulseRoutine(light, cue.LightPulseDuration));
        Destroy(lightObject, cue.LightPulseDuration + 0.1f);
    }

    private IEnumerator LightPulseRoutine(Light light, float duration)
    {
        if (light == null)
        {
            yield break;
        }

        float startIntensity = light.intensity;
        float elapsed = 0f;

        while (elapsed < duration && light != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, duration));
            light.intensity = startIntensity * (1f - Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }

        if (light != null)
        {
            Destroy(light.gameObject);
        }
    }

    private void PlayHitStop(float duration, float hitStopTimeScale)
    {
        if (duration <= 0f || TimeController.IsPaused)
        {
            return;
        }

        if (_hitStopRoutine == null)
        {
            _timeScaleBeforeHitStop = Time.timeScale < 0.99f ? 1f : Time.timeScale;
        }

        if (_hitStopRoutine != null)
        {
            StopCoroutine(_hitStopRoutine);
        }

        _hitStopRoutine = StartCoroutine(HitStopRoutine(duration, hitStopTimeScale));
    }

    private void PlayCameraShake(float duration, float strength, float frequency)
    {
        _shakeDuration = Mathf.Max(_shakeDuration, duration);
        _shakeRemaining = Mathf.Max(_shakeRemaining, duration);
        _shakeStrength = Mathf.Max(_shakeStrength, strength);
        _shakeFrequency = Mathf.Max(1f, frequency);
        _shakeSeed = Random.value * 100f;
    }

    private void PlayCameraZoom(float duration, float amount)
    {
        Camera targetCamera = Camera.main;
        if (targetCamera == null)
        {
            return;
        }

        if (_zoomCamera != targetCamera || _zoomRemaining <= 0f)
        {
            _zoomCamera = targetCamera;
            _baseFieldOfView = targetCamera.fieldOfView;
            _baseOrthographicSize = targetCamera.orthographicSize;
        }

        _zoomDuration = Mathf.Max(_zoomDuration, duration);
        _zoomRemaining = Mathf.Max(_zoomRemaining, duration);
        _zoomAmount = Mathf.Max(_zoomAmount, amount);
    }

    private void LateUpdate()
    {
        if (_shakeRemaining <= 0f && _zoomRemaining <= 0f && _lastShakeOffset == Vector3.zero)
        {
            return;
        }

        Camera targetCamera = Camera.main;
        if (targetCamera == null)
        {
            RestoreCameraShake();
            _shakeRemaining = 0f;
            _zoomRemaining = 0f;
            return;
        }

        if (_shakeCamera != null && _shakeCamera != targetCamera)
        {
            RestoreCameraShake();
        }

        if (_zoomRemaining > 0f && _zoomCamera != null && _zoomCamera != targetCamera)
        {
            RestoreCameraZoom();
        }

        UpdateCameraZoom(targetCamera);
        UpdateCameraShake(targetCamera);
    }

    private void UpdateCameraShake(Camera targetCamera)
    {
        if (_shakeRemaining <= 0f)
        {
            RestoreCameraShake();
            return;
        }

        if (_shakeCamera == null)
        {
            _shakeCamera = targetCamera;
        }

        if (_lastShakeOffset != Vector3.zero)
        {
            _shakeCamera.transform.position -= _lastShakeOffset;
            _lastShakeOffset = Vector3.zero;
        }

        _shakeRemaining = Mathf.Max(0f, _shakeRemaining - Time.unscaledDeltaTime);
        if (_shakeRemaining <= 0f)
        {
            _shakeDuration = 0f;
            _shakeStrength = 0f;
            RestoreCameraShake();
            return;
        }

        float progress = _shakeDuration > 0f ? 1f - (_shakeRemaining / _shakeDuration) : 1f;
        float damping = 1f - Mathf.Clamp01(progress);
        float time = Time.unscaledTime * _shakeFrequency;

        float x = (Mathf.PerlinNoise(_shakeSeed, time) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(_shakeSeed + 10f, time) - 0.5f) * 2f;
        _lastShakeOffset =
            (_shakeCamera.transform.right * x + _shakeCamera.transform.up * y) *
            (_shakeStrength * damping);

        _shakeCamera.transform.position += _lastShakeOffset;
    }

    private void UpdateCameraZoom(Camera targetCamera)
    {
        if (_zoomRemaining <= 0f || _zoomCamera != targetCamera)
        {
            return;
        }

        _zoomRemaining = Mathf.Max(0f, _zoomRemaining - Time.unscaledDeltaTime);
        float progress = _zoomDuration > 0f ? 1f - (_zoomRemaining / _zoomDuration) : 1f;
        float pulse = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);

        if (targetCamera.orthographic)
        {
            targetCamera.orthographicSize = Mathf.Max(0.01f, _baseOrthographicSize - _zoomAmount * pulse);
        }
        else
        {
            targetCamera.fieldOfView = Mathf.Max(1f, _baseFieldOfView - _zoomAmount * pulse);
        }

        if (_zoomRemaining <= 0f)
        {
            RestoreCameraZoom();
        }
    }

    private void RestoreCameraZoom()
    {
        if (_zoomCamera == null)
        {
            return;
        }

        if (_zoomCamera.orthographic)
        {
            _zoomCamera.orthographicSize = _baseOrthographicSize;
        }
        else
        {
            _zoomCamera.fieldOfView = _baseFieldOfView;
        }

        _zoomCamera = null;
        _zoomDuration = 0f;
        _zoomAmount = 0f;
    }

    private void RestoreCameraShake()
    {
        if (_shakeCamera != null && _lastShakeOffset != Vector3.zero)
        {
            _shakeCamera.transform.position -= _lastShakeOffset;
        }

        _shakeCamera = null;
        _lastShakeOffset = Vector3.zero;
    }

    private IEnumerator HitStopRoutine(float duration, float hitStopTimeScale)
    {
        Time.timeScale = Mathf.Clamp01(hitStopTimeScale);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!TimeController.IsPaused)
        {
            Time.timeScale = _timeScaleBeforeHitStop;
        }

        _hitStopRoutine = null;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            if (_hitStopRoutine != null && !TimeController.IsPaused)
            {
                Time.timeScale = _timeScaleBeforeHitStop;
            }

            RestoreCameraZoom();
            RestoreCameraShake();
            _instance = null;
        }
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
