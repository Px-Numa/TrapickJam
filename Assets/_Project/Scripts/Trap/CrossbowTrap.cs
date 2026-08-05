using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

// 前方（transform.forward）の細長い監視エリア（SensorArea 子のトリガー）に侵入した敵を、
// エリア中心線上へワープさせてから外側方向へ低空水平に吹っ飛ばすクロスボウトラップ。
// 矢は描画せず、CrossbowBeamVisual（光の線）と FeedbackCue のヒット演出、
// および弦リリースの発射アニメーション（並行再生）で「超高速の矢に撃ち抜かれた」ことを表現する。
//
// 吹っ飛ばしはワープ位置を起点とした固定距離（_launchDistance）。
// 飛距離から初速・減速度を逆算する方式は DynamiteTrap.LaunchEnemy を踏襲。
// 他のトラップと違い、発動しても消滅しない特別仕様。何度でも発動できる。
// ただし発動直後は _fireCooldownDuration 秒の発動不可インターバルに入り、連射を防ぐ
// （中心線の点線を消して待機不可を視覚的に伝える）。インターバル中も回収は可能。
//
// 発動対象の扱いは初回と再発動で異なる：
// ・初回（設置時）は、設置した時点で既に監視範囲内にいた敵も撃つ
// ・2 発目以降は、新たに監視範囲へ入ってきた敵だけを撃つ（居座り続けている敵は撃たない）
//
// コライダー構成（本体と監視エリアの分離）：
// ・ルート（Trap レイヤー）: 本体サイズの回収受付用トリガー。TrapPlacementController の回収判定はこれだけを拾う。
// ・SensorArea 子（TrapSensor レイヤー）: 6m 監視トリガー。CrossbowSensorRelay が OnSensorDetected へ中継する。
//   Trap レイヤーから外すことで、回収判定・設置ブロック判定・アイコン撮影が監視エリアに影響されない。
//
// LaunchSettings / ILaunchPreviewProvider は意図的に付けない：
// シェブロン予告線の代わりに、エリア中心線の点線クアッド（常時表示）でプレイヤーへ攻撃範囲を明示する仕様のため。
// （RequireComponent は TrapGhostPreview の破棄順問題を招くため使わない。詳細は LaunchSettings.cs 冒頭コメント参照）
public class CrossbowTrap : MonoBehaviour, ITrapVisualSetup
{
    private const string GoldAccentMaterialName =
        "MAT_Antique_Gold";

    [Header("戦闘")]
    [SerializeField] private int _damage = 1;               // 与えるダメージ量（Move カテゴリなので低め）
    [SerializeField] private float _stunDuration = 2f;      // 命中した敵に予約するスタン継続時間（秒）
    [SerializeField] private FeedbackCue _hitFeedback;      // ヒット時の演出（SE・パーティクル・ヒットストップ等）

    [Header("監視エリア寸法")]
    [SerializeField] private float _areaLength = 6f;        // 監視エリアの長さ（m）。エリア始端から前方へ伸びる
    [SerializeField] private float _areaWidth = 1f;         // 監視エリアの幅（m）
    [SerializeField] private float _areaHeight = 1.5f;      // 監視エリアの高さ（m）。敵の背丈をカバーする
    [SerializeField] private float _areaStartOffset = 0.75f; // ルート原点→エリア始端の距離（m）。本体（1.5m 四方）の半分
    // SensorArea 子（TrapSensor レイヤー）の監視トリガー。イベントは CrossbowSensorRelay 経由で届く
    [SerializeField] private BoxCollider _sensorCollider;

    [Header("ワープ")]
    [SerializeField] private float _warpForwardMargin = 0.5f; // エリア始端からの最小ワープ距離（m）。本体へのめり込み防止

    [Header("吹っ飛ばし")]
    [SerializeField, Min(0.01f)] private float _launchDistance = 3f;      // ワープ位置（被弾位置）からの固定飛距離（m）。減速度はこの距離と速度から逆算する
    [SerializeField, Min(0f)] private float _launchSpeed = 4f;            // 吹っ飛びの水平初速（m/s）。距離を保ったまま速度だけ変えたい場合はここを調整する
    [SerializeField] private float _launchVerticalSpeed = 2.5f; // 吹っ飛び時の垂直初速（m/s）。低空水平の軌道にするため低めに設定
    [SerializeField] private float _launchMinAirTime = 0.15f;  // 最低滞空時間（秒）。着地判定による即終了を防ぐ

    [Header("発動")]
    // 設置直後の発動防止は、全トラップ共通の設置ディレイ（TrapArmingState）へ一本化した。
    // ディレイ中は CrossbowSensorRelay が無効化されるため、ここでの時間判定は不要。
    // 発動してから次に発動できるようになるまでの待機時間（秒）。
    // このトラップは発動しても消滅しないため、連射を防ぐインターバルとして機能する
    [Min(0f)] [SerializeField] private float _fireCooldownDuration = 0.5f;

    [Header("ビジュアル")]
    [SerializeField] private Transform _centerLineTransform; // エリア中心線の点線クアッド（常時表示。発射時に非表示化）
    [SerializeField] private float _centerLineHeight = 0.5f; // 中心線点線の空中高さ（ルートローカル基準、m）
    [SerializeField] private float _centerLineWidth = 0.1f;  // 中心線点線の幅（m）
    [SerializeField] private CrossbowBeamVisual _beamPrefab; // 矢の軌跡を表す光の線 Prefab
    [SerializeField] private Transform _muzzle;              // ビームの始点となる発射口
    [SerializeField] private float _beamHitHeight = 0.6f;    // ビーム終点の敵ワープ位置からの高さ（m）。敵の胴体あたりを狙う
    [SerializeField] private Animator _animator;             // 発射アニメーション用。Crossbow 子（fbx）に付与し Fire トリガーで再生
    [SerializeField] private bool _useFireImpact;
    [FormerlySerializedAs("_bodyMaterialOverride")]
    [SerializeField] private Material _accentMaterialOverride;

    // 吹っ飛び所要時間の下限値（秒）。Inspector で 0 以下が設定された場合の 0 除算防止

    private BoxCollider _pickupCollider;         // ルートの本体サイズ回収受付用トリガー（Awake でキャッシュ）
    private TrapInstance _trapInstance;          // 回収・破棄と、属性込みダメージ適用（DealDamage）を担うトラップ本体情報
    private bool _isOnCooldown;                  // 発動不可インターバル中かどうか。同フレーム複数侵入時の二重発動ガードも兼ねる

    // 居座り検知（OnTriggerStay）による発動を許可するか。
    // 設置直後は true で、「設置した時点で既に監視範囲内にいた敵」も撃てるようにする
    // （設置ディレイ中は中継コンポーネントごと無効化されており、明けても再エンターが飛んでこないため
    //   この経路が無いと取りこぼす）。初回の発動を終えた時点で false にし、
    // 以降の再発動は新規侵入（OnTriggerEnter）のみを対象とする。
    private bool _allowStayDetection = true;

    private static readonly int FireHash = Animator.StringToHash("Fire");

    // インターバル待機用の WaitForSeconds。発動のたびに new すると GC を生むため、
    // 待機時間が変わったときだけ作り直して使い回す（CLAUDE.md のコルーチン規約）
    private WaitForSeconds _cooldownWait;
    private float _cachedCooldownDuration = -1f;

    private void Awake()
    {
        // 監視トリガーは SensorArea 子に分離してあるため、Inspector 参照の未設定を早期に検知する
        if (_sensorCollider == null)
        {
            Debug.LogError("CrossbowTrap: 監視エリア用の _sensorCollider が設定されていません。SensorArea 子の BoxCollider を割り当ててください。", this);
        }
        else
        {
            _sensorCollider.isTrigger = true;
        }

        // ルートに残る BoxCollider は本体サイズの回収受付用トリガーのみ（センサーは子へ移設済みのため一意に取得できる）
        _pickupCollider = GetComponent<BoxCollider>();
        if (_pickupCollider == null)
        {
            Debug.LogError("CrossbowTrap: 回収受付用の BoxCollider がルートにアタッチされていません。", this);
        }
        else
        {
            _pickupCollider.isTrigger = true;
        }

        _trapInstance = GetComponentInParent<TrapInstance>();

        // 寸法 SerializeField を単一情報源として、トリガーとビジュアルの形状を同期する
        ApplyDimensions();
        ApplyVisualSetup();
    }

    // エディタ上で寸法 SerializeField を変更した際にも、トリガー・ビジュアルへ即時反映する。
    // ゴーストプレビューはスクリプトを剥がした Renderer 複製のため、
    // ここで Prefab 編集時に形状を同期しておくことがプレビュー表示の正しさに直結する
    private void OnValidate()
    {
        ApplyDimensions();
    }

    // 監視エリア寸法を監視トリガー・中心線クアッドへ反映する。
    // クアッドは「X 回転 90 度で水平に寝かせた Unity 標準 Quad（1m 四方）」を前提とし、
    // ローカルスケール X＝幅・Y＝長さ（回転後はワールド前後方向）で伸縮させる
    private void ApplyDimensions()
    {
        float halfLength = _areaLength * 0.5f;
        float areaCenterZ = _areaStartOffset + halfLength;

        // 監視トリガー：本体前方に長さ _areaLength の箱を配置（SensorArea 子。未設定時は何もしない。
        // ルートの GetComponent へフォールバックすると回収用コライダーを誤って掴むため行わない）
        if (_sensorCollider != null)
        {
            _sensorCollider.center = new Vector3(0f, _areaHeight * 0.5f, areaCenterZ);
            _sensorCollider.size = new Vector3(_areaWidth, _areaHeight, _areaLength);
        }

        // 中心線の点線クアッド：エリア中心線に沿って空中に浮かせて表示
        if (_centerLineTransform != null)
        {
            _centerLineTransform.localPosition = new Vector3(0f, _centerLineHeight, areaCenterZ);
            _centerLineTransform.localScale = new Vector3(_centerLineWidth, _areaLength, 1f);
        }
    }

    public void ApplyVisualSetup()
    {
        if (_accentMaterialOverride == null)
        {
            return;
        }

        Transform modelRoot = FindChildRecursive(
            transform,
            "Crossbow"
        );

        if (modelRoot == null)
        {
            Debug.LogWarning(
                "CrossbowTrap: Crossbow model was not found for the material override.",
                this
            );
            return;
        }

        Renderer[] renderers =
            modelRoot.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer is LineRenderer ||
                renderer is ParticleSystemRenderer)
            {
                continue;
            }

            Material[] materials = renderer.sharedMaterials;
            bool changed = false;

            for (int i = 0; i < materials.Length; i++)
            {
                if (!IsGoldAccentMaterial(materials[i]))
                {
                    continue;
                }

                materials[i] = _accentMaterialOverride;
                changed = true;
            }

            if (changed)
            {
                renderer.sharedMaterials = materials;
            }
        }
    }

    private static bool IsGoldAccentMaterial(Material material)
    {
        return material != null &&
            material.name.StartsWith(
                GoldAccentMaterialName,
                System.StringComparison.Ordinal
            );
    }

    private static Transform FindChildRecursive(
        Transform root,
        string childName)
    {
        if (root.name == childName)
        {
            return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(
                root.GetChild(i),
                childName
            );

            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    // SensorArea 子の CrossbowSensorRelay から中継される発動入口。
    // ルート側では OnTriggerEnter を実装しない（本体の回収受付用トリガーへの敵接触で誤発動してしまうため）。
    //
    // fromStay は「侵入の瞬間（OnTriggerEnter）ではなく、既にエリア内にいる状態（OnTriggerStay）で
    // 検知された」ことを示す。設置直後の初回だけこの経路を許可し、2 発目以降は無視することで、
    // 「再発動時は元から範囲内にいる敵を撃たず、新たに入ってきた敵だけを撃つ」仕様を実現する。
    public void OnSensorDetected(Collider other, bool fromStay)
    {
        // 初回発動を終えた後は、居座り検知（Stay）による発動を受け付けない
        if (fromStay && !_allowStayDetection)
        {
            return;
        }

        TryActivate(other);
    }

    // 発動判定と発動処理の本体。ワープ → 吹っ飛ばし → 被弾処理 → 演出 → 残留 → 回収の順で行う
    private void TryActivate(Collider other)
    {
        // 発動不可インターバル中は反応しない。
        // このフラグは発動処理の途中で同期的に立てるため、同フレームに複数の敵が侵入しても二重発動しない
        if (_isOnCooldown)
        {
            return;
        }

        EnemyController enemy = other.GetComponent<EnemyController>();
        if (enemy == null)
        {
            return;
        }

        // --- 水平前方方向の確定（発動可否の最終チェック） ---
        // 真上・真下を向くなど水平前方が定まらない異常姿勢では発動を中止する（正規化の 0 除算回避）。
        // インターバルへ入る前に判定することで、中止してもトラップは待機状態のまま残り、次の機会に発動できる
        Vector3 forward = transform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude <= Mathf.Epsilon)
        {
            Debug.LogWarning("CrossbowTrap: 水平前方方向が定まらないため発動を中止しました。", this);
            return;
        }

        forward.Normalize();

        _isOnCooldown = true;

        // 初回の発動を終えたので、以降は居座り検知による発動を打ち切る。
        // これ以降の発動は新規侵入（OnTriggerEnter）のみが対象になる
        _allowStayDetection = false;

        // 監視トリガーの Collider は無効化しない。
        // 無効化して再有効化すると、既にエリア内にいる敵に対しても OnTriggerEnter が
        // 改めて発火してしまい、「新規侵入」と「元からいた敵」を区別できなくなるため。
        // インターバル中の発動抑止は _isOnCooldown だけで行う。

        // --- ワープ位置の算出（敵の現在位置をエリア中心線へ垂直投影） ---
        // 中心線に沿った軸方向成分（ルート原点からの距離）を求め、エリア範囲内にクランプする。
        // 下限に _warpForwardMargin を足すことで、本体へのめり込みを防ぐ
        Vector3 toEnemy = enemy.transform.position - transform.position;
        float axial = Vector3.Dot(toEnemy, forward);
        float minAxial = _areaStartOffset + _warpForwardMargin;
        float maxAxial = _areaStartOffset + _areaLength;
        axial = Mathf.Clamp(axial, minAxial, maxAxial);

        // ワープ先は中心線上・Y は敵の現在値を維持（接地状態を壊さない）
        Vector3 warpPosition = transform.position + forward * axial;
        warpPosition.y = enemy.transform.position.y;

        // --- ワープ実行 ---
        // CharacterController の一時無効化と Physics.SyncTransforms は WarpTo 側で行われる。
        // クロスボウはトラップ中央でなく中心線への投影位置へ飛ばすため、CenterEnemy ではなく WarpTo を直接使う
        enemy.WarpTo(warpPosition);

        // --- 発射アニメーション（見た目の演出として並行再生。ワープ・ビーム・ダメージはアニメを待たず即時適用） ---
        if (_animator != null)
        {
            _animator.ResetTrigger(FireHash);
            _animator.SetTrigger(FireHash);
        }

        // --- 吹っ飛ばし（ワープ位置から前方へ固定距離 _launchDistance。距離と速度から減速度を逆算） ---
        // 距離 D = 初速² / (2 × 減速度) を減速度について解いたもの（_launchDistance は Min(0.01) で 0 除算を防ぐ）。
        float horizontalSpeed = _launchSpeed;
        float deceleration = _launchSpeed * _launchSpeed / (2f * _launchDistance);
        Vector3 initialVelocity = forward * horizontalSpeed + Vector3.up * _launchVerticalSpeed;

        LaunchMovement movement = new LaunchMovement(initialVelocity, deceleration, 0f);
        enemy.BeginExternalMovement(movement, _launchMinAirTime);

        // --- 被弾処理（ArrowTrap と同順：コンボ加算 → ダメージ → スタン予約） ---
        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        if (_hitFeedback != null)
        {
            enemy.SuppressNextDamageFeedback();
        }
        bool damageApplied = _trapInstance != null &&
            _trapInstance.DealDamage(enemy, _damage, combo);
        if (!damageApplied && _hitFeedback != null)
        {
            enemy.ConsumeSuppressNextDamageFeedback();
        }
        enemy.ReserveStun(_stunDuration);

        // --- 矢の軌跡（光の線）を発射口→ワープ位置へ表示 ---
        if (_beamPrefab != null)
        {
            // 罠の子にはしない（発射直後にプレイヤーが回収して罠ごと消えると演出が途切れるため、ワールド直下に生成する）
            Vector3 beamStart = _muzzle != null ? _muzzle.position : transform.position;
            Vector3 beamEnd = warpPosition + Vector3.up * _beamHitHeight;
            CrossbowBeamVisual beam = Instantiate(_beamPrefab);
            beam.Show(beamStart, beamEnd);
        }

        if (_useFireImpact)
        {
            CrossbowFireImpactVFX.Create(
                warpPosition +
                    Vector3.up * _beamHitHeight,
                forward
            );
        }

        // --- ヒット演出（SE・パーティクル・ヒットストップ等。コンボ数で演出が強化される） ---
        if (damageApplied && _hitFeedback != null)
        {
            FeedbackPlayer.Play(_hitFeedback, warpPosition, forward, combo);
        }

        // --- 発動不可インターバルへ移行 ---
        // このトラップは消滅しないため、回収受付用トリガーも SourcePrefab も触らない
        // （インターバル中もプレイヤーは通常どおり回収できる）。

        // インターバル中は攻撃レーンが機能しないため、中心線の点線を消して待機不可であることを伝える
        if (_centerLineTransform != null)
        {
            _centerLineTransform.gameObject.SetActive(false);
        }

        StartCoroutine(ReactivateAfterCooldown());
    }

    // 発動不可インターバルの経過後、再び発動できる状態へ戻す。
    // このとき監視トリガーは有効なままなので、インターバル中も明けた後も、
    // 既にエリア内にいる敵は OnTriggerStay として届き続けるが _allowStayDetection により無視される。
    // 新たにエリアへ入ってきた敵だけが OnTriggerEnter で発動させられる。
    private IEnumerator ReactivateAfterCooldown()
    {
        if (_fireCooldownDuration > 0f)
        {
            // 待機時間が変わったときだけ WaitForSeconds を作り直し、以降は使い回す
            if (_cooldownWait == null || !Mathf.Approximately(_cachedCooldownDuration, _fireCooldownDuration))
            {
                _cooldownWait = new WaitForSeconds(_fireCooldownDuration);
                _cachedCooldownDuration = _fireCooldownDuration;
            }

            yield return _cooldownWait;
        }

        if (_centerLineTransform != null)
        {
            _centerLineTransform.gameObject.SetActive(true);
        }

        _isOnCooldown = false;
    }
}
