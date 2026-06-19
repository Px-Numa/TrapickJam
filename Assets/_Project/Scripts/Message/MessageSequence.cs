using System;
using System.Collections.Generic;
using UnityEngine;

public enum MessageDisplayMode
{
    Conversation,
    Hint
}

[Serializable]
public sealed class MessagePage
{
    [SerializeField] private string _speaker;
    [TextArea(3, 8)]
    [SerializeField] private string _text;
    // 未設定ならMessageSequence側のデフォルト画像を使う。
    // 表情差分が必要なページだけここに画像を入れる。
    [SerializeField] private Texture2D _characterImageOverride;

    public string Speaker => _speaker;
    public string Text => _text;
    public Texture2D CharacterImageOverride => _characterImageOverride;
}

[CreateAssetMenu(
    fileName = "MessageSequence",
    menuName = "TrapickJam/Message Sequence")]
public sealed class MessageSequence : ScriptableObject
{
    [SerializeField] private MessageDisplayMode _displayMode = MessageDisplayMode.Conversation;
    [Min(1.0f)]
    [SerializeField] private float _charactersPerSecond = 40.0f;
    [Min(0.1f)]
    [SerializeField] private float _hintDisplaySeconds = 4.0f;
    // 会話全体で使う基本画像。ページ側の上書きがある場合はそちらを優先する。
    [SerializeField] private Texture2D _characterImage;
    [SerializeField] private List<MessagePage> _pages = new();

    public MessageDisplayMode DisplayMode => _displayMode;
    public float CharactersPerSecond => _charactersPerSecond;
    public float HintDisplaySeconds => _hintDisplaySeconds;
    public Texture2D CharacterImage => _characterImage;
    public IReadOnlyList<MessagePage> Pages => _pages;

    public Texture2D GetCharacterImage(MessagePage page)
    {
        // ページごとの差分画像を優先し、未設定なら会話全体の画像に戻す。
        if (page != null && page.CharacterImageOverride != null)
        {
            return page.CharacterImageOverride;
        }

        return _characterImage;
    }
}
