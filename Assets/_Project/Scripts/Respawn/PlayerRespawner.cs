using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerHealth))]
public sealed class PlayerRespawner : MonoBehaviour
{
    private CharacterController _characterController;
    private PlayerMovement _playerMovement;
    private PlayerHealth _playerHealth;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _playerMovement = GetComponent<PlayerMovement>();
        _playerHealth = GetComponent<PlayerHealth>();
    }

    private void OnEnable()
    {
        _playerHealth.OnDied += HandlePlayerDied;
    }

    private void OnDisable()
    {
        _playerHealth.OnDied -= HandlePlayerDied;
    }

    private void Start()
    {
        if (!RespawnSession.TryConsumeRespawn(
                SceneManager.GetActiveScene().name,
                out RespawnData data))
        {
            return;
        }

        StartCoroutine(RestoreAfterSceneInitialization(data));
    }

    private IEnumerator RestoreAfterSceneInitialization(RespawnData data)
    {
        // TutorialController や各部屋の Start が初期状態を構築してから、
        // チェックポイント時点の状態を最後に上書きする。
        yield return null;

        data.StateSnapshot?.Restore(SceneManager.GetActiveScene().name);

        _characterController.enabled = false;
        transform.SetPositionAndRotation(data.Position, data.Rotation);
        _playerMovement.SetFacingDirection(data.Rotation * Vector3.forward);
        _characterController.enabled = true;
        RestorePlayerCamera();

        Debug.Log(
            $"[PlayerRespawner] プレイヤーをリスポーンしました: {data.Position}",
            this);
    }

    private void RestorePlayerCamera()
    {
        if (Camera.main == null)
        {
            return;
        }

        TopDownCameraController cameraController =
            Camera.main.GetComponent<TopDownCameraController>();

        if (cameraController == null)
        {
            return;
        }

        cameraController.SetFollowTarget(transform);
        cameraController.SnapToCurrentMode();
    }

    private void HandlePlayerDied()
    {
        RespawnSession.RequestRespawn();
    }
}
