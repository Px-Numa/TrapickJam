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
    [SerializeField] private Texture2D _characterImage;
    [SerializeField] private List<MessagePage> _pages = new();

    public MessageDisplayMode DisplayMode => _displayMode;
    public float CharactersPerSecond => _charactersPerSecond;
    public float HintDisplaySeconds => _hintDisplaySeconds;
    public Texture2D CharacterImage => _characterImage;
    public IReadOnlyList<MessagePage> Pages => _pages;

    public Texture2D GetCharacterImage(MessagePage page)
    {
        if (page != null && page.CharacterImageOverride != null)
        {
            return page.CharacterImageOverride;
        }

        return _characterImage;
    }
}
