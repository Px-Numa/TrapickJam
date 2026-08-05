using UnityEngine;

public static class IhoneHint
{
    private const string SettingsResourcePath = "IhoneHintSettings";
    private const string SpeakerName = "IHone";

    private static IhoneHintSettings _settings;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCachedSettings()
    {
        _settings = null;
    }

    public static bool Show(string text, Texture characterImage = null)
    {
        IhoneHintSettings settings = GetSettings();
        float duration = settings != null
            ? settings.DefaultDisplayDuration
            : 4f;

        return Show(text, duration, characterImage);
    }

    public static bool Show(
        string text,
        float duration,
        Texture characterImage = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        MessageManager manager = MessageManager.GetOrCreate();
        if (manager == null)
        {
            return false;
        }

        manager.ShowImmediateHint(
            SpeakerName,
            text,
            ResolveCharacterImage(characterImage),
            Mathf.Max(0.1f, duration)
        );
        return true;
    }

    public static bool ShowPersistent(
        string text,
        Texture characterImage = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        MessageManager manager = MessageManager.GetOrCreate();
        if (manager == null)
        {
            return false;
        }

        manager.ShowImmediateHint(
            SpeakerName,
            text,
            ResolveCharacterImage(characterImage)
        );
        return true;
    }

    public static void Hide()
    {
        MessageManager.Instance?.HideImmediateHint();
    }

    private static Texture ResolveCharacterImage(Texture overrideImage)
    {
        if (overrideImage != null)
        {
            return overrideImage;
        }

        return GetSettings()?.DefaultCharacterImage;
    }

    private static IhoneHintSettings GetSettings()
    {
        if (_settings == null)
        {
            _settings = Resources.Load<IhoneHintSettings>(
                SettingsResourcePath
            );
        }

        return _settings;
    }
}
