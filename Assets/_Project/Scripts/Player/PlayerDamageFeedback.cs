using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerDamageFeedback : MonoBehaviour
{
    private const string DefaultFeedbackResourcePath = "Feedbacks/FC_Player_Damage";
    private static Material _fallbackParticleMaterial;

    [SerializeField] private PlayerHealth _playerHealth;
    [SerializeField] private FeedbackCue _damageFeedback;
    [SerializeField] private ParticleSystem _accentEffectPrefab;
    [SerializeField] private Vector3 _accentEffectOffset = new Vector3(0f, 0.95f, 0f);
    [SerializeField, Min(0.01f)] private float _accentEffectScale = 0.72f;
    [SerializeField, Min(0.1f)] private float _accentEffectLifetime = 1.2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoadedHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToExistingPlayers();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachToExistingPlayers()
    {
        PlayerHealth[] playerHealths = FindObjectsByType<PlayerHealth>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        foreach (PlayerHealth playerHealth in playerHealths)
        {
            if (playerHealth == null || playerHealth.GetComponent<PlayerDamageFeedback>() != null)
            {
                continue;
            }

            PlayerDamageFeedback feedback = playerHealth.gameObject.AddComponent<PlayerDamageFeedback>();
            feedback._playerHealth = playerHealth;
        }
    }

    private void Awake()
    {
        if (_playerHealth == null)
        {
            _playerHealth = GetComponent<PlayerHealth>();
        }

        if (_damageFeedback == null)
        {
            _damageFeedback = Resources.Load<FeedbackCue>(DefaultFeedbackResourcePath);
        }
    }

    private void OnEnable()
    {
        if (_playerHealth != null)
        {
            _playerHealth.OnDamaged += PlayDamageFeedback;
        }
    }

    private void OnDisable()
    {
        if (_playerHealth != null)
        {
            _playerHealth.OnDamaged -= PlayDamageFeedback;
        }
    }

    private void PlayDamageFeedback()
    {
        FeedbackPlayer.Play(_damageFeedback, transform.position, transform.forward);
        PlayAccentEffect();
    }

    private void PlayAccentEffect()
    {
        if (_accentEffectPrefab == null)
        {
            PlayFallbackSparks();
            return;
        }

        Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
            * _accentEffectPrefab.transform.rotation;
        ParticleSystem effect = Instantiate(
            _accentEffectPrefab,
            transform.position + _accentEffectOffset,
            rotation
        );

        effect.transform.localScale *= _accentEffectScale;
        Destroy(effect.gameObject, _accentEffectLifetime);
    }

    private void PlayFallbackSparks()
    {
        GameObject effectObject = new GameObject("PlayerDamageFallbackSparks");
        effectObject.transform.position = transform.position + _accentEffectOffset;

        ParticleSystem particles = effectObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.18f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.95f, 0.35f, 1f),
            new Color(1f, 0.45f, 0.12f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.12f;

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.material = GetFallbackParticleMaterial();

        particles.Play();
        Destroy(effectObject, _accentEffectLifetime);
    }

    private static Material GetFallbackParticleMaterial()
    {
        if (_fallbackParticleMaterial != null)
        {
            return _fallbackParticleMaterial;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        _fallbackParticleMaterial = new Material(shader)
        {
            name = "GeneratedPlayerDamageSparkMaterial"
        };
        return _fallbackParticleMaterial;
    }
}
