using UnityEngine;

// 角度・初速・減速度・終端速度を指定した飛翔移動を実装する IEnemyMovement。
// ArrowTrap・BombTrap など吹っ飛ばし系のトラップが OnTriggerEnter 内で
// LaunchSettings.BuildLaunchMovement() を通じてインスタンスを生成し、
// EnemyController.BeginExternalMovement に渡して使用する。
public class LaunchMovement : IEnemyMovement
{
    private Vector3 _horizontalVelocity;             // 水平速度（毎フレーム減速処理が適用される）
    private readonly float _initialVerticalVelocity; // 初速の垂直成分（OnBegin で verticalVelocity に設定）
    private readonly float _deceleration;            // 水平減速度（0 なら等速）
    private readonly float _terminalSpeed;           // 終端速度（Deceleration=0 のときは無効）

    // initialVelocity: 初速ベクトル（水平・垂直を含む 3D ベクトル。垂直成分は OnBegin で verticalVelocity に設定される）
    // deceleration:    水平減速度（0 なら等速。等速の場合は着地で移動終了）
    // terminalSpeed:   終端速度（Deceleration>0 のときのみ有効。この速度に達したら移動終了）
    public LaunchMovement(Vector3 initialVelocity, float deceleration, float terminalSpeed)
    {
        _horizontalVelocity      = new Vector3(initialVelocity.x, 0f, initialVelocity.z);
        _initialVerticalVelocity = initialVelocity.y;
        _deceleration            = deceleration;
        _terminalSpeed           = terminalSpeed;
    }

    // verticalVelocity の垂直成分に初速を設定する
    public void OnBegin(ref Vector3 verticalVelocity)
    {
        verticalVelocity.y = _initialVerticalVelocity;
    }

    // 敵がこの LaunchMovement で吹っ飛ばされたときに到達する「水平方向の距離」を予測して返す。
    // 設置プレビューの吹っ飛び予告線（KnockbackPredictionLine）が線の長さを決めるために使う。
    // UpdateMovement の終了条件と同じ物理モデルに基づく閉じた式で算出するため、実挙動とほぼ一致する。
    //   ・減速あり（Deceleration>0）: 終端速度に達して終了するため、等加速度減速の移動距離公式で求める。
    //   ・減速なし（Deceleration==0）: 等速のまま着地（isGrounded）で終了するため、放物運動の射程で求める。
    // gravity:    吹っ飛び中に掛かる重力加速度（EnemyController.Gravity を渡す。負値）。
    // minAirTime: 最低滞空時間（秒）。減速なしのケースで、放物運動の滞空時間がこれを下回る場合は
    //             この時間まで滞空が延びる（離地直後の isGrounded 誤検知防止と整合させる）。
    public float PredictHorizontalDistance(float gravity, float minAirTime = 0f)
    {
        // 水平初速の大きさ（XZ平面上の速さ）。
        float horizontalSpeed = _horizontalVelocity.magnitude;

        if (_deceleration > 0f)
        {
            // 減速あり: 終端速度 _terminalSpeed まで線形減速して停止する。
            // 終端速度がすでに初速以上なら一切進まないため 0 を返す。
            if (horizontalSpeed <= _terminalSpeed)
            {
                return 0f;
            }

            // 等加速度（減速）運動の移動距離: (v0² − vEnd²) / (2 × 減速度)。
            return (horizontalSpeed * horizontalSpeed - _terminalSpeed * _terminalSpeed)
                / (2f * _deceleration);
        }

        // 減速なし: 等速のまま、放物運動で着地するまで進む。
        // 垂直初速と重力から、元の高さへ戻るまでの滞空時間を求める（t = 2 × v_y / |g|）。
        float absGravity = Mathf.Abs(gravity);

        // 重力が極端に小さい（実質0）場合は0除算を避けるため進まない扱いにする。
        if (absGravity <= Mathf.Epsilon)
        {
            return 0f;
        }

        float flightTime = 2f * Mathf.Max(0f, _initialVerticalVelocity) / absGravity;

        // 離地直後の最低滞空時間を保証する（EnemyController 側の minAirTime と整合）。
        flightTime = Mathf.Max(flightTime, minAirTime);

        return horizontalSpeed * flightTime;
    }

    // 減速ありの場合はフレーム内の移動距離を台形積分し、終端速度到達で完了を返す。
    // 等速の場合は着地（isGrounded）で完了を返す。
    // 減速ありで既に終端速度以下の場合は、水平移動を行わずに即完了を返す
    // （PredictHorizontalDistance が 0m を返すケースと実挙動を一致させるため）。
    public bool UpdateMovement(CharacterController controller, ref Vector3 verticalVelocity, bool isGrounded, float deltaTime)
    {
        // 減速ありで水平速度が既に終端速度以下（TerminalSpeed >= 初速の設定など）の場合は、
        // 予告線の距離予測（PredictHorizontalDistance = 0m）と整合させるため水平移動せずに完了を返す。
        // 垂直成分（打ち上げ・重力）の適用は続け、MinAirTime 中の滞空挙動を維持する。
        if (_deceleration > 0f && _horizontalVelocity.magnitude <= _terminalSpeed)
        {
            controller.Move(verticalVelocity * deltaTime);
            return true;
        }

        if (_deceleration > 0f)
        {
            Vector3 direction = _horizontalVelocity.normalized;
            float currentSpeed = _horizontalVelocity.magnitude;
            float decelerationTime = Mathf.Min(
                deltaTime,
                (currentSpeed - _terminalSpeed) / _deceleration
            );
            float nextSpeed = Mathf.Max(
                _terminalSpeed,
                currentSpeed - _deceleration * decelerationTime
            );
            float horizontalDistance =
                (currentSpeed + nextSpeed) * 0.5f * decelerationTime;

            _horizontalVelocity = direction * nextSpeed;
            controller.Move(
                direction * horizontalDistance + verticalVelocity * deltaTime
            );

            return nextSpeed <= _terminalSpeed + 0.01f;
        }

        controller.Move((_horizontalVelocity + verticalVelocity) * deltaTime);
        // 等速：着地で完了（MinAirTime による最低滞空時間の保証は EnemyController 側で行う）
        return isGrounded;
    }
}
