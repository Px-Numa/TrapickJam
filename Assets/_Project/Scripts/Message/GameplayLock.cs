using System;
using UnityEngine;

public static class GameplayLock
{
    private static int _lockCount;

    public static bool IsLocked => _lockCount > 0;
    public static event Action<bool> LockStateChanged;

    public static IDisposable Acquire()
    {
        _lockCount++;

        if (_lockCount == 1)
        {
            LockStateChanged?.Invoke(true);
        }

        return new LockToken();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        _lockCount = 0;
        LockStateChanged = null;
    }

    private sealed class LockToken : IDisposable
    {
        private bool _isDisposed;

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _lockCount = Mathf.Max(0, _lockCount - 1);

            if (_lockCount == 0)
            {
                LockStateChanged?.Invoke(false);
            }
        }
    }
}
