using UnityEngine;

// 前方（transform.forward）の細長い監視エリア（トリガー）に侵入した敵を、
// エリア中心線上へワープさせてから外側方向へ低空水平に吹っ飛ばすクロスボウトラップ。
// 矢は描画せず、CrossbowBeamVisual（光の線）と FeedbackCue のヒット演出で
// 「超高速の矢に撃ち抜かれた」ことを表現する。1 回発動（敵 1 体）で Collect() され消滅する。
//
// 吹っ飛びの終端は「エリア終端の _overshootDistance 先」で固定のため、
// 被弾位置（ワープ位置）が本体に近いほど飛距離が長くなる。
// 飛距離から初速・減速度を逆算する方式は DynamiteTrap.LaunchEnemy を踏襲。
//
// LaunchSettings / ILaunchPreviewProvider は意図的に付けない：
// シェブロン予告線の代わりに、監視エリアの半透明クアッド（設置プレビュー時のみ）と
// エリア中心線の点線クアッド（常時表示）でプレイヤーへ攻撃範囲を明示する仕様のため。
// （RequireComponent は TrapGhostPreview の破棄順問題を招くため使わない。詳細は LaunchSettings.cs 冒頭コメント参照）
public class CrossbowTrap : MonoBehaviour
{
    [Header("戦闘")]
    [SerializeField] private int _damage = 1;               // 与えるダメージ量（Move カテゴリなので低め）
    [SerializeField] private float _stunDuration = 2f;      // 命中した敵に予約するスタン継続時間（秒）
    [SerializeField] private FeedbackCue _hitFeedback;      // ヒット時の演出（SE・パーティクル・ヒットストップ等）

    [Header("監視エリア寸法")]
    [SerializeField] private float _areaLength = 6f;        // 監視エリアの長さ（m）。エリア始端から前方へ伸びる
    [SerializeField] private float _areaWidth = 1f;         // 監視エリアの幅（m）
    [SerializeField] private float _areaHeight = 1.5f;      // 監視エリアの高さ（m）。敵の背丈をカバーする
    [SerializeField] private float _areaStartOffset = 0.75f; // ルート原点→エリア始端の距離（m）。本体（1.5m 四方）の半分

    [Header("ワープ")]
    [SerializeField] private float _warpForwardMargin = 0.5f; // エリア始端からの最小ワープ距離（m）。本体ソリッドコライダーへのめり込み防止

    [Header("吹っ飛ばし")]
    [SerializeField] private float _overshootDistance = 2f;   // エリア終端から吹っ飛び終端までの距離（m）
    [SerializeField] private float _launchDuration = 0.45f;   // 吹っ飛びの所要時間（秒）。飛距離からの初速・減速逆算に使用
    [SerializeField] private float _launchVerticalSpeed = 2.5f; // 吹っ飛び時の垂直初速（m/s）。低空水平の軌道にするため低めに設定
    [SerializeField] private float _launchMinAirTime = 0.15f;  // 最低滞空時間（秒）。着地判定による即終了を防ぐ

    [Header("発動")]
    [SerializeField] private float _armDelayAfterPlaced = 0.5f; // 設置からこの秒数が経過するまで発動しない（設置直後の即発動防止）

    [Header("ビジュアル")]
    [SerializeField] private Renderer _areaZoneRenderer;     // 監視エリアの半透明クアッド。実体側は Awake で非表示化し、ゴーストプレビューにのみ残す
    [SerializeField] private Transform _centerLineTransform; // エリア中心線の点線クアッド（常時表示）
    [SerializeField] private float _centerLineHeight = 0.5f; // 中心線点線の空中高さ（ルートローカル基準、m）
    [SerializeField] private float _centerLineWidth = 0.1f;  // 中心線点線の幅（m）
    [SerializeField] private float _areaZoneHeight = 0.02f;  // エリアクアッドの地面からの浮かせ量（m）。地面との Z ファイト回避
    [SerializeField] private CrossbowBeamVisual _beamPrefab; // 矢の軌跡を表す光の線 Prefab
    [SerializeField] private Transform _muzzle;              // ビームの始点となる発射口
    [SerializeField] private float _beamHitHeight = 0.6f;    // ビーム終点の敵ワープ位置からの高さ（m）。敵の胴体あたりを狙う

    // 吹っ飛び所要時間の下限値（秒）。Inspector で 0 以下が設定された場合の 0 除算防止
    private const float MinLaunchDuration = 0.01f;

    private BoxCollider _triggerCollider;        // 監視エリアのトリガーコライダー（ルート）
    private TrapInstance _trapInstance;          // 回収・破棄を担うトラップ本体情報
    private ElementComponent _elementComponent;  // 属性（火・水など）。未アタッチなら無属性
    private float _placedTime;                   // 設置（Awake）時刻。アーム遅延の判定に使用
    private bool _hasFired;                      // 発動済みフラグ。同フレーム複数侵入時の二重発動ガード

    private void Awake()
    {
        // ルートのトリガーコライダーを取得して必ずトリガー化する。
        // ソリッドコライダー（障害物）は子オブジェクト側に分離してあるため、ここで誤って掴む心配はない
        _triggerCollider = GetComponent<BoxCollider>();
        if (_triggerCollider == null)
        {
            Debug.LogError("CrossbowTrap: 監視エリア用の BoxCollider がアタッチされていません。ルートに BoxCollider を追加してください。", this);
        }
        else
        {
            _triggerCollider.isTrigger = true;
        }

        _trapInstance = GetComponentInParent<TrapInstance>();
        _elementComponent = GetComponent<ElementComponent>();
        _placedTime = Time.time;

        // 寸法 SerializeField を単一情報源として、トリガーとビジュアルの形状を同期する
        ApplyDimensions();

        // 監視エリアの半透明クアッドは実体側では非表示にする。
        // ゴーストプレビューは Prefab アセットから Renderer を複製する（Awake が走らない）ため、
        // プレビューにだけ半透明エリアが自動で残り、設置可否の青/赤色分けも適用される
        if (_areaZoneRenderer != null)
        {
            _areaZoneRenderer.enabled = false;
        }
    }

    // エディタ上で寸法 SerializeField を変更した際にも、トリガー・ビジュアルへ即時反映する。
    // ゴーストプレビューはスクリプトを剥がした Renderer 複製のため、
    // ここで Prefab 編集時に形状を同期しておくことがプレビュー表示の正しさに直結する
    private void OnValidate()
    {
        ApplyDimensions();
    }

    // 監視エリア寸法をトリガーコライダー・エリアクアッド・中心線クアッドへ反映する。
    // クアッドは「X 回転 90 度で水平に寝かせた Unity 標準 Quad（1m 四方）」を前提とし、
    // ローカルスケール X＝幅・Y＝長さ（回転後はワールド前後方向）で伸縮させる
    private void ApplyDimensions()
    {
        float halfLength = _areaLength * 0.5f;
        float areaCenterZ = _areaStartOffset + halfLength;

        // トリガーコライダー：本体前方に長さ _areaLength の箱を配置
        BoxCollider trigger = _triggerCollider != null ? _triggerCollider : GetComponent<BoxCollider>();
        if (trigger != null)
        {
            trigger.center = new Vector3(0f, _areaHeight * 0.5f, areaCenterZ);
            trigger.size = new Vector3(_areaWidth, _areaHeight, _areaLength);
        }

        // 監視エリアの半透明クアッド：地面すれすれ（Z ファイト回避分だけ浮かせる）にエリア全面を表示
        if (_areaZoneRenderer != null)
        {
            Transform areaTransform = _areaZoneRenderer.transform;
            areaTransform.localPosition = new Vector3(0f, _areaZoneHeight, areaCenterZ);
            areaTransform.localScale = new Vector3(_areaWidth, _areaLength, 1f);
        }

        // 中心線の点線クアッド：エリア中心線に沿って空中に浮かせて表示
        if (_centerLineTransform != null)
        {
            _centerLineTransform.localPosition = new Vector3(0f, _centerLineHeight, areaCenterZ);
            _centerLineTransform.localScale = new Vector3(_centerLineWidth, _areaLength, 1f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivate(other);
    }

    // 設置した時点で既にエリア内にいた敵への対策。
    // アーム遅延中に OnTriggerEnter が弾かれた敵は再エンターしないため、Stay でも発動判定を行う。
    // 注意：CharacterController 駆動の敵は Move() で動いたフレームしか Stay を発火しないが、
    // 本ゲームの敵は常時追跡移動するため実害はない
    private void OnTriggerStay(Collider other)
    {
        TryActivate(other);
    }

    // 発動判定と発動処理の本体。ワープ → 吹っ飛ばし → 被弾処理 → 演出 → 回収の順で行う
    private void TryActivate(Collider other)
    {
        // 二重発動ガード（Destroy はフレーム末尾のため、フラグとトリガー無効化で即座に塞ぐ）
        if (_hasFired)
        {
            return;
        }

        // 設置直後のアーム遅延中は発動しない
        if (Time.time - _placedTime < _armDelayAfterPlaced)
        {
            return;
        }

        EnemyController enemy = other.GetComponent<EnemyController>();
        if (enemy == null)
        {
            return;
        }

        _hasFired = true;
        if (_triggerCollider != null)
        {
            _triggerCollider.enabled = false;
        }

        // --- ワープ位置の算出（敵の現在位置をエリア中心線へ垂直投影） ---
        Vector3 forward = transform.forward;
        forward.y = 0f;

        // 真上・真下を向くなど水平前方が定まらない異常姿勢では発動を中止する（正規化の 0 除算回避）
        if (forward.sqrMagnitude <= Mathf.Epsilon)
        {
            Debug.LogWarning("CrossbowTrap: 水平前方方向が定まらないため発動を中止しました。", this);
            return;
        }

        forward.Normalize();

        // 中心線に沿った軸方向成分（ルート原点からの距離）を求め、エリア範囲内にクランプする。
        // 下限に _warpForwardMargin を足すことで、本体ソリッドコライダーへのめり込みを防ぐ
        Vector3 toEnemy = enemy.transform.position - transform.position;
        float axial = Vector3.Dot(toEnemy, forward);
        float minAxial = _areaStartOffset + _warpForwardMargin;
        float maxAxial = _areaStartOffset + _areaLength;
        axial = Mathf.Clamp(axial, minAxial, maxAxial);

        // ワープ先は中心線上・Y は敵の現在値を維持（接地状態を壊さない）
        Vector3 warpPosition = transform.position + forward * axial;
        warpPosition.y = enemy.transform.position.y;

        // --- ワープ実行（CharacterController は有効のまま position を書くと衝突解決で戻されるため一時無効化する） ---
        CharacterController characterController = enemy.CharacterController;
        if (characterController != null)
        {
            characterController.enabled = false;
            enemy.transform.position = warpPosition;
            characterController.enabled = true;

            // Project Settings の AutoSyncTransforms が無効のため、
            // 直後の物理処理（吹っ飛び移動）が古い位置を参照しないよう明示的に同期する
            Physics.SyncTransforms();
        }
        else
        {
            enemy.transform.position = warpPosition;
        }

        // --- 吹っ飛ばし（終端＝エリア終端の _overshootDistance 先。飛距離から初速・減速を逆算：DynamiteTrap 方式） ---
        float launchDistance = (_areaStartOffset + _areaLength + _overshootDistance) - axial;
        float launchDuration = Mathf.Max(_launchDuration, MinLaunchDuration);
        float horizontalSpeed = 2f * launchDistance / launchDuration;
        float deceleration = horizontalSpeed / launchDuration;
        Vector3 initialVelocity = forward * horizontalSpeed + Vector3.up * _launchVerticalSpeed;

        LaunchMovement movement = new LaunchMovement(initialVelocity, deceleration, 0f);
        enemy.BeginExternalMovement(movement, _launchMinAirTime);

        // --- 被弾処理（ArrowTrap と同順：コンボ加算 → ダメージ → スタン予約） ---
        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        enemy.TakeDamage(_damage, _elementComponent?.Element);
        enemy.ReserveStun(_stunDuration);

        // --- 矢の軌跡（光の線）を発射口→ワープ位置へ表示 ---
        if (_beamPrefab != null)
        {
            // 罠の子にはしない（直後の Collect() で罠ごと消えると演出が途切れるため、ワールド直下に生成する）
            Vector3 beamStart = _muzzle != null ? _muzzle.position : transform.position;
            Vector3 beamEnd = warpPosition + Vector3.up * _beamHitHeight;
            CrossbowBeamVisual beam = Instantiate(_beamPrefab);
            beam.Show(beamStart, beamEnd);
        }

        // --- ヒット演出（SE・パーティクル・ヒットストップ等。コンボ数で演出が強化される） ---
        if (_hitFeedback != null)
        {
            FeedbackPlayer.Play(_hitFeedback, warpPosition, forward, combo);
        }

        // 1 回発動で消滅（回収と同じ経路で破棄される）
        _trapInstance?.Collect();
    }
}
