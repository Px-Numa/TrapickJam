using UnityEngine;

/// <summary>
/// 設置直後のトラップを一定時間だけ「無効な半透明状態」に保ち、その後に実体化させるコンポーネント。
///
/// 設置動作そのものは即座に完了するが、実体化するまでの間はトラップが発動しない。
/// プレイヤーには半透明の見た目と円形ゲージ（水色）で待ち時間を伝える。
///
/// 責務は次の4点に限定する。
/// ・発動ゲート（<see cref="ITrapArmingTarget"/> 経由でトラップスクリプトを有効／無効にする）
/// ・半透明表示（ゴーストマテリアルへの差し替えと復帰）
/// ・実体化までの残り時間の可視化（<see cref="CircularProgressGauge"/>）
/// ・実体化した瞬間に既にトラップ範囲へ居座っていた敵の検出と発動
///
/// 注意：<c>[RequireComponent]</c> は付けないこと。
/// TrapGhostPreview.StripNonVisualComponents() が設置プレビュー生成時に
/// MonoBehaviour → Collider → Rigidbody の順で破棄するため、Collider 依存を宣言すると
/// Collider の破棄が Unity に拒否され、プレビューに当たり判定が残ってしまう
/// （同じ理由の注意書きが LaunchSettings.cs 冒頭にもある）。
/// </summary>
public class TrapArmingState : MonoBehaviour
{
    // 設置してから実体化するまでの秒数。トラップ種別ごとに Prefab の Inspector で調整する。
    // 0 以下にすると設置ディレイ自体が無効になり、従来どおり設置直後から発動可能になる。
    [SerializeField, Min(0f)] private float _armDuration = 0.6f;

    // 実体化ゲージを追従させる Transform。未設定なら自身の Transform を使う。
    // 平たいトラップなど、ゲージの高さを個別に調整したい場合に子オブジェクトを指定する。
    [SerializeField] private Transform _gaugeAnchor;

    // 実体化時の居座り敵チェックで使う OverlapBox の、TrapInstance.HalfExtents への加算余裕。
    // 判定がシビアで敵を取りこぼす場合にここを増やす。
    [SerializeField] private Vector3 _armCheckPadding = Vector3.zero;

    /// <summary>実体化前（設置ディレイ中）かどうか。</summary>
    public bool IsArming { get; private set; }

    // Awake でキャッシュする参照群。毎フレームの GetComponent を避けるため。
    private TrapInstance _trapInstance;
    private ITrapArmingTarget[] _armingTargets;
    private Renderer[] _renderers;

    // 設置ディレイ中に適用しているゴーストマテリアル一式。実体化時と破棄時に必ず解放する。
    private Material[][] _ghostMaterials;
    // 差し替え直前の sharedMaterials スナップショット。実体化時にここから復元する。
    private Material[][] _originalSharedMaterials;

    private CircularProgressGauge _gauge;
    private TrapArmingSettings _settings;
    private Collider[] _overlapBuffer;
    private float _elapsed;

    // 実体化した瞬間に鳴らす設置音。設置した瞬間ではなく「実体化して有効になった瞬間」に
    // 鳴らすことで、トラップが機能し始めたことを音でも伝える。
    private FeedbackCue _armCompleteFeedback;

    private void Awake()
    {
        _trapInstance = GetComponent<TrapInstance>();
        // インターフェース実装を子階層まで含めて取得する。
        // クロスボウのように、発動判定が子オブジェクト（SensorArea）にある構成へ対応するため。
        _armingTargets = GetComponentsInChildren<ITrapArmingTarget>(true);
        _renderers = GetComponentsInChildren<Renderer>(true);

        // ここでは設置ディレイを開始しない。
        // Awake 起点にすると、Scene へ手置きしたトラップやチュートリアルの配置物まで
        // ゲーム開始時に一斉に半透明化してしまうため、開始は BeginArming の明示呼び出しのみとする。
    }

    /// <summary>
    /// 設置ディレイを開始する。TrapPlacementController が設置直後に一度だけ呼ぶ。
    /// </summary>
    /// <param name="settings">ゲージ・敵検出の共有設定</param>
    /// <param name="ghostTemplateMaterial">半透明化に使うゴーストテンプレート（M_TrapGhostPreview）</param>
    /// <param name="ghostSettings">半透明の見た目設定。設置プレビューと同じ値を渡して見た目を揃える</param>
    /// <param name="armCompleteFeedback">実体化した瞬間に鳴らす設置音</param>
    /// <returns>
    /// 設置ディレイを開始した場合は true。
    /// ディレイが無効（_armDuration が 0 以下）などで開始しなかった場合は false を返すので、
    /// 呼び出し側はその場合に設置音を即時再生する。
    /// </returns>
    public bool BeginArming(
        TrapArmingSettings settings,
        Material ghostTemplateMaterial,
        GhostPreviewSettings ghostSettings,
        FeedbackCue armCompleteFeedback)
    {
        if (settings == null)
        {
            Debug.LogError("[TrapArmingState] TrapArmingSettings が null のため設置ディレイを開始できません。", this);
            return false;
        }

        // 二重開始を防ぐ（想定外の経路で複数回呼ばれても状態が壊れないようにする）。
        if (IsArming)
        {
            return false;
        }

        // ディレイ 0 以下は「設置ディレイ無効」を意味する。
        // 半透明化もゲージも行わず、従来どおり設置直後から発動可能な状態のままにする。
        if (_armDuration <= 0f)
        {
            return false;
        }

        _settings = settings;
        _armCompleteFeedback = armCompleteFeedback;
        _elapsed = 0f;
        IsArming = true;

        // トラップの発動を止める。Collider は設置可否判定に使われるため無効化しない。
        SetTargetsArmed(false);

        // ディレイ中は回収させない。
        _trapInstance?.SetPickupBlocked(true);

        ApplyGhostAppearance(ghostTemplateMaterial, ghostSettings);
        CreateGauge();

        return true;
    }

    private void Update()
    {
        if (!IsArming)
        {
            return;
        }

        // ポーズ中は TimeController が Time.timeScale を 0 にするため、
        // Time.deltaTime が 0 になり自動的に進行が止まる。
        _elapsed += Time.deltaTime;

        // _armDuration は BeginArming の時点で 0 より大きいことが保証されているため 0 除算にはならない。
        _gauge?.SetProgress(_elapsed / _armDuration);

        if (_elapsed >= _armDuration)
        {
            CompleteArming();
        }
    }

    /// <summary>
    /// 設置ディレイを終了し、トラップを実体化させる。
    /// 処理順が重要。居座り敵の発動でトラップ自身が破棄されうるため、
    /// 状態の後始末をすべて終えてから最後に発動チェックを行う。
    /// </summary>
    private void CompleteArming()
    {
        IsArming = false;

        RestoreOriginalAppearance();
        CompleteGauge();

        _trapInstance?.SetPickupBlocked(false);

        SetTargetsArmed(true);

        // 設置音は設置した瞬間ではなくここで鳴らす。
        // トラップが実際に機能し始めたタイミングを音でも伝えるため。
        if (_armCompleteFeedback != null)
        {
            FeedbackPlayer.Play(
                _armCompleteFeedback,
                transform.position,
                transform.forward
            );
        }

        // 最後に実行する。ここで発動するとトラップが Collect()（Destroy）されるため、
        // これより後ろに後始末を残すと処理されないまま破棄される。
        ActivateForOverlappingEnemies();
    }

    /// <summary>
    /// 全 Renderer をゴーストマテリアルへ差し替えて半透明化する。
    /// 復帰用のスナップショットは「差し替え直前」に取得する
    /// （Awake 時点の参照を保存すると、演出スクリプトが Awake で割り当てた
    /// マテリアルインスタンスを巻き戻して演出が消えるため）。
    /// </summary>
    private void ApplyGhostAppearance(Material ghostTemplateMaterial, GhostPreviewSettings ghostSettings)
    {
        if (ghostTemplateMaterial == null)
        {
            // テンプレート未設定でも発動ゲートとゲージは機能させたいので、半透明化だけ諦める。
            Debug.LogWarning(
                "[TrapArmingState] ゴーストテンプレートマテリアルが未設定のため、設置ディレイ中の半透明化を行いません。",
                this
            );
            return;
        }

        _originalSharedMaterials = TrapGhostMaterialFactory.CaptureSharedMaterials(_renderers);

        // 設置可（isValid: true）の見た目で生成する。設置プレビューの「置ける状態」と同じ青白リムになる。
        _ghostMaterials = TrapGhostMaterialFactory.CreateMaterialSet(
            _renderers,
            ghostTemplateMaterial,
            ghostSettings,
            true
        );

        TrapGhostMaterialFactory.ApplyMaterialSet(_renderers, _ghostMaterials);
    }

    /// <summary>
    /// 半透明化を解除して元のマテリアルへ戻し、生成したゴーストマテリアルを破棄する。
    /// </summary>
    private void RestoreOriginalAppearance()
    {
        TrapGhostMaterialFactory.ApplyMaterialSet(_renderers, _originalSharedMaterials);
        _originalSharedMaterials = null;

        TrapGhostMaterialFactory.DestroyMaterialSet(_ghostMaterials);
        _ghostMaterials = null;
    }

    private void CreateGauge()
    {
        Transform anchor = _gaugeAnchor != null ? _gaugeAnchor : transform;

        _settings.GaugeStyle.EnsureMinimumVisibility(
            _settings.GaugeMinWorldDiameter,
            _settings.GaugeMinScreenOffsetY
        );

        _gauge = CircularProgressGauge.Create(
            anchor,
            _settings.GaugeStyle,
            _settings.GaugePrefab
        );
    }

    /// <summary>
    /// ゲージを完了演出（ポップしてフェードアウト）で閉じる。
    /// 参照を null にしないと、直後の破棄で HideImmediate が呼ばれて演出が潰れる。
    /// </summary>
    private void CompleteGauge()
    {
        if (_gauge == null)
        {
            return;
        }

        _gauge.Complete();
        _gauge = null;
    }

    private void SetTargetsArmed(bool armed)
    {
        if (_armingTargets == null)
        {
            return;
        }

        for (int i = 0; i < _armingTargets.Length; i++)
        {
            // 発動によってコンポーネントが破棄されている可能性があるため null を確認する。
            if (_armingTargets[i] == null)
            {
                continue;
            }

            _armingTargets[i].SetTrapArmed(armed);
        }
    }

    /// <summary>
    /// 実体化の瞬間にトラップ範囲へ既に居座っている敵を検出し、発動させる。
    ///
    /// ディレイ中に踏み込んでそのまま留まっている敵には、発動可能になっても
    /// 再び OnTriggerEnter が飛んでこないため、この経路で明示的に発動させる必要がある。
    /// 検出範囲は TrapInstance.HalfExtents（設置可否判定と同じ寸法）に余裕を足したもの。
    /// </summary>
    private void ActivateForOverlappingEnemies()
    {
        if (_trapInstance == null || _armingTargets == null || _armingTargets.Length == 0)
        {
            return;
        }

        if (_overlapBuffer == null || _overlapBuffer.Length != _settings.MaxOverlapEnemies)
        {
            _overlapBuffer = new Collider[_settings.MaxOverlapEnemies];
        }

        // 敵の当たり判定は CharacterController（非トリガー）のため、トリガーは無視する。
        Vector3 halfExtents = _trapInstance.HalfExtents + _armCheckPadding;
        float checkHeight = Mathf.Max(halfExtents.y * 2f, 1.5f);
        Vector3 checkCenter =
            transform.position + transform.up * (checkHeight * 0.5f);
        halfExtents.y = checkHeight * 0.5f;

        int hitCount = Physics.OverlapBoxNonAlloc(
            checkCenter,
            halfExtents,
            _overlapBuffer,
            transform.rotation,
            _settings.EnemyLayerMask,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _overlapBuffer[i];

            if (hit == null)
            {
                continue;
            }

            for (int j = 0; j < _armingTargets.Length; j++)
            {
                if (_armingTargets[j] == null)
                {
                    continue;
                }

                // 各トラップの発動済みフラグが二重発動を防ぐため、
                // 複数の敵が重なっていても効果が重複することはない。
                _armingTargets[j].ForceActivateForOverlappingEnemy(hit);
            }
        }
    }

    private void OnDestroy()
    {
        // 実体化前に回収・爆風・シーン遷移などで破棄された場合の後始末。
        // マテリアルは new で複製したインスタンスのため、破棄しないとリークする。
        TrapGhostMaterialFactory.DestroyMaterialSet(_ghostMaterials);
        _ghostMaterials = null;

        // ゲージは自身とは別の GameObject のため、明示的に閉じないとシーンに残る。
        _gauge?.HideImmediate();
        _gauge = null;
    }
}
