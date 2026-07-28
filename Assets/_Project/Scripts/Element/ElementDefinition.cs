using UnityEngine;

// 属性の定義データ（データ層）。
// 名前に加え、属性状態になった際の「膜（オーバーレイ）の色」と「状態の既定持続秒」を保持する。
[CreateAssetMenu(fileName = "Element", menuName = "TrapCollector/Element")]
public class ElementDefinition : ScriptableObject
{
    [SerializeField] private string _elementName;                    // 属性名（デバッグ・識別用）
    [SerializeField] private Color _statusColor = Color.white;       // 属性状態時に体へ重ねる膜の色（Water=青 / Fire=赤 / Oil=橙寄りの黄）
    [SerializeField, Min(0f)] private float _statusDuration = 2f;    // 属性状態の既定持続時間（秒）。反応で明示秒数が指定されない場合に使う
    [SerializeField, Range(0.05f, 1f)] private float _movementSpeedMultiplier = 1f;
    [SerializeField] private bool _persistsAsStatus = true;

    public string ElementName => _elementName;
    public Color StatusColor => _statusColor;
    public float StatusDuration => _statusDuration;
    public float MovementSpeedMultiplier => _movementSpeedMultiplier;
    public bool PersistsAsStatus => _persistsAsStatus;
}
