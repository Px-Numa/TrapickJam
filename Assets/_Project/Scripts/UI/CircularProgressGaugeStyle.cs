using System;
using UnityEngine;

[Serializable]
public class CircularProgressGaugeStyle
{
    [SerializeField] private Color _outlineColor = new Color(0f, 0f, 0f, 0.9f);
    [SerializeField] private Color _backgroundColor = new Color(0f, 0f, 0f, 0.7f);
    [SerializeField] private Color _progressColor = new Color(0.08f, 0.85f, 1f, 0.95f);
    [SerializeField] private Color _warningColor = new Color(1f, 0.22f, 0.08f, 1f);
    [SerializeField, Range(0f, 1f)] private float _warningThreshold = 0.75f;
    [SerializeField] private Vector3 _worldOffset = new Vector3(0f, 1.2f, 0f);
    [SerializeField] private Vector2 _screenOffsetPixels = new Vector2(0f, 72f);
    [SerializeField, Min(0.05f)] private float _worldDiameter = 0.95f;
    [SerializeField] private bool _pulseNearComplete = true;
    [SerializeField, Range(0f, 1f)] private float _pulseThreshold = 0.85f;
    [SerializeField, Min(0f)] private float _pulseScale = 0.12f;

    public static CircularProgressGaugeStyle Danger()
    {
        return new CircularProgressGaugeStyle
        {
            _progressColor = new Color(1f, 0.55f, 0.08f, 0.95f),
            _warningColor = new Color(1f, 0.08f, 0.03f, 1f),
            _warningThreshold = 0.55f,
            _worldOffset = new Vector3(0f, 0.8f, 0f),
            _screenOffsetPixels = new Vector2(0f, 92f),
            _worldDiameter = 1.15f,
            _pulseNearComplete = true,
            _pulseThreshold = 0.7f,
            _pulseScale = 0.16f
        };
    }

    public static CircularProgressGaugeStyle Recovery()
    {
        return new CircularProgressGaugeStyle
        {
            _progressColor = new Color(0.05f, 0.95f, 0.65f, 0.95f),
            _warningColor = new Color(0.75f, 1f, 0.2f, 1f),
            _warningThreshold = 0.8f,
            _worldOffset = new Vector3(0f, 0.7f, 0f),
            _screenOffsetPixels = new Vector2(0f, 84f),
            _worldDiameter = 1.0f,
            _pulseNearComplete = true,
            _pulseThreshold = 0.9f,
            _pulseScale = 0.08f
        };
    }

    public static CircularProgressGaugeStyle DecoyLifetime()
    {
        return new CircularProgressGaugeStyle
        {
            _progressColor = new Color(0.65f, 0.92f, 1f, 0.95f),
            _warningColor = new Color(1f, 0.82f, 0.12f, 1f),
            _warningThreshold = 0.7f,
            _worldOffset = new Vector3(0f, 0.9f, 0f),
            _screenOffsetPixels = new Vector2(0f, 88f),
            _worldDiameter = 1.05f,
            _pulseNearComplete = true,
            _pulseThreshold = 0.85f,
            _pulseScale = 0.1f
        };
    }

    public static CircularProgressGaugeStyle ElectricCharge()
    {
        Color electricBlue = new Color(0.12f, 0.72f, 1f, 0.98f);
        return new CircularProgressGaugeStyle
        {
            _progressColor = electricBlue,
            _warningColor = new Color(0.75f, 0.95f, 1f, 1f),
            _warningThreshold = 0.72f,
            _worldOffset = new Vector3(0f, 0.35f, 0f),
            _screenOffsetPixels = new Vector2(0f, 104f),
            _worldDiameter = 1.2f,
            _pulseNearComplete = true,
            _pulseThreshold = 0.78f,
            _pulseScale = 0.14f
        };
    }

    /// <summary>
    /// トラップ設置ディレイ（実体化までの待ち時間）専用のプリセット。
    ///
    /// 他のプリセットと違い、進捗が進んでも色が変わらない「常に水色」のデザインにする。
    /// SetProgress() は進捗に応じて必ず ProgressColor から WarningColor へ Lerp するため、
    /// 両方に同じ水色を入れることで補間結果を常に同じ色に固定している
    /// （CircularProgressGauge 側を分岐で汚さずに済ませるための設計）。
    /// </summary>
    public static CircularProgressGaugeStyle Placement()
    {
        // 実体化ゲージの水色。ProgressColor と WarningColor は必ず同じ値にすること。
        // 片方だけ変更すると進捗後半で色が変化してしまう。
        Color placementCyan = new Color(0.30f, 0.80f, 1f, 0.95f);

        return new CircularProgressGaugeStyle
        {
            _progressColor = placementCyan,
            _warningColor = placementCyan,
            _warningThreshold = 0.9f,
            _worldOffset = new Vector3(0f, 0.9f, 0f),
            _screenOffsetPixels = new Vector2(0f, 84f),
            _worldDiameter = 1.0f,
            _pulseNearComplete = true,
            _pulseThreshold = 0.9f,
            _pulseScale = 0.08f
        };
    }

    public void EnsureMinimumVisibility(float minWorldDiameter, float minScreenOffsetY)
    {
        _worldDiameter = Mathf.Max(_worldDiameter, minWorldDiameter);
        if (_screenOffsetPixels.y < minScreenOffsetY)
        {
            _screenOffsetPixels.y = minScreenOffsetY;
        }

        if (_backgroundColor.a < 0.7f)
        {
            _backgroundColor.a = 0.7f;
        }

        if (_outlineColor.a < 0.85f)
        {
            _outlineColor.a = 0.85f;
        }
    }

    public Color OutlineColor => _outlineColor;
    public Color BackgroundColor => _backgroundColor;
    public Color ProgressColor => _progressColor;
    public Color WarningColor => _warningColor;
    public float WarningThreshold => _warningThreshold;
    public Vector3 WorldOffset => _worldOffset;
    public Vector2 ScreenOffsetPixels => _screenOffsetPixels;
    public float WorldDiameter => _worldDiameter;
    public bool PulseNearComplete => _pulseNearComplete;
    public float PulseThreshold => _pulseThreshold;
    public float PulseScale => _pulseScale;
}
