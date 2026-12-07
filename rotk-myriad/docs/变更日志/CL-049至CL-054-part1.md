# 变更日志档案 · CL-049至CL-054-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-04 · E-01 定案执行（方案②）：删除御前朱灵+路昭入队，御前遭遇改为献帝袁术令对话【P1】

- **背景**：CL-58 §7 主线全链实证（《复刻版宫殿开场实证_20261204.md》）定案——用户指定的复刻参照版 ROM 实测**御前无朱灵+路昭入队**：御前对话=名框「皇帝」+「刘皇叔，淮南袁术十恶不赦，请皇叔去讨伐袁术」**单页**（frame 11200-11245）；侧侍仅 1 页「我是露昭」且对话前后 **WRAM diff=0 字节**；开局命令菜单仅刘备 ↔ rules.newGame.partyIds 一致。与原作档案《开场全链实证.md》§109（原版「对话后朱灵+路昭入队」）构成复刻版改写分歧（E-01）。用户确认按推荐 ②→③ 两步走，本批执行②。
- **改动**：
  - `data/maps/xuzhou_palace.json`：删除 joinZhuLu 触发器（triggers → []，含其 before 文案「曹操：宫外有二壮士……」——E-01 分歧内容，不保留）；献帝 NPC 对话补实测文本（「献帝：刘皇叔，淮南袁术十恶不赦，请皇叔去讨伐袁术。」，名框实证为「皇帝」，引擎按 NPC 名渲染）；宫殿自此无任何 join 触发器。
  - `scripts/Core/SelfTest.cs`：3 处断言重写——① 徐州城链要素（宫殿无 join 触发 + 献帝对话含袁术令 + 城/桥 join 齐备 + 朱灵路昭武将数据保留）；② 加入链顺序 刘备→朱灵→路昭→关羽→张飞 → **刘备→关羽→张飞**（幂等断言保留）；③ 宫殿站位（去触发区要求，改验献帝袁术令对话必填）。
  - 注释更新：GameState.cs 开局链口径、MapScene.cs 入队/离队注释（CL-04 离队机制层保留为通用能力；「回城朱灵路昭离队」剧情触发器作废——无入队无从离队，原 CL-17 计划随之关闭）。
- **影响面**：开局队伍由 3 人（刘备+朱灵+路昭）改为 1 人（刘备），与复刻版实测链路一致；第一章袁术军征战队伍构成随链条后移（宫门关羽、桥头张飞不变）；「离队触发器待 Q-05+CL-17」事项由本批取证关闭（Q-05 已由 E-01 实证替代）。
- **验证**：四门禁全绿——dotnet build 0 警告 0 错误；mono --headless --import rc=0；selftest **78 PASS / 0 FAIL**（3 处重写断言逐条核验 PASS）；doc gate 187 键 DOC_GATE_OK。数据/文案变更不涉视觉（触发器不可见、NPC 未动）→ shotgate 宫殿视点 ref 不受影响。
- **未落（下一步）**：方案③——侧侍路人 NPC（c18-19 M15/M17 落位）与对话（路昭「我是露昭」实测文本；朱灵侧按 CL-19 文案重写许可新拟），独立小卡执行，届时 NPC 可见需跑 shotgate ref 重建。

- **背景（用户指令）**：「报错文件不存在有可能是目录输出错了」→「输出错误的目录需要修正，并且需要彻底解决同类问题」。系统排查后定性为**工程结构变更后硬编码路径大面积失效**：① rotk-myriad 扁平化（game/ 子目录消失）；② 旧项目根 `吞食复刻/` 已更名 `research/tunshi-fc/`；③ 用户桌面 ROM 交付件曾丢失（原版 ROM 一度只剩 Trae 附件临时目录副本）；④ generation_registry.json 的 SSOT path 字段被嵌注污染。此类断裂的共同特征：**静态不报，运行/消费时才炸**。
- **CL-58-1 新增 tools/pathlint.py（工作区级路径引用静态检查，反硬编码全参数化）**：扫 D:/... 绝对引用与已知顶层目录（rotk-myriad/、research/、.workbuddy/、tools/、docs/、.rom-research/）相对引用；rotk-myriad 内部 docs/ shorthand 双基解析（工作区根 + rotk-myriad 子根）。误报抑制六类：URL/res:// 格式串/散文片段（须以已知扩展名结尾）/待建·TODO 行/写出目标（open(path,'w')、--out default、OUT=…、makedirs）/通配引用（判定字面前缀父目录）/历史归档（memory、_backup、_trash_、report.json 等）。
- **CL-58-2 接入 doc gate 为 D7 项**（rotk-myriad/tools/doc_consistency_check.py 外置调 pathlint.py）：结构类断裂从「运行期才炸」提前到「提交前可查」，doc gate FAIL 即阻断。
- **CL-58-3 ROM 归档与配置外置**：原版 ROM（md5 5291eb7b…）+ 复刻 ROM 归档至 `.rom-research/roms/`（gitignore 既有约定，不入库）；rom_config.json 升 v2，全部 roms[].path 改指工作区内 vault 副本，source 字段留 Desktop 原始出处备查——**桌面交付件不再作为活依赖**；md5 仍作漂移闸门。
- **CL-58-4 硬编码路径全量迁移**（两个一次性迁移脚本，.workbuddy/tools/ 下）：① research/tunshi-fc/工具链/（含 临时/ 25 脚本）与 调查档案/临时/ 190 脚本、.workbuddy/tools/ 17 探针/CL-35 系工具的 ROM 硬编码 → romcfg.resolve_rom('original')（含 sys.path 引导）；② 旧项目根 `吞食复刻/…` 死路径 → 自定位（__file__ 相对）或 research/tunshi-fc/ 有效前缀；③ D:/tmp/ 暂存 → 自定位 跑测/。迁移后抽查 smoke：romtool --help、audit_maps_final、audit_num_05_struct 实跑正常；全部改动文件 py_compile 通过。
- **CL-58-5 SSOT 治理（generation_registry.json）**：7 条 stale active 瓦片条目（beam/carpet/eave/marble/palaceWall/pillar/throne，fcTile_* 命名上位后 png 已不存在）→ superseded + history；10 条 path 嵌注（「…png（文件已被 CL-56 覆盖）」）剥出改记 history；治理后「active 条目 png 全在盘」复验通过；registry_view.py 再生 rotk-myriad/docs/素材生成登记表.md。
- **CL-58-6 文档/注释死引用修正**：README 死链（运营/开发流程.md → 07 规范）+ main=636e1c6；00 公共要求 文档宪法.md → 文档地图.md+游戏总纲.md、game/data → data、文件位置规范.md → 文档地图.md；census_gt.py（game/data 死路径 → --datadir CLI 参数化 + 自定位）**并顺带修出两个隐性坑**：数据 JSON 头 `// 注释行`（引擎 ReadCommentHandling=Skip 容忍、Python json 不容忍 → 自定义 load 剥离）、camelCase 键（分析工具按 PascalCase 口径，统一上首字母并以 spd 补 Speed 别名）；registry_view/registry_build docstring 与 conventions 的 docs/ 简写 → 全路径；误建空目录与 3 个错放 pkl（工具链/调查档案/）→ 移入 gitignore 既有跑测/约定。
- **验证**：四门禁全绿——dotnet build 0 警告 0 错误；mono --headless --import rc=0；selftest **78 PASS / 0 FAIL**；doc gate（187 键 + D7 pathlint）DOC_GATE_OK。pathlint 默认面 refs=38 broken=0；扩展面（工具链临时两批、wb tools、cl56_fc、tools、docs 全量）refs=181 broken=0。
- **经验库登记（建议 C-15/P-15）**：「工程结构变更必须同时跑路径引用静态检查」——目录迁移/扁平化不是只挪文件：脚本常量、配置 path 字段、文档死链、SSOT 嵌注四类存量同步扫；ROM 等外部交付件须尽早归档进工作区 vault，桌面路径只许出现在 provenance 注记。

"""## 2026-12-03 · v0.1.0 一键发版实跑上线：四门禁→导出→冒烟→MSI+7z 双制品→gitee Release（含 CL-55 管线加固）【P0】

- **背景**：发版链四件套（`scripts/gen_msi_wxs.py` / `build_msi.sh` / `release.sh` / `data/release.json`）dry-run 全链通过后，实跑 v0.1.0（BUMP=none，版本=project.godot 唯一事实源）。
- **CL-55（发版链健壮性缺陷，实跑三次踩坑后修复）**：暂存 exe 在 wix 构建完成窗口内被**外部因素删除**——两次实跑复现（13:41:25、14:05:06.36，均在 msi.log 落盘后约 130ms），两次受控复现未现；Defender 无检测/隔离事件、无第三方 AV，根因未定位（时序指向 wix 进程退出瞬间）。原 7z 整包块直接 `mv $STAGE/$EXE_NAME` 硬失败。**修复（commit 3e0b703）**：导出后立即把 exe+pck+data_* 固化到 `.workbuddy/release-portable-src/`（stash），整包块改为取固化源组装 PKG_DIR；异常复现时打 WARN + 写 `release-logs/anomaly.txt` 留痕（不阻断）。
- **Gitee v5 附件端点实证**：Release 附件上传= `POST /repos/{o}/{r}/releases/{id}/attach_files`（multipart 表单字段 `file` + `access_token`，非 GitHub 风格 `/assets`）；**单文件硬限 100MB**（exe 109,378,048 B 直传必返 400「文件大小已超出限制」）→ 上传 MSI（62,783,488 B）+ 7z 便携整包（52,016,277 B，189 文件含 exe+pck+data_*）双制品；`upload_asset` 内置 100MB 前置校验。
- **v0.1.0 上线态**：Release https://gitee.com/aspinacher/hermitix-game/releases/v0.1.0 （id=1400866，唯一；tag v0.1.0）；main=3e0b703（含 CL-55 stash 修复）。
- **验证**：门禁四绿（build 0/0 · import rc=0 · selftest 78P/0F · doc gate 187 键 OK）；导出 105M exe + 2.2M pck；**导出冒烟** `SMOKE_SUMMARY maps=3/generals=5/items=21/tactics=40/formations=10/monsters=9/chapters=1/recordChars=86/textKeys=187/artReport=0` → SMOKE_OK（CL-54 修复在导出侧实证）；MSI 60M 自包含（`MediaTemplate EmbedCab="yes"`，无外置 cab）；7z 整包 189 文件、exe mtime=导出时刻（stash `cp -p` 保真）；远端附件核对 MSI+7z 双制品在位。
- **未落**：暂存 exe 被删根因未定位；以 `anomaly.txt` 留痕积累证据；`.workbuddy/release-probe` 手工诊断目录待清理。

## 2026-12-03 · CL-54 修复导出构建 art 缺失误报：存在性检查改用导入感知通道（ResourceLoader.Exists）【P1】

- **背景**：CL-53 收尾后对导出包复跑 `--smoke` 冒烟，发现 `artReport=126`（导出）而编辑器侧 `artReport=0`——CL-53 只覆盖了数据读通道，art 存在性检查仍走裸盘 IO。
- **根因**：art=**导入型资源**（.png 经 Godot 导入系统）。`Io.FileExists/Io.AnyExists` 裸盘通道（FileAccess/DirAccess）在编辑器映射工程目录有效，但导出 pck 内对导入型资源恒 false——**检查通道与加载通道不一致**：`Texture()` 用的是 `ResourceLoader.Exists`（导入感知，编辑器/导出一致），而缺失报告用的却是裸盘 IO，导致导出侧把 126 个在包内的 art 全量误报缺失。
- **修复**：`scripts/Core/Assets.cs` 两处 art 存在性检查（`RegisterArtPath` + manifest `ValidateEntry` image 分支）由 `Io.FileExists/Io.AnyExists` → `ResourceLoader.Exists`，与 `Texture()` 同通道；纯数据文件（.json）不经导入系统，仍走 Io 层不变。
- **验证**：编辑器四门禁绿（build 0/0 · import rc=0 · selftest 78P/0F · doc gate 187 OK）+ 编辑器 smoke `artReport=0`（语义不变）；导出侧复核随发版 dry-run 实跑（预期 artReport=0）。
- **工程坑（新，登记经验库 C-14/P-14）**：「检查通道 vs 加载通道」必须同类——数据文件用裸盘 IO 层，导入型资源（png/ttf）必须用导入感知通道；两通道混用会在编辑器/导出间产生**方向相反的假信号**（编辑器 0 缺失、导出全缺失，或反之）。
- **未落**：若后续新增 audio/animation 等导入型资源引用检查，同样走 ResourceLoader.Exists。

