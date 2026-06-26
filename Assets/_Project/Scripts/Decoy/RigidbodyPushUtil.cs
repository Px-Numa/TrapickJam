using UnityEngine;

/// <summary>
/// CharacterController が接触した相手の Rigidbody を押し出すための共通ヘルパー。
/// CharacterController は標準では Rigidbody を押さない（自動で力を与えない）ため、
/// Unity 公式の OnControllerColliderHit パターンで押し出しを行う。
/// プレイヤー・敵など複数の CharacterController から同じ処理を呼べるよう static にまとめる。
/// </summary>
public static class RigidbodyPushUtil
{
    // 「下方向（足元の地面）への接触」と見なすしきい値。これより下向きの接触は押し出し対象外にする。
    private const float DownwardContactThreshold = -0.3f;

    // 水平成分が「実質ゼロ」と見なすしきい値（二乗）。真下接触などで押し出し方向が定まらないケースを弾く。
    private const float HorizontalEpsilonSqr = 0.0001f;

    /// <summary>
    /// 接触した相手が動かせる Rigidbody（非kinematic）なら、進行方向へ水平に押し出す。
    /// </summary>
    /// <param name="hit">OnControllerColliderHit で渡される接触情報</param>
    /// <param name="pushPower">押し出しで到達させる目標速度（m/s）。0以下なら何もしない。
    /// 既に押し出し方向へこの速度以上で動いている場合は加速しない（上限として働く）。</param>
    public static void Push(ControllerColliderHit hit, float pushPower)
    {
        if (pushPower <= 0f)
        {
            return;
        }

        Rigidbody body = hit.collider.attachedRigidbody;

        // 相手がいない、または物理で動かせない（kinematic）なら押さない。
        if (body == null || body.isKinematic)
        {
            return;
        }

        // 足元（地面）を踏んだだけのときに押し込まないよう、下向きの接触は無視する。
        // CharacterController.Move は内部で水平・垂直の接触を別々に通知するため、
        // 水平接触（moveDirection.y ≒ 0）はこのフィルタを通過して押し出しが効く。
        if (hit.moveDirection.y < DownwardContactThreshold)
        {
            return;
        }

        // 水平成分だけを取り出し、押し出し方向（単位ベクトル）にする（上下には押さない）。
        // 真下接触などで水平成分が無い場合は方向が定まらないため押さない（0除算回避）。
        Vector3 horizontal = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        if (horizontal.sqrMagnitude < HorizontalEpsilonSqr)
        {
            return;
        }
        Vector3 pushDirection = horizontal.normalized;

        // 速度を毎フレーム「丸ごと上書き」すると、CharacterController の押し戻し（めり込み解消）と
        // 競合して小刻みに振動（ガタガタ）する。代わりに「押し出し方向の現在速度が目標(pushPower)に
        // 満たない分だけ」加算して目標速度まで引き上げる。これにより
        //  ・OnControllerColliderHit が1フレームに複数回呼ばれても目標速度を超えない（多重発火に強い）
        //  ・既存の運動量（慣性）を壊さないため滑らかに滑る
        float currentSpeedAlong = Vector3.Dot(body.linearVelocity, pushDirection);
        if (currentSpeedAlong < pushPower)
        {
            body.linearVelocity += pushDirection * (pushPower - currentSpeedAlong);
        }
    }
}
