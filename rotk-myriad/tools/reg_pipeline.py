# -*- coding: utf-8 -*-
# 阶段总结插入本轮突破（幂等）。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "FCEUX 采集管线全通" in doc:
    print("already registered")
    raise SystemExit
sec = """## 二·庚、FCEUX 采集管线全通 + NT 值域确认（2026-12-11 16:40）

- **FCEUX Lua 管线三根因全部定位并解决**：①GUI Start 脚本跑主 Lua state，emu.frameadvance 跨 C 边界 yield 报错（不能驱动帧）；②CLI --loadlua 看似时好时坏的真因=FCEUX 单实例转发（有旧实例在跑时新实例的命令被转手）；③**真正的脚本不加载杀手=Resolve-Path 缺少 .Path**（PathInfo 对象进 Start-Process ArgumentList 不被正确字符串化）。正解：杀净实例 + `$lua=(Resolve-Path x).Path` + `--loadlua` + 绝对 ROM 路径
- **运行态真值已捕获**（capture_v7.lua 复刻旧 Mesen 验证链：A 6帧/55帧周期 + 南行 interleave）：12 场景 NT(8KB)+CHR-RAM(8KB)+调色板+帧号，覆盖 启动→名字输入→宫殿行走→关羽对话（probe/NT/CHR/pal 全落盘 overworld_dump/）
- **NT 值域确认**：屏幕 NT tile 值（宫殿 0x80/0x90/A8/B8/CC/CD/E4/E5/CB/87/8C-8F/98-9F/A0-A3/B0-B8/C0-C5/D0-D5/CE/CF/DB/DF/DC/F4/F5 + 字库 0x22-0x65）与世界网格页块索引**同值域**——此前 NO-MATCH 是 tstd2 投影不同，非解码错误；网格页提取的值域是对的
- 待办：v7 脚本加长南行（旧链需 11260+ 帧才出宫+市区）直至大地图帧 → 其 CHR-RAM 即世界地图 CHR 源运行态真值（解 W0-CHR 硬阻塞）→ PRG 溯源得静态源 → $F9A0 散列写链闭合
"""
doc = doc.replace("## 三、关键文件", sec + "\n## 三、关键文件", 1)
open(P, 'w', encoding='utf-8').write(doc)
print("inserted")