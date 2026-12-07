# 变更日志档案 · CL-046至CL-074-part2（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-05 · CL-42-B1 角色素材 ROM 直搬（6 角色）+ CL-42-D 建筑瓦片异色整改（用户报障「角色大小颜色形象都不对」「建筑异色模糊对齐」根因批）【P0】

- **背景**：① 用户试玩反馈「游戏角色的大小、颜色、形象等等都不对」；② 用户指令「安装了comfyui的插件可以通过插件来生成游戏素材」「可以从原作中提取游戏素材」+ 提供 ROM（.tmp/吞食天地2 诸葛孔明传复刻版.nes，md5 246c7d74…=vault replica 副本）；③ 用户反馈「建筑存在异色模糊对齐问题」。

- **CL-42-B1 角色素材 FC 原作 CHR/PAL 直搬**（替代 CL-60 AI 生成）：
  - 新工具链：.workbuddy/tools/{extract_chars.py, decode_oam.py（标准 NES OAM 序 y,tile,attr,x）, render_bg.py（BG 层从 CHR+PAL+NT+ATTR 渲染）, world_probe.py（宫殿→徐州城→世界图→桥头 驱动捕获）}；
  - 宫殿首帧（replica_clean/clean00，scroll=240,224，8×8 精灵模式）OAM 解码定位 5 角色：刘备 1C-1F pal0 / 献帝 5C-5F H-flip pal0 / 绿袍侧侍（曹操推定）74-77 pal2 / 侧侍A（朱灵）9C-9F pal0 / 侧侍B（露昭）B4-B7 pal1；关羽取门事件随行位（after_event OAM 2C-2F pal1，at_door→after_event 瓦片由 CC-CF 变 2C-2F 判定）；
  - 落盘=16×16 sprite NEAREST 放大满幅 140×140 RGBA（透明底、脚底对齐=踩格底），替换 assets/characters/{liuBei,xianDi,caoCao,zhuLing,luZhao,guanYu}.png；
  - 张飞（桥头）/董卓/吕布未落：张飞需世界图桥头场景捕获（world_probe 已到桥头但未触发入队事件）、董卓吕布为序章插图人物不上地图——遗留队列。

- **CL-42-D 建筑瓦片异色整改**（根因=瓦片资产调色板漂移）：
  - 定量：palace_throne 截图异色 #086800 占 8.6%（应为 FC 的 #007628）；逐块 diff 68 块 FC 瓦片，66 块与 clean00 重渲染不一致——g1 色组整组漂移（#086800/#38cc6c vs #007628/#38c850）+ 其余 ±1-2 通道漂移（#d48920 vs #d48820 等）；
  - 修复：从三场景捕获（clean00/城市/世界，BG 调色板经比对完全一致）按各自 (瓦片,色组) 重渲染 **144 组全覆盖**，158 块瓦片全部落入 FC 调色板集；palace_throne #086800 1345px→**0px**，#007628 覆盖 95672px；
  - 13 处 AI 瓦片映射替换（tiles.json）：御座纹样 A/E/I/L/M/N/O/Q→fcTile_8C-9F_g0（实证 §4.1 御座座身 87+8C-8F/9C-9F 纹样）、条纹毯 J→CB_g0、台阶 S→91_g3、城市/世界 '#'→80_g0（宫墙）、'.'→CD_g0（大地）、'='→CB_g0（土路）；余 7 块 AI 瓦片（tree/mountain/bridge/water/door/house/gate）无同场景 ROM 对应（水域/山系/森林在独立 CHR bank），保留 AI 版并列遗留队列。

- **门禁**：build 0/0 · import rc=0 · selftest 80P/0F · doc gate 187 键 OK（顺修 rom_config.json Desktop 断路径→用户新交付点 .tmp/）· shotgate --ref 重建 14 视点 + --check 14/14 PASS 0.0000%。

- **未落/下一步**：① figureCells FC 比例修正（FC 角色=2×2 格=16×16px，现 1.25 格只有半幅；资产改满幅后需同步 rules.json 2.0 + ref 重建）；② 张飞/董卓/吕布 ROM 提取（桥头入队事件捕获/序章插图 BG）；③ 序章插图 ROM 提取（story4 插图帧）+ 文字位置 FC 实证复核；④ tree/mountain/bridge/water/door/house/gate 的 RAM bank 场景捕获提取。



