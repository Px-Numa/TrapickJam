using System.Collections;
using UnityEngine;

[RequireComponent(typeof(EnemyController))]
public class EnemyVFX : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private ParticleSystem _deathEffect;
    [SerializeField] private FeedbackCue _damageFeedback;
    [SerializeField] private FeedbackCue _deathFeedback;
    [SerializeField] private float _flashDuration = 0.08f;
    [SerializeField] private Color _flashPeakColor = Color.white;
    [SerializeField] private Color _flashAfterglowColor = new Color(1f, 0.24f, 0.12f);
    [SerializeField, Min(0f)] private float _flashPeakEmission = 4.2f;
    [SerializeField, Min(0f)] private float _flashAfterglowEmission = 1.3f;
    [SerializeField, Min(0f)] private float _flashAfterglowDuration = 0.14f;
    [SerializeField, Min(0f)] private float _comboPulseDelay = 0.035f;
    [SerializeField, Min(0f)] private float _comboPulseDuration = 0.045f;
    [SerializeField, Min(2)] private int _comboPulseStart = 3;
    [Header("Hit Reaction")]
    [SerializeField] private Transform _reactionRoot;
    [SerializeField] private Vector3 _hitSquashScaleMultiplier = new Vector3(1.15f, 0.85f, 1.15f);
    [SerializeField, Min(0f)] private float _hitSquashDuration = 0.06f;
    [SerializeField, Min(0f)] private float _hitRecoverDuration = 0.1f;
    [SerializeField, Min(0f)] private float _hitLift = 0.08f;
    [Header("Death Residue")]
    [SerializeField] private bool _spawnDeathResidue = true;
    [SerializeField] private Color _deathResidueColor = new Color(1f, 0.42f, 0.18f, 0.85f);
    [SerializeField, Min(0f)] private float _deathResidueDuration = 0.35f;
    [SerializeField, Min(0f)] private float _deathResidueStartSize = 0.45f;
    [SerializeField, Min(0)] private int _deathResidueBurstCount = 18;

    private EnemyController _enemy;
    private Renderer[] _renderers;
    private Material[][] _originalMaterials;
    // 各 Renderer の元の基本色。死亡猶予の明滅で「暗い側」を作るのに使う。
    private Color[] _originalBaseColors;
    private MaterialPropertyBlock _flashProperties;
    private Coroutine _flashCoroutine;
    private Coroutine _reactionCoroutine;
    // 死亡猶予（赤点滅）中に走り続けるループ。敵が破棄されるまで止まらない。
    private Coroutine _deathGraceCoroutine;
    private Vector3 _originalLocalPosition;
    private Vector3 _originalLocalScale;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        CacheRenderers();

        if (_reactionRoot != null)
        {
            _originalLocalPosition = _reactionRoot.localPosition;
            _originalLocalScale = _reactionRoot.localScale;
        }

        _enemy.OnDamaged += PlayHitFlash;
        _enemy.OnDied += PlayDeathEffect;
        _enemy.OnDeathGraceBegan += StartDeathGraceBlink;
    }

    private void OnDestroy()
    {
        if (_enemy != null)
        {
            _enemy.OnDamaged -= PlayHitFlash;
            _enemy.OnDied -= PlayDeathEffect;
            _enemy.OnDeathGraceBegan -= StartDeathGraceBlink;
        }
    }

    // 死亡猶予に入った瞬間から、敵が破棄されるまで赤点滅を続ける。
    // 被弾フラッシュとはマテリアルの上書き先（MaterialPropertyBlock）を共有するため、
    // フラッシュ中はループ側が描画を譲る（DeathGraceBlinkRoutine 参照）。
    private void StartDeathGraceBlink()
    {
        if (_deathGraceCoroutine != null)
        {
            return;
        }

        _deathGraceCoroutine = StartCoroutine(DeathGraceBlinkRoutine());
    }

    private IEnumerator DeathGraceBlinkRoutine()
    {
        OverkillSettings settings = OverkillSettings.Resolve();
        float elapsed = 0f;

        // 猶予が解けたら止める。通常は死亡＝敵の破棄で終わるが、
        // InitializeHealth() による使い回しなど猶予だけが解除される経路でも
        // 赤点滅が残り続けないようにする。
        while (_enemy != null && _enemy.IsDying)
        {
            // 被弾フラッシュ中は上書きを譲り、終わり次第このループが描画を取り戻す。
            if (_flashCoroutine != null)
            {
                yield return null;
                continue;
            }

            elapsed += Time.unscaledDeltaTime;

            float wave = 0.5f + 0.5f * Mathf.Sin(
                elapsed / settings.BlinkCycleDuration * Mathf.PI * 2f);

            ApplyDeathGraceBlink(settings, wave);

            yield return null;
        }

        // 被弾フラッシュが走っている最中に猶予が解けた場合は、そちらの復元に任せる。
        if (_flashCoroutine == null)
        {
            RestoreOriginal();
        }

        _deathGraceCoroutine = null;
    }

    private void PlayHitFlash()
    {
        // HPバー更新のため InitializeHealth も OnDamaged を通知するが、
        // それは被弾ではないため赤フラッシュとのけぞりを再生しない。
        if (_enemy.IsInitializingHealth)
        {
            return;
        }

        int combo = _enemy.ComboTracker != null ? _enemy.ComboTracker.CurrentCombo : 0;
        if (!_enemy.ConsumeSuppressNextDamageFeedback())
        {
            FeedbackPlayer.Play(_damageFeedback, transform.position, transform.forward, combo);
        }

        if (_flashCoroutine != null)
        {
            StopCoroutine(_flashCoroutine);
        }

        if (_reactionCoroutine != null)
        {
            StopCoroutine(_reactionCoroutine);
            RestoreReactionRoot();
        }

        _flashCoroutine = StartCoroutine(FlashRoutine(combo));
        _reactionCoroutine = StartCoroutine(HitReactionRoutine(combo));
    }

    private void PlayDeathEffect()
    {
        int combo = _enemy.ComboTracker != null ? _enemy.ComboTracker.CurrentCombo : 0;
        SpawnDeathResidue(combo);

        if (_deathFeedback != null)
        {
            FeedbackPlayer.Play(_deathFeedback, transform.position, transform.forward, combo);
        }
        else if (_deathEffect != null)
        {
            ParticleSystem effect = Instantiate(_deathEffect, transform.position, Quaternion.identity);
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }
    }

    private IEnumerator FlashRoutine(int combo)
    {
        // 死亡猶予（赤点滅）中の被弾は、白ではなく強い赤の閃光にする。
        // 白のまま出すと赤点滅と色が競合し、どちらの状態なのか読めなくなるため。
        bool isDying = _enemy != null && _enemy.IsDying;
        OverkillSettings overkill = isDying ? OverkillSettings.Resolve() : null;
        Color peakColor = isDying ? overkill.HitFlashColor : _flashPeakColor;
        Color afterglowColor = isDying ? overkill.HitFlashColor : _flashAfterglowColor;
        float basePeakEmission = isDying ? overkill.HitFlashEmission : _flashPeakEmission;

        float comboBoost = combo > 1 ? Mathf.Min((combo - 1) * 0.12f, 0.6f) : 0f;
        float peakDuration = Mathf.Max(0.001f, _flashDuration * (1f + comboBoost * 0.25f));
        float afterglowDuration = Mathf.Max(0.001f, _flashAfterglowDuration * (1f + comboBoost * 0.5f));
        float peakEmission = basePeakEmission * (1f + comboBoost);
        float afterglowEmission = _flashAfterglowEmission * (1f + comboBoost);

        ApplyFlash(peakColor, peakEmission);
        yield return new WaitForSecondsRealtime(peakDuration);

        if (combo >= _comboPulseStart)
        {
            ApplyFlash(afterglowColor, afterglowEmission);
            yield return new WaitForSecondsRealtime(_comboPulseDelay);

            ApplyFlash(peakColor, peakEmission * 0.75f);
            yield return new WaitForSecondsRealtime(_comboPulseDuration);
        }

        float elapsed = 0f;
        while (elapsed < afterglowDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / afterglowDuration);
            float intensity = 1f - t;
            float emission = Mathf.Lerp(0f, afterglowEmission, intensity);
            ApplyFlash(afterglowColor, emission);
            yield return null;
        }

        // 猶予中は元の色へ戻さない。次のフレームから赤点滅ループが描画を取り戻す。
        // 開始時ではなく現在の状態で判定する。致死打のフラッシュ（開始時点ではまだ猶予前）が
        // 終わるころには猶予に入っており、ここで戻すと赤点滅が1フレーム途切れるため。
        if (_enemy == null || !_enemy.IsDying)
        {
            RestoreOriginal();
        }

        _flashCoroutine = null;
    }

    private IEnumerator HitReactionRoutine(int combo)
    {
        if (_reactionRoot == null)
        {
            yield break;
        }

        float comboBoost = combo > 1 ? Mathf.Min((combo - 1) * 0.08f, 0.45f) : 0f;
        Vector3 liftedPosition = _originalLocalPosition + Vector3.up * (_hitLift * (1f + comboBoost));
        Vector3 boostedMultiplier = Vector3.Lerp(_hitSquashScaleMultiplier, _hitSquashScaleMultiplier * 1.08f, comboBoost);
        Vector3 squashScale = Vector3.Scale(_originalLocalScale, boostedMultiplier);
        float squashDuration = Mathf.Max(0.001f, _hitSquashDuration * (1f + comboBoost * 0.25f));
        float recoverDuration = Mathf.Max(0.001f, _hitRecoverDuration * (1f + comboBoost * 0.35f));

        float elapsed = 0f;
        while (elapsed < squashDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / squashDuration);
            _reactionRoot.localScale = Vector3.Lerp(_originalLocalScale, squashScale, t);
            _reactionRoot.localPosition = Vector3.Lerp(_originalLocalPosition, liftedPosition, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < recoverDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / recoverDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            _reactionRoot.localScale = Vector3.Lerp(squashScale, _originalLocalScale, eased);
            _reactionRoot.localPosition = Vector3.Lerp(liftedPosition, _originalLocalPosition, eased);
            yield return null;
        }

        RestoreReactionRoot();
        _reactionCoroutine = null;
    }

    private void SpawnDeathResidue(int combo)
    {
        if (!_spawnDeathResidue || _deathResidueDuration <= 0f || _deathResidueBurstCount <= 0)
        {
            return;
        }

        float comboBoost = combo > 1 ? Mathf.Min((combo - 1) * 0.08f, 0.5f) : 0f;
        GameObject residueObject = new GameObject("EnemyDeathResidue");
        residueObject.transform.position = transform.position + Vector3.up * 0.6f;

        ParticleSystem particles = residueObject.AddComponent<ParticleSystem>();

        // AddComponent 直後のパーティクルは自動再生中のため、再生中に duration を設定すると
        // コンソールに「Setting the duration while system is still playing」エラーが出る。
        // 演出自体は正常に動作しており実害はないが、エラー表示による混乱を防ぐため、
        // いったん停止してから設定し、末尾で明示的に再生し直す。
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.08f;
        main.loop = false;
        main.startLifetime = _deathResidueDuration * (1f + comboBoost * 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f + comboBoost);
        main.startSize = _deathResidueStartSize * (1f + comboBoost * 0.35f);
        main.startColor = _deathResidueColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(_deathResidueBurstCount * (1f + comboBoost)))
        });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.18f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(_deathResidueColor, 0f),
                new GradientColorKey(Color.white, 0.25f),
                new GradientColorKey(_deathResidueColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(_deathResidueColor.a, 0f),
                new GradientAlphaKey(_deathResidueColor.a * 0.8f, 0.3f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.4f),
            new Keyframe(0.25f, 1f),
            new Keyframe(1f, 0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        // 冒頭で停止させたぶんをここで再生開始する（バーストは time 0 のため即座に放出される）
        particles.Play();

        Destroy(residueObject, _deathResidueDuration * (1.6f + comboBoost * 0.4f));
    }

    private void ApplyFlash(Color color, float emissionIntensity)
    {
        if (_renderers == null) return;

        _flashProperties ??= new MaterialPropertyBlock();
        Color emissionColor = color * emissionIntensity;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null) continue;

            _flashProperties.Clear();
            _flashProperties.SetColor(BaseColorId, color);
            _flashProperties.SetColor(ColorId, color);
            _flashProperties.SetColor(EmissionColorId, emissionColor);
            target.SetPropertyBlock(_flashProperties);
        }
    }

    private void RestoreOriginal()
    {
        if (_renderers == null) return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null) continue;

            if (_originalMaterials != null && i < _originalMaterials.Length)
            {
                target.sharedMaterials = _originalMaterials[i];
            }

            target.SetPropertyBlock(null);
        }
    }

    private void RestoreReactionRoot()
    {
        if (_reactionRoot == null) return;
        _reactionRoot.localPosition = _originalLocalPosition;
        _reactionRoot.localScale = _originalLocalScale;
    }

    private void OnDisable()
    {
        RestoreOriginal();
        RestoreReactionRoot();
    }

    private void CacheRenderers()
    {
        _renderers = GetComponentsInChildren<Renderer>();
        _originalMaterials = new Material[_renderers.Length][];
        _originalBaseColors = new Color[_renderers.Length];

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null) continue;

            _originalMaterials[i] = target.sharedMaterials;
            _originalBaseColors[i] = ReadBaseColor(target.sharedMaterial);
            if (_reactionRoot == null)
            {
                _reactionRoot = target.transform;
            }
        }
    }

    // マテリアルの基本色を読む。URP Lit は _BaseColor、旧 Standard 系は _Color を使う。
    private static Color ReadBaseColor(Material material)
    {
        if (material == null)
        {
            return Color.white;
        }

        if (material.HasProperty(BaseColorId))
        {
            return material.GetColor(BaseColorId);
        }

        if (material.HasProperty(ColorId))
        {
            return material.GetColor(ColorId);
        }

        return Color.white;
    }

    // 死亡猶予の明滅を1フレーム分適用する。
    //
    // 低位相では「その敵の元の色を暗く落とした色」、高位相では設定の点滅色（赤）を使う。
    // 高位相の色だけで塗り替えると、元から赤い敵（FireChargerSlime）では色が変わらず点滅が見えない。
    // 明度の往復にすることで、ベース色が何色の敵でも点滅として読める。
    private void ApplyDeathGraceBlink(OverkillSettings settings, float wave)
    {
        if (_renderers == null) return;

        _flashProperties ??= new MaterialPropertyBlock();

        float emissionIntensity = Mathf.Lerp(
            settings.BlinkMinEmission,
            settings.BlinkMaxEmission,
            wave);

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null) continue;

            Color dark = _originalBaseColors[i] * settings.BlinkDarkFactor;
            dark.a = _originalBaseColors[i].a;

            Color color = Color.Lerp(dark, settings.BlinkColor, wave);
            Color emissionColor = settings.BlinkColor * emissionIntensity;

            _flashProperties.Clear();
            _flashProperties.SetColor(BaseColorId, color);
            _flashProperties.SetColor(ColorId, color);
            _flashProperties.SetColor(EmissionColorId, emissionColor);
            target.SetPropertyBlock(_flashProperties);
        }
    }
}
