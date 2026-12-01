# QHOP Derby

[简体中文](README_cn.md)

Unity 6000.0.45f1 / URP 17 の空島コース。Unity Hub からこのリポジトリを開き、以下のシーンを再生します。

| シーン | 内容 |
| --- | --- |
| Assets/Scenes/SkyIslandDerby.unity | 約 3 km の本番コース。草原、秋、雪、竹林、神社、大阪の桜を組み合わせます。 |
| Assets/Scenes/SeasonRelayTest.unity | ルートと景観のシード、テーマの優先順位を指定できるプレビュー。 |

編集モードでは **QHOP → Sky Islands → Observe full course** からコース全体を生成し、観戦カメラを操作できます。設定可能な Windows プレビューは同じメニューの **Build configurable course preview player** から作成できます。シードの例、操作方法、Blender ソースは[コースガイド（中国語）](docs/SKY_ISLAND_DERBY_cn.md)を参照してください。

低速・中速の PyTorch チェックポイントは [GitHub Release](https://github.com/marisa-3939/QHOP-Derby/releases/tag/course-2026-12-01) から取得できます。シーンの馬と騎手はコース観察用のプレビュー動作で移動します。
