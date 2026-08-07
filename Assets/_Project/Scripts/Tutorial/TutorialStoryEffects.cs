using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// チュートリアル導入専用の短い漫画表現と効果音をまとめる。
/// ゲームルールには触れず、プレイヤー位置を基準にした演出だけを担当する。
/// </summary>
[DisallowMultipleComponent]
public sealed class TutorialStoryEffects : MonoBehaviour
{
    private const int SampleRate = 44100;
    private const float SurpriseWorldScale = 0.0075f;

    private AudioSource _audioSource;
    private AudioClip _doorBangClip;
    private AudioClip _surpriseClip;
    private AudioClip _footstepClip;
    private RectTransform _surpriseRoot;
    private CanvasGroup _surpriseGroup;
    private RawImage _surpriseImage;
    private Material _surpriseMaterial;
    private CharacterController _characterController;
    private Coroutine _surpriseRoutine;
    private bool _ownsSurpriseClip = true;

    private void Awake()
    {
        _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = false;
        _audioSource.spatialBlend = 0f;
        _audioSource.ignoreListenerPause = true;
        _characterController = GetComponent<CharacterController>();

        _doorBangClip = CreateDoorBangClip();
        _surpriseClip = CreateSurpriseClip();
        _footstepClip = CreateFootstepClip();
        BuildSurpriseView();
    }

    private void OnDestroy()
    {
        Destroy(_doorBangClip);
        if (_ownsSurpriseClip)
        {
            Destroy(_surpriseClip);
        }
        Destroy(_footstepClip);
        Destroy(_surpriseMaterial);
    }

    public void ConfigureSurpriseStyle(Texture2D icon, Shader shader, AudioClip appearSound)
    {
        if (_surpriseImage != null && icon != null)
        {
            _surpriseImage.texture = icon;
        }

        if (_surpriseImage != null && shader != null)
        {
            Destroy(_surpriseMaterial);
            _surpriseMaterial = new Material(shader);
            _surpriseMaterial.SetColor("_OutlineColor", new Color(1f, 0.96f, 0.72f, 1f));
            _surpriseMaterial.SetFloat("_OutlineWidth", 5f);
            _surpriseImage.material = _surpriseMaterial;
        }

        if (appearSound != null)
        {
            if (_ownsSurpriseClip)
            {
                Destroy(_surpriseClip);
            }

            _surpriseClip = appearSound;
            _ownsSurpriseClip = false;
        }
    }

    public void PlayDoorBang()
    {
        _audioSource.PlayOneShot(_doorBangClip, 1f);
    }

    public void PlaySurprise()
    {
        _audioSource.PlayOneShot(_surpriseClip, 0.48f);

        if (_surpriseRoutine != null)
        {
            StopCoroutine(_surpriseRoutine);
        }

        _surpriseRoutine = StartCoroutine(SurpriseRoutine());
    }

    public IEnumerator PlayTravelFootsteps(int count, float interval)
    {
        int stepCount = Mathf.Max(0, count);
        WaitForSecondsRealtime wait = new(Mathf.Max(0.05f, interval));

        for (int i = 0; i < stepCount; i++)
        {
            _audioSource.pitch = i % 2 == 0 ? 0.88f : 1.02f;
            _audioSource.PlayOneShot(_footstepClip, 0.34f);
            yield return wait;
        }

        _audioSource.pitch = 1f;
    }

    private IEnumerator SurpriseRoutine()
    {
        _surpriseRoot.gameObject.SetActive(true);
        float duration = 0.72f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float pop = 1f - Mathf.Pow(1f - Mathf.Min(1f, t * 4f), 3f);
            float bounce = 1f + Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) * 0.28f;
            _surpriseRoot.localScale = Vector3.one * SurpriseWorldScale * pop * bounce;
            Vector3 topPoint = GetPlayerTopPoint();
            _surpriseRoot.position = topPoint + new Vector3(
                Mathf.Sin(t * Mathf.PI * 8f) * (1f - t) * 0.08f,
                0.34f + Mathf.Sin(t * Mathf.PI) * 0.28f,
                0f);
            if (Camera.main != null)
            {
                _surpriseRoot.rotation = Camera.main.transform.rotation;
            }
            _surpriseGroup.alpha = t < 0.72f ? 1f : 1f - (t - 0.72f) / 0.28f;
            yield return null;
        }

        _surpriseRoot.gameObject.SetActive(false);
        _surpriseRoutine = null;
    }

    private void BuildSurpriseView()
    {
        GameObject canvasObject = new("MeguSurpriseCue", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 80;

        _surpriseRoot = canvasObject.GetComponent<RectTransform>();
        _surpriseRoot.pivot = new Vector2(0.5f, 0f);
        _surpriseRoot.sizeDelta = new Vector2(96f, 96f);
        _surpriseRoot.position = GetPlayerTopPoint();
        _surpriseRoot.localScale = Vector3.one * SurpriseWorldScale;
        _surpriseGroup = canvasObject.GetComponent<CanvasGroup>();

        GameObject iconObject = new("BikkuriIcon", typeof(RectTransform), typeof(RawImage));
        iconObject.transform.SetParent(canvasObject.transform, false);
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(96f, 96f);

        _surpriseImage = iconObject.GetComponent<RawImage>();
        _surpriseImage.raycastTarget = false;

        _surpriseRoot.gameObject.SetActive(false);
    }

    private Vector3 GetPlayerTopPoint()
    {
        if (_characterController != null)
        {
            Bounds bounds = _characterController.bounds;
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }

        return transform.position + Vector3.up * 1.5f;
    }

    private static AudioClip CreateDoorBangClip()
    {
        return CreateClip("TutorialDoorBang", 0.34f, (time, progress) =>
        {
            float decay = Mathf.Pow(1f - progress, 3f);
            float low = Mathf.Sin(time * Mathf.PI * 2f * (72f - 22f * progress));
            float knock = Mathf.Sin(time * Mathf.PI * 2f * 185f) * Mathf.Exp(-time * 18f);
            return Mathf.Clamp((low * 0.78f + knock * 0.35f) * decay, -1f, 1f);
        });
    }

    private static AudioClip CreateSurpriseClip()
    {
        return CreateClip("TutorialSurprise", 0.19f, (time, progress) =>
        {
            float frequency = Mathf.Lerp(540f, 1120f, progress);
            float wave = Mathf.Sin(time * Mathf.PI * 2f * frequency);
            return wave * Mathf.Pow(1f - progress, 1.6f);
        });
    }

    private static AudioClip CreateFootstepClip()
    {
        return CreateClip("TutorialFootstep", 0.11f, (time, progress) =>
        {
            float noise = RandomNoise(Mathf.FloorToInt(time * SampleRate));
            float thump = Mathf.Sin(time * Mathf.PI * 2f * 95f);
            return (noise * 0.34f + thump * 0.66f) * Mathf.Pow(1f - progress, 2.4f);
        });
    }

    private static AudioClip CreateClip(string name, float duration, System.Func<float, float, float> sample)
    {
        int sampleCount = Mathf.Max(1, Mathf.CeilToInt(SampleRate * duration));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            samples[i] = sample((float)i / SampleRate, (float)i / sampleCount);
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float RandomNoise(int sampleIndex)
    {
        uint value = unchecked((uint)sampleIndex * 747796405u + 2891336453u);
        value = ((value >> ((int)(value >> 28) + 4)) ^ value) * 277803737;
        value = (value >> 22) ^ value;
        return value / (float)uint.MaxValue * 2f - 1f;
    }
}
