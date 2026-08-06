using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Collider))]
public class DynamiteTrap : MonoBehaviour
{
    [SerializeField] private int _damage = 100;
    [SerializeField, Min(1)] private int _playerDamage = 2;
    [SerializeField] private float _explosionRadius = 3f;
    // 吹っ飛ばす水平距離（m）。減速度はこの距離と速度から内部で逆算する。
    [SerializeField, Min(0.01f)] private float _launchDistance = 3f;
    // 吹っ飛ばしの水平初速（m/s）。見た目の速さそのもの。
    // 飛距離を変えずに速度だけ落としたい場合は _launchSpeed を下げる
    // （減速度 = _launchSpeed² / (2 × _launchDistance) で逆算するため、距離は維持される）。
    [SerializeField, Min(0f)] private float _launchSpeed = 4f;
    // 吹っ飛ばし時に与える上方向の初速（打ち上げの勢い）。
    [SerializeField, Min(0f)] private float _launchVerticalSpeed = 1.8f;
    // 最低滞空時間（秒）。離地直後の isGrounded 誤検知を防ぐ。
    [SerializeField, Min(0f)] private float _launchMinAirTime = 0.15f;
    // 設置から点火までの遅延（秒）。
    // _autoIgniteOnPlaced が true のとき: 設置からこの秒数後に自動点火する（0 なら設置した瞬間に点火）。
    // _autoIgniteOnPlaced が false のとき: この秒数が経過するまでプレイヤー接触による点火を受け付けない。
    [SerializeField] private float _igniteDelayAfterPlaced = 0.5f;
    // true のとき、プレイヤーの接触を待たずに設置から _igniteDelayAfterPlaced 秒後に自動点火する。
    // false にすると従来の「踏んだら点火」（遅延経過後のプレイヤー接触で点火）に戻る。
    // 現仕様の DynamiteTrap.prefab は true ＋ 遅延 0 秒（＝設置直後に自動点火）。
    [SerializeField] private bool _autoIgniteOnPlaced = false;
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _igniteWarningFeedback;
    // 警告音の鳴らし始めの微調整（秒）。
    // 0 なら音の鳴り終わりが爆発とちょうど重なる。耳で合わせたいときだけ触る。
    [Tooltip("0 で音の終わりが爆発に重なる。プラスにすると早く鳴り始め、マイナスにすると遅く鳴り始める。")]
    [InspectorLabel("警告音の前倒し（秒）")]
    [SerializeField] private float _igniteWarningLeadAdjust = 0f;
    [SerializeField] private FeedbackCue _explosionFeedback;
    [Header("Explosion Warning")]
    [SerializeField, Min(0.1f)] private float _warningCenterRadius = 0.8f;
    [SerializeField, Min(0.02f)] private float _warningLineWidth = 0.18f;
    [SerializeField, Min(0.1f)] private float _warningPulsePeriod = 0.65f;
    [SerializeField, Min(0f)] private float _warningSurfaceOffset = 0.08f;
    [SerializeField] private Color _warningColor =
        new Color(1f, 0.15f, 0.05f, 0.9f);
    [Header("Progress Gauge")]
    [SerializeField] private CircularProgressGauge _progressGaugePrefab;
    [SerializeField] private Transform _progressGaugeTarget;
    [SerializeField] private CircularProgressGaugeStyle _explosionGaugeStyle = CircularProgressGaugeStyle.Danger();
    [Tooltip("爆発AnimationEventの時刻が取得できない場合だけ使うゲージ用の予備時間。")]
    [FormerlySerializedAs("_explosionDelay")]
    [SerializeField, Min(0.01f)] private float _explosionGaugeDurationFallback = 1.5f;

    private TrapInstance _trapInstance;
    private Collider _triggerCollider;
    private Renderer[] _renderers;
    private Coroutine _blinkCoroutine;
    private CircularProgressGauge _progressGauge;
    private KingSlimeLandingIndicator _explosionWarningIndicator;
    private float _placedTime;
    private float _igniteTime;
    private float _explosionGaugeDuration;
    private float _explosionEventClipTime;
    private bool _hasResolvedAnimatorStateSpeed;
    private bool _isIgnited;
    private bool _hasPlayedIgniteWarning;
    private bool _hasExploded;


    private static readonly int IgniteHash = Animator.StringToHash("Ignite");
    private static readonly int IgniteStateHash = Animator.StringToHash("Base Layer.Ignite");

    private void Awake()
    {
        _placedTime = Time.time;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
        _renderers = GetComponentsInChildren<Renderer>();
    }

    private void Update()
    {
        // 自動点火モード: 設置から遅延時間が経過したら、プレイヤー接触を待たず自動で点火する
        if (_autoIgniteOnPlaced && !_isIgnited && Time.time >= _placedTime + _igniteDelayAfterPlaced)
        {
            Ignite();
        }

        if (!_isIgnited || _hasExploded)
        {
            return;
        }

        UpdateExplosionGaugeDurationFromAnimatorState();
        TryPlayIgniteWarning();

        float elapsed = Time.time - _igniteTime;
        _progressGauge?.SetProgress(elapsed / _explosionGaugeDuration);
    }

    /// <summary>
    /// 爆発前の「カチカチ」音を、鳴り終わりが爆発と重なる時刻に鳴らす。
    ///
    /// 音は単発クリップなので、鳴らし始めた時刻とクリップ長で終わりが決まる。
    /// 一方で爆発の時刻はアニメーション側が決めるため、
    /// 「爆発までの残り時間 ＝ 音の長さ」になった瞬間が正しい開始位置になる。
    ///
    /// 以前はアニメーションイベントの位置に手で埋め込んでいたが、
    /// Ignite ステートの Speed（現在3）でクリップ上の秒数と実時間が食い違うため、
    /// 速度やクリップを変えるたびに手計算し直す必要があり、実際ズレていた。
    /// <see cref="_explosionGaugeDuration"/> は再生速度で割った実時間なので、
    /// これを基準にすれば速度やクリップを変えても自動で追従する。
    /// </summary>
    private void TryPlayIgniteWarning()
    {
        if (_hasPlayedIgniteWarning || _igniteWarningFeedback == null)
        {
            return;
        }

        float remaining = _explosionGaugeDuration - (Time.time - _igniteTime);
        if (remaining > GetIgniteWarningLeadTime())
        {
            return;
        }

        _hasPlayedIgniteWarning = true;
        FeedbackPlayer.Play(_igniteWarningFeedback, transform.position, transform.forward);
    }

    // 爆発の何秒前に鳴らし始めるか。音の実際の長さ（ピッチで伸縮する）に微調整を足したもの。
    private float GetIgniteWarningLeadTime()
    {
        AudioClip clip = _igniteWarningFeedback.AudioClip;
        if (clip == null)
        {
            return Mathf.Max(0f, _igniteWarningLeadAdjust);
        }

        // FeedbackPlayer はピッチを掛けて再生するため、鳴っている実時間はクリップ長÷ピッチになる。
        Vector2 pitchRange = _igniteWarningFeedback.PitchRange;
        float pitch = Mathf.Max(0.01f, (pitchRange.x + pitchRange.y) * 0.5f);

        return Mathf.Max(0f, clip.length / pitch + _igniteWarningLeadAdjust);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_isIgnited)
        {
            return;
        }

        // 自動点火モードでは接触点火は使わない（点火タイミングを設置後タイマーに一本化する）
        if (_autoIgniteOnPlaced)
        {
            return;
        }

        if (Time.time < _placedTime + _igniteDelayAfterPlaced)
        {
            return;
        }

        PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
        if (player == null)
        {
            return;
        }

        Ignite();
    }

    private void Ignite()
    {
        _isIgnited = true;
        _igniteTime = Time.time;
        _explosionGaugeDuration = ResolveExplosionGaugeDuration();
        _hasResolvedAnimatorStateSpeed = false;

        if (_trapInstance != null)
        {
            _trapInstance.SetPickupHighlighted(false, null);
            _trapInstance.DisableRecovery();
            _trapInstance.InitializeSourcePrefab(null);
        }

        if (_animator != null)
        {
            _animator.ResetTrigger(IgniteHash);
            _animator.SetTrigger(IgniteHash);
        }

        ShowExplosionWarning();
        StartProgressGauge();
    }

    public void StartBlinkFromAnimationEvent()
    {
        if (!_isIgnited || _hasExploded)
        {
            return;
        }

        if (_blinkCoroutine != null)
        {
            return;
        }

        _blinkCoroutine = StartCoroutine(BlinkUntilExplosion());
    }

    public void ExplodeFromAnimationEvent()
    {
        if (!_isIgnited || _hasExploded)
        {
            return;
        }

        _hasExploded = true;

        if (_triggerCollider != null)
        {
            _triggerCollider.enabled = false;
        }

        if (_blinkCoroutine != null)
        {
            StopCoroutine(_blinkCoroutine);
            _blinkCoroutine = null;
        }

        SetRenderersEnabled(false);
        HideExplosionWarning();
        CompleteProgressGauge();

        int maxCombo = DamageEnemiesInRange(out bool hitEnemy);
        DamagePlayersInRange();
        FeedbackPlayer.Play(
            _explosionFeedback,
            transform.position,
            transform.forward,
            maxCombo,
            hitEnemy
        );

        if (_trapInstance != null)
        {
            _trapInstance.Collect();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private int DamageEnemiesInRange(out bool hitEnemy)
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, _explosionRadius);
        HashSet<EnemyController> damagedEnemies = new HashSet<EnemyController>();

        foreach (Collider hit in hits)
        {
            EnemyController enemy = hit.GetComponentInParent<EnemyController>();
            if (enemy == null || !damagedEnemies.Add(enemy))
            {
                continue;
            }
        }

        hitEnemy = damagedEnemies.Count > 0;

        List<ComboTracker> comboTrackers = new List<ComboTracker>(damagedEnemies.Count);
        foreach (EnemyController enemy in damagedEnemies)
        {
            if (enemy != null && enemy.ComboTracker != null)
            {
                comboTrackers.Add(enemy.ComboTracker);
            }
        }

        int maxCombo = ComboTracker.IncrementComboGroup(comboTrackers);
        foreach (EnemyController enemy in damagedEnemies)
        {
            LaunchEnemy(enemy);
            if (_explosionFeedback != null)
            {
                enemy.SuppressNextDamageFeedback();
            }
            // グループコンボにより各敵の CurrentCombo は同じ値へ揃っている。
            // ComboTracker を持たない敵は 0（コンボ倍率なし）として扱う。
            int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
            bool damageApplied = _trapInstance != null &&
                _trapInstance.DealDamage(enemy, _damage, combo);
            if (!damageApplied && _explosionFeedback != null)
            {
                enemy.ConsumeSuppressNextDamageFeedback();
            }
        }

        return maxCombo;
    }

    private void DamagePlayersInRange()
    {
        Collider[] hits =
            Physics.OverlapSphere(
                transform.position,
                _explosionRadius,
                ~0,
                QueryTriggerInteraction.Collide
            );
        HashSet<PlayerHealth> damagedPlayers =
            new HashSet<PlayerHealth>();

        foreach (Collider hit in hits)
        {
            PlayerHealth player =
                hit.GetComponentInParent<PlayerHealth>();

            if (player != null &&
                damagedPlayers.Add(player))
            {
                player.TakeDamage(_playerDamage);
            }
        }
    }

    private void LaunchEnemy(EnemyController enemy)
    {
        Vector3 launchDirection = enemy.transform.position - transform.position;
        launchDirection.y = 0f;

        if (launchDirection.sqrMagnitude <= 0.001f)
        {
            launchDirection = transform.forward;
            launchDirection.y = 0f;
        }

        launchDirection.Normalize();

        // 到達距離 _launchDistance を保ったまま速度 _launchSpeed で吹っ飛ばすため、減速度を逆算する。
        // 距離 D = 初速² / (2 × 減速度) を減速度について解いたもの（_launchDistance は Min(0.01) で 0 除算を防ぐ）。
        float horizontalSpeed = _launchSpeed;
        float deceleration = _launchSpeed * _launchSpeed / (2f * _launchDistance);
        Vector3 initialVelocity = launchDirection * horizontalSpeed + Vector3.up * _launchVerticalSpeed;

        LaunchMovement movement = new LaunchMovement(
            initialVelocity,
            deceleration,
            0f
        );

        enemy.BeginExternalMovement(movement, _launchMinAirTime);
    }

    private IEnumerator BlinkUntilExplosion()
    {
        const float BlinkInterval = 0.08f;
        bool visible = true;

        while (!_hasExploded)
        {
            visible = !visible;
            SetRenderersEnabled(visible);
            yield return new WaitForSeconds(BlinkInterval);
        }
    }

    private void SetRenderersEnabled(bool enabled)
    {
        if (_renderers == null)
        {
            return;
        }

        foreach (Renderer renderer in _renderers)
        {
            if (renderer != null)
            {
                renderer.enabled = enabled;
            }
        }
    }

    private void StartProgressGauge()
    {
        Transform target = _progressGaugeTarget != null ? _progressGaugeTarget : transform;
        _explosionGaugeStyle.EnsureMinimumVisibility(1.15f, 92f);
        _progressGauge = CircularProgressGauge.Create(target, _explosionGaugeStyle, _progressGaugePrefab);
    }

    private float ResolveExplosionGaugeDuration()
    {
        float fallback = Mathf.Max(0.01f, _explosionGaugeDurationFallback);

        if (_animator == null || _animator.runtimeAnimatorController == null)
        {
            return fallback;
        }

        _explosionEventClipTime = 0f;
        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        foreach (AnimationClip clip in clips)
        {
            if (clip == null)
            {
                continue;
            }

            foreach (AnimationEvent animationEvent in clip.events)
            {
                if (animationEvent == null
                    || animationEvent.functionName != nameof(ExplodeFromAnimationEvent))
                {
                    continue;
                }

                _explosionEventClipTime = Mathf.Max(_explosionEventClipTime, animationEvent.time);
            }
        }

        if (_explosionEventClipTime <= 0f)
        {
            return fallback;
        }

        float playbackSpeed = Mathf.Abs(_animator.speed);
        if (playbackSpeed <= 0f)
        {
            return _explosionEventClipTime;
        }

        return Mathf.Max(0.01f, _explosionEventClipTime / playbackSpeed);
    }

    private void UpdateExplosionGaugeDurationFromAnimatorState()
    {
        if (_hasResolvedAnimatorStateSpeed
            || _animator == null
            || _explosionEventClipTime <= 0f)
        {
            return;
        }

        if (!TryGetIgniteStateInfo(out AnimatorStateInfo stateInfo))
        {
            return;
        }

        float stateSpeed = Mathf.Abs(stateInfo.speed * stateInfo.speedMultiplier);
        float animatorSpeed = Mathf.Abs(_animator.speed);
        float playbackSpeed = stateSpeed * animatorSpeed;

        if (playbackSpeed <= 0f)
        {
            return;
        }

        _explosionGaugeDuration = Mathf.Max(0.01f, _explosionEventClipTime / playbackSpeed);
        _hasResolvedAnimatorStateSpeed = true;
    }

    private bool TryGetIgniteStateInfo(out AnimatorStateInfo stateInfo)
    {
        stateInfo = default;

        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo nextStateInfo = _animator.GetNextAnimatorStateInfo(0);
            if (nextStateInfo.fullPathHash == IgniteStateHash
                || nextStateInfo.shortNameHash == IgniteHash)
            {
                stateInfo = nextStateInfo;
                return true;
            }
        }

        AnimatorStateInfo currentStateInfo = _animator.GetCurrentAnimatorStateInfo(0);
        if (currentStateInfo.fullPathHash == IgniteStateHash
            || currentStateInfo.shortNameHash == IgniteHash)
        {
            stateInfo = currentStateInfo;
            return true;
        }

        return false;
    }

    private void CompleteProgressGauge()
    {
        if (_progressGauge == null)
        {
            return;
        }

        _progressGauge.Complete();
        _progressGauge = null;
    }

    private void ShowExplosionWarning()
    {
        if (_explosionWarningIndicator == null)
        {
            _explosionWarningIndicator =
                KingSlimeLandingIndicator.Create(
                    name,
                    _explosionRadius,
                    _warningCenterRadius,
                    _warningLineWidth,
                    _warningPulsePeriod,
                    _warningColor
                );
        }

        _explosionWarningIndicator?.Show(
            transform.position +
            Vector3.up * _warningSurfaceOffset
        );
    }

    private void HideExplosionWarning()
    {
        _explosionWarningIndicator?.Hide();
    }

    private void OnDestroy()
    {
        if (_progressGauge != null)
        {
            _progressGauge.HideImmediate();
            _progressGauge = null;
        }

        if (_explosionWarningIndicator != null)
        {
            _explosionWarningIndicator.Dispose();
            _explosionWarningIndicator = null;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _explosionRadius);
    }
}
