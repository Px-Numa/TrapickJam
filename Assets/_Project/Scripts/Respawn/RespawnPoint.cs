using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Collider))]
public sealed class RespawnPoint : MonoBehaviour
{
    private const string SaveMessageResourcePath =
        "TutorialGuideMessage";
    private const string SaveMessageSpeaker = "IHone";
    private const string SaveMessageText = "セーブしたよ！";

    private static MessageSequence _saveMessageSequence;
    private static RespawnPoint _activeRespawnPoint;

    [Header("References")]
    [SerializeField] private Transform _spawnTransform;
    [SerializeField] private FeedbackCue _saveFeedback;

    public bool IsActivated { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        _activeRespawnPoint = null;
    }

    private void Awake()
    {
        if (_saveMessageSequence != null)
        {
            return;
        }

        MessageSequence guideMessage =
            Resources.Load<MessageSequence>(
                SaveMessageResourcePath);

        Texture2D characterImage =
            guideMessage != null
                ? guideMessage.CharacterImage
                : null;

        _saveMessageSequence =
            MessageSequence.CreateRuntime(
                "SavePointMessage",
                MessageDisplayMode.Hint,
                characterImage,
                40f,
                3f,
                new[]
                {
                    MessagePage.Create(
                        SaveMessageSpeaker,
                        SaveMessageText)
                });
    }

    private void Reset()
    {
        Collider trigger = GetComponent<Collider>();
        trigger.isTrigger = true;

        _spawnTransform = transform;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() == null)
        {
            return;
        }

        Transform spawnTransform = _spawnTransform != null
            ? _spawnTransform
            : transform;

        PlayerHealth playerHealth =
            other.GetComponentInParent<PlayerHealth>();
        playerHealth?.RestoreFullHealth();

        // 同じセーブポイントへ戻った場合も、その時点の所持罠・敵・扉などを更新する。
        RespawnSession.SaveCheckpoint(
            SceneManager.GetActiveScene().name,
            spawnTransform.position,
            spawnTransform.rotation);

        if (_activeRespawnPoint == this)
        {
            return;
        }

        FeedbackPlayer.Play(
            _saveFeedback,
            spawnTransform.position,
            Vector3.up,
            0,
            false);

        if (MessageManager.Instance != null
            && _saveMessageSequence != null)
        {
            MessageManager.Instance.Enqueue(
                _saveMessageSequence);
        }

        if (_activeRespawnPoint != null)
        {
            _activeRespawnPoint.IsActivated = false;
        }

        _activeRespawnPoint = this;
        IsActivated = true;

        Debug.Log(
            $"[RespawnPoint] リスポーン地点を保存しました: "
            + $"{SceneManager.GetActiveScene().name} / {spawnTransform.position}",
            this);
    }

}
