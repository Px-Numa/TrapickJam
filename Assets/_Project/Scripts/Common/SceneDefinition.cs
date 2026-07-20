using System;
using UnityEngine;

/// <summary>
/// 外部からシーンを指定するときのシーンのニックネーム群。
/// </summary>
public enum SceneType
{
    Title,
    MainGame,
    Gameover
}

/// <summary>
/// 1つのシーンに関する設定をまとめたデータクラス。
/// </summary>
[Serializable]
public sealed class SceneDefinition
{
    [SerializeField] private SceneType _sceneType;
    [SerializeField] private string _sceneName;
    [SerializeField] private AudioClip _bgm;

    /// <summary>
    /// 外部からシーンを指定するときに使うニックネーム。
    /// </summary>
    public SceneType SceneType => _sceneType;

    /// <summary>
    /// 実際のシーン名。
    /// SceneTypeがあるので頻繁に変更しても問題にならない。
    /// </summary>
    public string SceneName => _sceneName;

    /// <summary>
    /// そのシーンで再生するBGM。
    /// nullの場合はBGMを再生しない。
    /// </summary>
    public AudioClip Bgm => _bgm;
}