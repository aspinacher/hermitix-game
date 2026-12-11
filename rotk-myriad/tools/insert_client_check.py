# -*- coding: utf-8 -*-
# 向阶段总结插入客户端三要求自查段（幂等）。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "客户端三要求自查" in doc:
    print("already registered")
    raise SystemExit
sec = """## 二·丙、客户端三要求自查（2026-12-11 用户指令转达：双窗口/布局/控件比例）

- 双窗口：启动实测单进程=单窗口（rotk-myriad DEBUG）；此前观察到双窗为两个测试实例并存（主控+验收子智能体各自启动），非应用缺陷。可选加固（backlog）：单实例锁防存档并发写
- 布局：全画布像素游戏（无工具栏/按钮区），内容区=100%；响应式=PixelPerfectRoot 整数倍缩放随窗口自适应（最小有效 1x=256x240）
- 控件比例：无屏上按钮；菜单框 74x66/256x240 约 8% 画布面积，远低于红线；HUD 为左上文本标签
- 参照：模型助手调研库 界面交互-客户端布局.md（新 UI 设计前先读）

"""
doc = doc.replace("## 二、待精修（下一步）", sec + "## 二、待精修（下一步）", 1)
open(P, 'w', encoding='utf-8').write(doc)
print("inserted")