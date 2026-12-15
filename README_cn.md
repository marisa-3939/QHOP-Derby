# QHOP Derby 空岛赛道

[日本語](README.md)

用 Unity Hub 打开此项目，使用 Unity 6000.0.45f1（URP 17）。

| 场景 | 用途 |
| --- | --- |
| Assets/Scenes/SkyIslandDerby.unity | 约 3 公里的正式混合赛道。沿途可抽取秋季、冬季、竹林、神社和樱花大阪主题。 |
| Assets/Scenes/SeasonRelayTest.unity | 可指定路线种子、布景种子和中段主题优先级的测试场景。 |

打开任一场景按 Play，或在编辑模式下选择 **QHOP → Sky Islands → Observe full course** 生成全程并切换观赛机位。测试场景可用路线种子 **3939**、布景种子 **823**，依次添加 **Osaka、Shrine、Bamboo**，查看三种主题同场。Windows 构建入口、操作方法和 Blender 源文件见[空岛赛道指南](docs/SKY_ISLAND_DERBY_cn.md)。

在 Unity 菜单中选择 **QHOP → Sky Islands → Build eight-horse race**，默认生成 `Builds/SkyAudioRace/SkyIslandRace.exe`。正式版用 Unity Inference Engine 2.2.1 加载随项目提供的 `SkyCruise.onnx`，一次为八匹马推理。编辑器默认保留赛道观察模式。

[实验模型与校验值](https://github.com/marisa-3939/QHOP-Derby/releases/tag/course-2026-12-15)包含 400 米实验的专用模型和 8 m/s 检查点。它们与正式赛道的冲刺接口不兼容，本版只启用巡航。

低速和中速的 PyTorch 检查点可在 [GitHub Release](https://github.com/marisa-3939/QHOP-Derby/releases/tag/course-2026-12-01) 下载。
