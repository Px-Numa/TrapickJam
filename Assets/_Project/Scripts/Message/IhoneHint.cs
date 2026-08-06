using UnityEngine;

public static class IhoneHint
{
    private const string SpeakerName = "IHone";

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
        // 読み込みとキャッシュは設定アセット側に集約している。
        // MessageRuntimeView も同じ経路を使うため、実体は常に1つになる。
        return IhoneHintSettings.GetOrLoad();
    }
}
