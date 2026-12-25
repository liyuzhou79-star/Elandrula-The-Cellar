# 素材审计与缺失素材说明

本仓库的素材逐项核对过来源与许可证，完整名单见
[ATTRIBUTION.md](ATTRIBUTION.md)。结论分三类：

## 随仓库分发

- **CC0**：Poly Haven 石墙、石地、天花与木门贴图；Freesound
  尖叫（Breviceps）；sfxfree 小孩鬼叹息（timgormly）；
  OpenGameArt 血迹贴图；DarkDevPars 摇杆界面素材。
  CC0 可自由再分发。
- **Apache-2.0**：Material Icons 图标。
- **SIL OFL 1.1**：龙藏体（Long Cang）、Scrawling Darkly，
  OFL 允许随软件分发。
- **原创**：全部代码、地图与关卡排布、开场图层、游戏图标、
  伊兰德鲁拉形象与模型。

## 不随仓库分发（自行下载放回）

| 素材 | 放回路径 | 原因 |
|---|---|---|
| 背景音乐原文件 | `Assets/Resources/Audio/music-demonic.mp3` | 原文件只随安装包分发，不进仓库 |
| Unity 官方图标 | `Assets/Resources/Intro/unity-icon.png` | 商标素材，不随开源仓库分发 |
| 书本模型 DeathBook | `Assets/Resources/Models/DeathBook/` | 许可证未核实，谨慎起见不二次分发 |

## 说明

- 仓库不含任何签名密钥、密码或令牌；构建 Android 包请使用自己的签名。
- `Library/`、`Temp/`、`Logs/`、`UserSettings/` 等 Unity 生成目录
  不进仓库，见 `.gitignore`。
- Releases 只保留最新版安装包，旧版随新版发布而移除。
