using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class RootMotionPunchTest : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private float _punchDuration = 0.8f;

    private static readonly int _gettingHitHash = Animator.StringToHash("GettingHit");

    private Coroutine _punchCoroutine;
    private IDisposable _controlLock;

    private Vector3 _initialLocalPosition;
    private Quaternion _initialLocalRotation;

    private void Awake()
    {
        if (_animator != null)
        {
            _animator.applyRootMotion = false;

            _initialLocalPosition = _animator.transform.localPosition;
            _initialLocalRotation = _animator.transform.localRotation;
        }
    }

#if UNITY_EDITOR
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        if (keyboard.hKey.wasPressedThisFrame)
        {
            PlayPunching();
        }
    }
#endif

    private void PlayPunching()
    {
        if (_animator == null)
        {
            Debug.LogWarning("[RootMotionPunchTest] Animatorが未設定です");
            return;
        }

        if (_punchCoroutine != null)
        {
            StopCoroutine(_punchCoroutine);
            EndPunching();
        }

        _punchCoroutine = StartCoroutine(PunchingRoutine());
    }

    private IEnumerator PunchingRoutine()
    {
        _controlLock = GameplayLock.Acquire();

        _animator.applyRootMotion = true;

        _animator.ResetTrigger(_gettingHitHash);
        _animator.SetTrigger(_gettingHitHash);

        yield return new WaitForSeconds(_punchDuration);

        EndPunching();

        _punchCoroutine = null;
    }

    private void EndPunching()
    {
        if (_animator != null)
        {
            _animator.applyRootMotion = false;

            _animator.transform.localPosition = _initialLocalPosition;
            _animator.transform.localRotation = _initialLocalRotation;
        }

        ReleaseControlLock();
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
        if (_punchCoroutine != null)
        {
            StopCoroutine(_punchCoroutine);
            _punchCoroutine = null;
        }

        EndPunching();
    }
}
