using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class InventorySlot : BaseSlot, 
    IPointerEnterHandler, IPointerExitHandler, 
    IBeginDragHandler, IDragHandler, IEndDragHandler, 
    IDropHandler, IPointerClickHandler
{
    private const int DragSoundSampleRate = 44100;
    private const float DragSoundFrequency = 660f;
    private const float DragSoundDuration = 0.04f;
    private const float DragSoundVolume = 0.13f;

    private static AudioClip _dragStartClip;

    private Transform _dragDomain; //ドラッグアイコンを描画するためのCanvas
    private GameObject _dragIcon; //ドラッグ時にマウスに追従するアイテム画像
    [SerializeField] private RectTransform _itemInSlot; //ドラッグ時にマウスに追従するオブジェクト
    private Image _statusItemImage;
    private TMP_Text _statusItemName;
    private TMP_Text _statusItemParameter;
    private TMP_Text _statusItemOverview;

    protected override void Awake()
    {
        base.Awake();

        // ステータス画面のオブジェクトを取得
        _statusItemImage = GameObject.Find("StatusItemImage").GetComponent<Image>();
        _statusItemName = GameObject.Find("ItemName").GetComponent<TMP_Text>();
        _statusItemParameter = GameObject.Find("Parameter").GetComponent<TMP_Text>();
        _statusItemOverview = GameObject.Find("Overview").GetComponent<TMP_Text>();

        if (_statusItemImage == null)
        {
            Debug.LogError("StatusItemImageが未設定です。", this);
            return;
        }
        if (_statusItemName == null)
        {
            Debug.LogError("StatusItemNameが未設定です。", this);
            return;
        }
        if (_statusItemParameter == null)
        {
            Debug.LogError("StatusItemParameterが未設定です。", this);
            return;
        }
        if (_statusItemOverview == null)
        {
            Debug.LogError("StatusItemOverviewが未設定です。", this);
            return;
        }

        _statusItemName.fontStyle |= FontStyles.Bold;
        _statusItemParameter.fontStyle |= FontStyles.Bold;
        _statusItemOverview.fontStyle |= FontStyles.Bold;

        //ドラッグアイコンの描画オブジェクトを取得
        _dragDomain = GameObject.Find("InventoryCanvas").transform;
        if (_dragDomain == null)
        {
            Debug.LogError("_dragDomainが見つかりません。", this);
            return;
        }

        _statusItemImage.sprite = null;
        _statusItemImage.enabled = false;
    }

    private void OnDisable()
    {
        // インベントリを閉じたらフォーカスとステータスを消す
        EraseStatus();
        SetFocus(false);

        // ドラッグ中に閉じられた場合の処理
        InventoryController.Instance.IsDraggingItem = false; //ドラッグ終了
        if (_dragIcon != null) 
        {
            Destroy(_dragIcon);
            _dragIcon = null;
        }
        _itemInSlot.gameObject.SetActive(true);
        Refresh();
    }


    public void OnPointerEnter(PointerEventData eventData)
    {
        SetFocus(true);

        // ステータスを表示
        if (InventoryController.Instance.IsDraggingItem) return; //ドラッグ中はステータスを更新しない
        ShowStatus();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
       SetFocus(false);

       // ステータス非表示
       if (InventoryController.Instance.IsDraggingItem) return; //ドラッグ中はステータスを消さない
       if (Input.GetMouseButton(0)) return; //マウスボタンを押している間は消さない(ドラッグ発動が遅れる場合の対策)
        EraseStatus();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        TrapSlot slot = GetSlot();
        if (slot == null || slot.IsEmpty) return;

        PlayDragStartSound();
        InventoryController.Instance.IsDraggingItem = true; //ドラッグ開始

        // アイテムオブジェクトを複製し、元を非表示にする
        _dragIcon = Instantiate(_itemInSlot.gameObject, _dragDomain);
        _itemInSlot.gameObject.SetActive(false);
        RectTransform dragRect = _dragIcon.GetComponent<RectTransform>();
        RectTransform srcRect = _itemInSlot.GetComponent<RectTransform>();

        // アンカーを中央固定にしてストレッチの影響を受けないようにする
        dragRect.anchorMin = new Vector2(0.5f, 0.5f);
        dragRect.anchorMax = new Vector2(0.5f, 0.5f);
        dragRect.pivot = srcRect.pivot;

        // サイズを元と同じにする
        dragRect.sizeDelta = srcRect.rect.size;
        // マウス位置に移動
        _dragIcon.transform.position = eventData.position;
        
        // RaycastTarget を無効化
        foreach (var img in _dragIcon.GetComponentsInChildren<Image>())
            img.raycastTarget = false;
        foreach (var txt in _dragIcon.GetComponentsInChildren<TMP_Text>())
            txt.raycastTarget = false;
    }

    private static void PlayDragStartSound()
    {
        _dragStartClip ??= CreateDragStartClip();

        if (_dragStartClip == null)
        {
            return;
        }

        GameObject audioObject = new GameObject("InventoryDragStartAudio");
        AudioSource source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.PlayOneShot(_dragStartClip, DragSoundVolume);
        Destroy(audioObject, _dragStartClip.length + 0.05f);
    }

    private static AudioClip CreateDragStartClip()
    {
        int sampleCount = Mathf.Max(1, Mathf.CeilToInt(DragSoundSampleRate * DragSoundDuration));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / DragSoundSampleRate;
            float progress = (float)i / sampleCount;
            float envelope = 1f - progress;
            samples[i] = Mathf.Sin(t * DragSoundFrequency * Mathf.PI * 2f) * envelope;
        }

        AudioClip clip = AudioClip.Create("RuntimeInventoryDragStart", sampleCount, 1, DragSoundSampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_dragIcon != null)
        {
            _dragIcon.transform.position = eventData.position;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        InventoryController.Instance.IsDraggingItem = false; //ドラッグ終了

        if (_dragIcon != null)
        {
            Destroy(_dragIcon);
            _dragIcon = null;
        }

        _itemInSlot.gameObject.SetActive(true);
        Refresh();

        // ドラッグ終了時にマウスが乗っているUIを取得し、
        // そのUIがInventorySlotを持っているかを判定する
        GameObject hovered = eventData.pointerEnter;
        InventorySlot hoveredSlot = hovered ? hovered.GetComponentInParent<InventorySlot>() : null;
        if (hoveredSlot == null) EraseStatus(); // どのスロット上にもいない場合だけステータスを消す
        
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (!InventoryController.Instance.IsDraggingItem) return;
        InventorySlot from = eventData.pointerDrag?.GetComponent<InventorySlot>();

        if (from == null) return;

        // 実装意図:
        // UI側では移動ルールを判断せず、スロット交換はInventoryModelへ集約する。
        _model.SwapSlots(
            from._isHotbar,
            from._index,
            _isHotbar,
            _index
        );
    }

    /// <summary>
    /// 自身の現在の情報を取得する。
    /// </summary>
    protected override TrapSlot GetSlot()
    {   
        return _isHotbar
            ? _model?.GetHotbarSlot(_index)
            : _model?.GetInventorySlot(_index);
    }

    /// <summary>
    /// 自身に格納されているアイテムのステータスを表示する
    /// </summary>
    private void ShowStatus()
    {
        TrapSlot slot = GetSlot();
        if (slot!=null && !slot.IsEmpty)
        {
            TrapInstance trapInstance = slot.TrapPrefab;

            Sprite icon = TrapIconProvider.GetIcon(trapInstance);
            _statusItemImage.sprite = icon;
            _statusItemImage.enabled = icon != null;
            _statusItemName.SetText(trapInstance.DisplayName);
            _statusItemParameter.SetText("カテゴリ: " + trapInstance.Category.ToString());
            _statusItemOverview.SetText(TrapDescriptionFormatter.BuildOverviewText(trapInstance));
        }
    }

    /// <summary>
    /// 表示されているステータスを消す
    /// </summary>
    private void EraseStatus()
    {
        if (_statusItemImage != null)
        {
            _statusItemImage.sprite = null;
            _statusItemImage.enabled = false;
        }
        _statusItemName?.SetText("");
        _statusItemParameter?.SetText("");
        _statusItemOverview?.SetText("");
    }
}
