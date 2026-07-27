using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Collider))]
public sealed class RespawnPoint : MonoBehaviour
{
    [SerializeField] private Transform _spawnTransform;

    public bool IsActivated { get; private set; }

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

        RespawnSession.SaveCheckpoint(
            SceneManager.GetActiveScene().name,
            spawnTransform.position,
            spawnTransform.rotation);

        IsActivated = true;

        Debug.Log(
            $"[RespawnPoint] リスポーン地点を保存しました: "
            + $"{SceneManager.GetActiveScene().name} / {spawnTransform.position}",
            this);
    }
}
