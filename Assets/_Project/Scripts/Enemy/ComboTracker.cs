using UnityEngine;
using System;

// 敵にアタッチし、トラップによるコンボ数を追跡する。
//
// コンボは「敵が Idle に戻ったら途切れる」が、着地した瞬間に即リセットすると
// 着地点に置かれたトラップが敵を捕まえる前にコンボが 0 に戻ってしまう。
// （特にボムトラップは _deceleration=0 で「着地した瞬間に Launched が完了」するため、
//   着地とリセットがほぼ同フレームになり、コンボが繋がらない。）
// そこで、Idle 復帰時は即リセットせず _comboGraceDuration の猶予を設け、
// その間に次のトラップが発動（IncrementCombo）すればコンボを継続できるようにする。
//
// 猶予タイマーの計時は Update で行うが、待機中以外は計時不要なので、
// このコンポーネントの enabled を切り替えて「待機中のみ Update を回す」構成にしている。
// これにより、コンボが非アクティブな大多数の敵で毎フレームの空 Update 呼び出しを避ける。
public class ComboTracker : MonoBehaviour
{
    public static event Action<int> OnAnyComboChanged;  // 全敵から発火する静的イベント

    // コンボが途切れたとみなすまでの猶予時間（秒）。
    // 敵が着地して Idle に戻った直後でも、この時間内に次のトラップが発動すれば
    // コンボを継続できる。着地点トラップの OnTriggerEnter と着地→Idle のフレーム順序差を
    // 吸収するためのバッファであり、長すぎると無関係な敵接触までコンボ扱いになるため短めにする。
    [Min(0.0f)]
    [SerializeField] private float _comboGraceDuration = 0.4f;

    public int CurrentCombo { get; private set; } = 0;

    // リセットまでの残り猶予時間（秒）。待機中（このコンポーネントが enabled の間）のみ意味を持つ。
    private float _resetTimer;

    private void Awake()
    {
        // Update は猶予待機中だけ回せばよい。常時 enabled だと全敵で毎フレーム空処理が走るため、
        // 初期状態では無効化し、RequestReset で待機を開始したときだけ有効化する。
        // （enabled=false でも他スクリプトからの公開メソッド呼び出しは通常どおり動作する。）
        enabled = false;
    }

    // 待機中（enabled=true）のみ呼ばれる。猶予時間を計時し、経過したら実リセットする。
    private void Update()
    {
        _resetTimer -= Time.deltaTime;
        if (_resetTimer <= 0f)
        {
            // 猶予時間内に次のトラップが発動しなかったため、ここで実際にコンボを 0 に戻す。
            CommitReset();
        }
    }

    // トラップ発動時に呼ばれ、コンボを 1 加算する。
    // 加算が起きた時点でコンボは「継続中」とみなせるため、待機中のリセットを取り消す（Update を止める）。
    public void IncrementCombo()
    {
        enabled = false;
        CurrentCombo++;
        OnAnyComboChanged?.Invoke(CurrentCombo);
    }

    // 敵が Idle に戻った際に呼ばれる。即座にはリセットせず、猶予時間の経過後にリセットする。
    // 猶予時間内に IncrementCombo が呼ばれればリセットは取り消される。
    public void RequestReset()
    {
        // コンボが無ければ猶予を設ける必要も無いので、待機を止めて即終了する。
        if (CurrentCombo == 0)
        {
            enabled = false;
            return;
        }

        // 既に待機中（enabled）なら猶予を延長し続けないよう、タイマーを再設定しない。
        if (enabled)
        {
            return;
        }

        _resetTimer = _comboGraceDuration;
        // 待機開始。Update を有効化してタイマーを進める。
        enabled = true;
    }

    // 猶予を介さず即座にコンボを 0 に戻して通知する内部処理。
    private void CommitReset()
    {
        // 猶予タイマーの役目は終わったため Update を止める。
        enabled = false;
        if (CurrentCombo == 0)
        {
            return;
        }
        CurrentCombo = 0;
        OnAnyComboChanged?.Invoke(0);
    }
}
