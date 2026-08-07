using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerDamageReaction : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private float _controlLockDuration = 0.6f;

    private static readonly int _GettingHitHash = Animator.StringToHash("GettingHit");

    private Coroutine _damageCoroutine;
    private IDisposable _controlLock;

#if UNITY_EDITOR
    private void Update()
    {
        // テスト用：Hキーを押したらGetting_Hitを再生する
        Keyboard keyboard = Keyboard.current;

        if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
        {
            PlayGettingHit();
        }
    }
#endif

    public void PlayGettingHit()
    {
        if (_animator == null)
        {
            return;
        }

        if (_damageCoroutine != null)
        {
            StopCoroutine(_damageCoroutine);
            ReleaseControlLock();
        }

        _damageCoroutine = StartCoroutine(GettingHitRoutine());
    }

    private IEnumerator GettingHitRoutine()
    {
        _controlLock = GameplayLock.Acquire();

        _animator.ResetTrigger(_GettingHitHash);
        _animator.SetTrigger(_GettingHitHash);

        yield return new WaitForSeconds(_controlLockDuration);

        ReleaseControlLock();

        _damageCoroutine = null;
    }

    private void ReleaseControlLock()
    {
        if (_controlLock == null)
        {
            return;
        }

        _controlLock.Dispose();
        _controlLock = null;
    }

    private void OnDisable()
    {
        if (_damageCoroutine != null)
        {
            StopCoroutine(_damageCoroutine);
            _damageCoroutine = null;
        }

        ReleaseControlLock();
    }
}
