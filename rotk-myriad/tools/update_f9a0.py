# -*- coding: utf-8 -*-
# 向阶段总结更新 $F9A0 攻关发现（幂等追加到 REA 段）。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "$F9A0 反汇编初步" in doc:
    print("already registered")
    raise SystemExit
add = """

- **$F9A0 反汇编初步**（110 指令，自制 6502 反汇编器）：发现 $FAEE 组页表（88/95/A2/AF ×4）、$FAFE 小表（前 28B=7 瓦片×4 象限 NT 字节，之后为代码）、$0360 NT 行缓冲、JSR $D92B(网格)/$DA70/($04),Y 块读——例程比预期复杂（多表+银行切换），完整映射需从 $D92B 同步点重梳；nt_map_tables.json 已存（FAEE/FAFE/FACA 区）
"""
doc = doc.replace("## 三、关键文件", add + "\n## 三、关键文件", 1)
open(P, 'w', encoding='utf-8').write(doc)
print("updated")