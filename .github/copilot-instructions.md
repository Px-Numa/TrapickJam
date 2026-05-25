# Copilot Instructions

このリポジトリはUnity製ゲーム「TrapCollector」の開発用リポジトリです。

## 前提
- Unityプロジェクトです。
- レビューには日本語を利用してください。
- C#を使用します。
- mainブランチには直接Pushせず，Pull Requestを通して変更します。
- `.meta` ファイルは削除しないでください。
- `Library/`, `Temp/`, `Logs/`, `UserSettings/` はGit管理対象外です。

## C#の方針
- クラス名とメソッド名はPascalCaseにしてください。
- ローカル変数と引数はcamelCaseにしてください。
- privateフィールドは `_camelCase` にしてください。
- Inspectorで調整する値は `[SerializeField] private` を基本にしてください。
- 1つのクラスに役割を詰め込みすぎず，責務ごとに分けてください。

## レビュー時に重視すること
- Unityで参照切れが起きそうな変更がないか
- `.meta` ファイルの削除や不要な変更がないか
- Sceneの競合リスクがないか
- 命名規則に反していないか
- コードの責務が大きくなりすぎていないか
- Null参照が起きそうな箇所がないか
- 不要な public フィールドがないか