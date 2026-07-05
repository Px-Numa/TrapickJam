using System.Collections;
using UnityEngine;

[RequireComponent(typeof(EnemyController))]
public class EnemyVFX : MonoBehaviour
{
    [SerializeField] private ParticleSystem _deathEffect;
    [SerializeField] private FeedbackCue _damageFeedback;
    [SerializeField] private FeedbackCue _deathFeedback;
    [SerializeField] private Material _flashMaterial;
    [SerializeField] private float _flashDuration = 0.08f;

    private EnemyController _enemy;
    private Renderer _renderer;
    private Material[] _originalMaterials;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        _renderer = GetComponentInChildren<Renderer>();
        if (_renderer != null)
            _originalMaterials = _renderer.sharedMaterials;

        _enemy.OnDamaged += PlayHitFlash;
        _enemy.OnDied += PlayDeathEffect;
    }

    private void OnDestroy()
    {
        _enemy.OnDamaged -= PlayHitFlash;
        _enemy.OnDied -= PlayDeathEffect;
    }

    private void PlayHitFlash()
    {
        FeedbackPlayer.Play(_damageFeedback, transform.position, transform.forward);
        StopAllCoroutines();
        StartCoroutine(FlashRoutine());
    }

    private void PlayDeathEffect()
    {
        int combo = _enemy.ComboTracker != null ? _enemy.ComboTracker.CurrentCombo : 0;
        if (_deathFeedback != null)
        {
            FeedbackPlayer.Play(_deathFeedback, transform.position, transform.forward, combo);
        }
        else if (_deathEffect != null)
        {
            ParticleSystem effect = Instantiate(_deathEffect, transform.position, Quaternion.identity);
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }
    }

    private IEnumerator FlashRoutine()
    {
        SwapToFlash();
        yield return new WaitForSeconds(_flashDuration);
        RestoreOriginal();
    }

    private void SwapToFlash()
    {
        if (_renderer == null || _flashMaterial == null) return;
        var flashMats = new Material[_renderer.sharedMaterials.Length];
        for (int i = 0; i < flashMats.Length; i++)
            flashMats[i] = _flashMaterial;
        _renderer.sharedMaterials = flashMats;
    }

    private void RestoreOriginal()
    {
        if (_renderer == null || _originalMaterials == null) return;
        _renderer.sharedMaterials = _originalMaterials;
    }
}
