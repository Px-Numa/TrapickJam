using UnityEngine;

// トラップが発動時に実行する処理を定義するインターフェース。
// 実装クラスは MonoBehaviour を継承し、OnTriggerEnter 内で Activate を呼ぶ。
public interface ITrapBehavior
{
    void Activate(EnemyController enemy, ComboTracker combo);
}

// トラップが敵に与える外部移動処理を定義するインターフェース。
// 純粋な C# クラスとして実装することで、トラップが破棄された後も
// EnemyController が参照を保持し続けられる。
public interface IEnemyMovement
{
    // BeginExternalMovement 呼び出し時に一度だけ実行される初期化。
    // 垂直速度の初期値設定などに使用する。
    void OnBegin(ref Vector3 verticalVelocity);

    // 毎フレームの移動処理。移動完了なら true を返す。
    // isGrounded: CharacterController.isGrounded（等速飛翔系の終了条件に使用）
    bool UpdateMovement(CharacterController controller, ref Vector3 verticalVelocity, bool isGrounded, float deltaTime);
}
