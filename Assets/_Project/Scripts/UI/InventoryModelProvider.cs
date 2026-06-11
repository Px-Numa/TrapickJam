using UnityEngine;

/// <summary>
/// エディタ上のScriptableObjectからランタイム用のオブジェクトを生成するコンポーネント。
/// </summary>
public class InventoryModelProvider : MonoBehaviour
{
    [SerializeField] private InventoryModel _sourceModel;

    private InventoryModel _runtimeModel;

    public InventoryModel Model
    {
        get
        {
            if (!Application.isPlaying)
            {
                return _sourceModel;
            }

            if (_runtimeModel == null && _sourceModel != null)
            {
                // 実装意図:
                // Play中はasset本体ではなくランタイムコピーを返す。
                // これにより、罠の消費・回収でInventoryModel.assetの初期値が汚れない。
                _runtimeModel = _sourceModel.CreateRuntimeCopy();
            }

            return _runtimeModel;
        }
    }

    private void Awake()
    {
        if (_sourceModel == null)
        {
            Debug.LogError("[InventoryModelProvider] SourceModelが未設定です。", this);
            return;
        }

        _ = Model;
    }

    private void OnDestroy()
    {
        if (_runtimeModel == null)
        {
            return;
        }

        Destroy(_runtimeModel);
        _runtimeModel = null;
    }
}
