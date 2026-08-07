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

    /// <summary>
    /// 他のメッセージを上書きせず、直前の表示が終わってから
    /// <paramref name="requiredIdleSeconds"/> 以上空いているときだけ表示する。
    /// 表示できたときだけ true を返すので、呼び出し側で再挑戦の判断ができる。
    /// </summary>
    /// <param name="duration">
    /// 表示秒数。0以下なら <see cref="IhoneHintSettings.DefaultDisplayDuration"/> を使う。
    /// </param>
    public static bool TryShowWhenIdle(
        string text,
        float requiredIdleSeconds,
        float duration = 0f,
        Texture characterImage = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        MessageManager manager = MessageManager.Instance;

        // MessageManager がまだ無い＝これまで何も表示していないので、間隔の条件は満たしている。
        // ここで GetOrCreate せず Show 側の生成に任せることで、判定だけで常駐物を作らないようにする。
        if (manager != null)
        {
            if (manager.IsMessageVisible)
            {
                return false;
            }

            if (Time.unscaledTime - manager.LastMessageEndUnscaledTime
                < requiredIdleSeconds)
            {
                return false;
            }
        }

        if (duration > 0f)
        {
            return Show(text, duration, characterImage);
        }

        return Show(text, characterImage);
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
