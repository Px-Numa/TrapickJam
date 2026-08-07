using System;
using UnityEngine;

[CreateAssetMenu(fileName = "MouseCursorSettings", menuName = "TrapCollector/UI/Mouse Cursor Settings")]
public class MouseCursorSettings : ScriptableObject
{
    [Serializable]
    public class CursorEntry
    {
        [SerializeField] private string _name;
        [SerializeField] private Texture2D _texture;
        [SerializeField] private Vector2 _hotSpot = new Vector2(0.5f, 0.5f);
        [SerializeField] private Vector2 _displaySize = new Vector2(160f, 160f);
#if UNITY_EDITOR
        [SerializeField] private KeyCode _shortcutKey = KeyCode.None;
#endif

        public string Name => _name;
        public Texture2D Texture => _texture;
        public Vector2 HotSpot => _hotSpot;
        public Vector2 DisplaySize => _displaySize;
#if UNITY_EDITOR
        public KeyCode ShortcutKey => _shortcutKey;
#endif
    }

    [SerializeField] private bool _useCustomCursor = true;
    [SerializeField] private bool _useSoftwareCursor = true;
    [SerializeField, Min(0)] private int _defaultIndex;
#if UNITY_EDITOR
    [SerializeField] private KeyCode _cycleKey = KeyCode.F6;
#endif
    [SerializeField] private CursorEntry[] _cursors = Array.Empty<CursorEntry>();

    public bool UseCustomCursor => _useCustomCursor;
    public bool UseSoftwareCursor => _useSoftwareCursor;
    public int DefaultIndex => _defaultIndex;
#if UNITY_EDITOR
    public KeyCode CycleKey => _cycleKey;
#endif
    public CursorEntry[] Cursors => _cursors;
}
