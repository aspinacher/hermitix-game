# hermitix-game · 多游戏工作区

多游戏工作区：**公共规范** + **游戏工程** + **取证工程**三棵树。

| 树 | 路径 | 职责 | 说明 |
|---|---|---|---|
| 公共规范 | [docs/](docs/) | 工作区级强制要求（平台/输入/目录/质量门/IP/文档纪律） | 最高层文档地图；各子项目不得与其冲突 |
| 游戏工程 | [rotk-myriad/](rotk-myriad/) | 《三国演义·万象书》——FC《吞食天地2 诸葛孔明传》复刻学习项目 | **唯一总闸** `docs/游戏总纲.md`；Godot 4.7.2 mono + .NET 8；一周目 = FC 内容完全复刻 + 高清渲染，二周目及以后 = 3D |
| 取证工程 | [research/tunshi-fc/](research/tunshi-fc/) | FC ROM 逆向取证（地图/文本/字形/剧本/存档全链） | 取证侧产物；**不含游戏工程代码**；素材含原版提取物，不可分发 |

- 公共要求：[docs/需求文档/公共游戏开发要求-20261205.md](docs/需求文档/公共游戏开发要求-20261205.md)
- 取证工程总纲：[research/tunshi-fc/README.md](research/tunshi-fc/README.md)
- 游戏发版：**v0.1.0 已上线**（2026-12-03，main=636e1c6）——[gitee Release v0.1.0](https://gitee.com/aspinacher/hermitix-game/releases/v0.1.0) 提供 MSI 安装包 + 7z 便携整包双制品（Windows x64）；一键发版链见 `rotk-myriad/scripts/release.sh`
- 仓库：gitee.com/aspinacher/hermitix-game（主分支 main；可运行节点即时提交，见 rotk-myriad/docs/07-研发流程与信息沉淀规范.md）
