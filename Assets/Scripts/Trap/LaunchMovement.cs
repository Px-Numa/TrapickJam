using UnityEngine;

// 角度・初速・減速度・終端速度を指定した飛翔移動を実装する IEnemyMovement。
// ArrowTrap・BombTrap など吹っ飛ばし系のトラップが OnTriggerEnter 内でインスタンスを生成し、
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

    // 減速ありの場合は TerminalSpeed に向けて MoveTowards で滑らかに減速し、
    // 終端速度到達で完了を返す。等速の場合は着地（isGrounded）で完了を返す。
    public bool UpdateMovement(CharacterController controller, ref Vector3 verticalVelocity, bool isGrounded, float deltaTime)
    {
        if (_deceleration > 0f && _horizontalVelocity.magnitude > _terminalSpeed)
        {
            // 速度ベクトルの向きを保ちつつ TerminalSpeed に向けて減速する
            Vector3 targetVelocity = _horizontalVelocity.sqrMagnitude > 0.001f
                ? _horizontalVelocity.normalized * _terminalSpeed
                : Vector3.zero;
            _horizontalVelocity = Vector3.MoveTowards(
                _horizontalVelocity,
                targetVelocity,
                _deceleration * deltaTime
            );
        }

        controller.Move((_horizontalVelocity + verticalVelocity) * deltaTime);

        if (_deceleration > 0f)
        {
            // 減速あり：終端速度到達で完了
            return _horizontalVelocity.magnitude <= _terminalSpeed + 0.01f;
        }
        // 等速：着地で完了（MinAirTime による最低滞空時間の保証は EnemyController 側で行う）
        return isGrounded;
    }
}
