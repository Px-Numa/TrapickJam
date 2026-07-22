using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// BombTrap 1 variant that waits for its activation animation before collection.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class BombTrapAnimated : MonoBehaviour
{
    [SerializeField] private int _damage = 0;
    [SerializeField] private ParticleSystem _explosionEffect;
    [SerializeField] private FeedbackCue _triggerFeedback;
    [SerializeField] private Animator _animator;
    [SerializeField, Min(0.01f)] private float _animationSpeed = 1f;

    private TrapInstance _trapInstance;
    private LaunchSettings _launchSettings;
    private Collider _triggerCollider;
    private bool _hasTriggered;
    private PlayableGraph _animationGraph;
    private float _animationDuration;

    private void Awake()
    {
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _launchSettings = GetComponent<LaunchSettings>();

        if (_launchSettings == null)
        {
            Debug.LogError("BombTrapAnimated: LaunchSettings is missing.", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_hasTriggered || _launchSettings == null)
        {
            return;
        }

        EnemyController enemy = other.GetComponent<EnemyController>();
        if (enemy == null)
        {
            return;
        }

        _hasTriggered = true;
        _triggerCollider.enabled = false;
        _trapInstance?.CenterEnemy(enemy);

        PlayActivationAnimation();

        LaunchMovement movement = _launchSettings.BuildLaunchMovement();
        enemy.BeginExternalMovement(movement, _launchSettings.MinAirTime);
        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        enemy.TakeDamage(_damage);

        if (_triggerFeedback != null)
        {
            FeedbackPlayer.Play(_triggerFeedback, transform.position, transform.forward, combo);
        }
        else if (_explosionEffect != null)
        {
            ParticleSystem effect = Instantiate(
                _explosionEffect,
                transform.position,
                Quaternion.identity
            );
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }

        StartCoroutine(CollectAfterAnimation());
    }

    private IEnumerator CollectAfterAnimation()
    {
        if (_animationDuration <= 0f)
        {
            _trapInstance?.Collect();
            yield break;
        }

        yield return new WaitForSeconds(_animationDuration);

        _trapInstance?.Collect();
    }

    private void PlayActivationAnimation()
    {
        _animationDuration = 0f;
        if (_animator == null || _animator.runtimeAnimatorController == null)
        {
            return;
        }

        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        if (clips == null || clips.Length == 0)
        {
            return;
        }

        if (_animationGraph.IsValid())
        {
            _animationGraph.Destroy();
        }

        _animator.enabled = true;
        _animationGraph = PlayableGraph.Create("BombTrapAnimated");
        _animationGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        AnimationLayerMixerPlayable mixer = AnimationLayerMixerPlayable.Create(
            _animationGraph,
            clips.Length
        );

        float playbackSpeed = Mathf.Max(0.01f, _animationSpeed);
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(
                _animationGraph,
                clip
            );
            clipPlayable.SetSpeed(playbackSpeed);
            _animationGraph.Connect(clipPlayable, 0, mixer, i);
            mixer.SetInputWeight(i, 1f);
            _animationDuration = Mathf.Max(_animationDuration, clip.length / playbackSpeed);
        }

        AnimationPlayableOutput output = AnimationPlayableOutput.Create(
            _animationGraph,
            "SpringTrapAnimation",
            _animator
        );
        output.SetSourcePlayable(mixer);
        _animationGraph.Play();
    }

    private void OnDestroy()
    {
        if (_animationGraph.IsValid())
        {
            _animationGraph.Destroy();
        }
    }
}
