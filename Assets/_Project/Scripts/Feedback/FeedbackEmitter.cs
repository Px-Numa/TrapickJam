using UnityEngine;

[DisallowMultipleComponent]
public class FeedbackEmitter : MonoBehaviour
{
    [SerializeField] private FeedbackCue _cue;
    [SerializeField] private Transform _origin;
    [SerializeField] private Transform _directionSource;

    public FeedbackCue Cue => _cue;

    public void PlayAtSelf()
    {
        Transform origin = GetOrigin();
        Play(origin.position, GetDirection(origin));
    }

    public void PlayAt(Transform target)
    {
        Transform origin = target != null ? target : GetOrigin();
        Play(origin.position, GetDirection(origin));
    }

    public void PlayAt(Vector3 position)
    {
        Play(position, GetDirection(GetOrigin()));
    }

    public void PlayAt(Vector3 position, Vector3 direction)
    {
        Play(position, direction);
    }

    private void Play(Vector3 position, Vector3 direction)
    {
        FeedbackPlayer.Play(_cue, position, direction);
    }

    private Transform GetOrigin()
    {
        return _origin != null ? _origin : transform;
    }

    private Vector3 GetDirection(Transform fallbackOrigin)
    {
        Transform source = _directionSource != null ? _directionSource : fallbackOrigin;
        return source != null ? source.forward : Vector3.forward;
    }
}
