# -*- coding: utf-8 -*-
# 向阶段总结插入验收修复登记段（幂等）。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "pixel-verify 验收 4 bug" in doc or "验收 4 bug 修复" in doc:
    print("already registered")
    raise SystemExit
sec = """## 二·丁、实机验收与 4 bug 修复（2026-12-11 pixel-verify 子智能体验收）

- 验收通过项：标题屏逐像素 **0/61440 不一致**（PrintWindow 客户区 + 实测渲染模型）；标题→第一章流程可跑通；F5 存档写入成功
- 发现并修复 4 bug（commit 63ca83c）：
  1.【高·阻塞】对话框画在世界坐标系，被相机甩出视口外 3000px（剧情全程不可见）→ 改 CanvasLayer 屏幕空间（Layer=10）
  2.【高】1440x900 屏钳制窗口 → 项目 stretch canvas_items 叠非整数缩放（2.753x）→ stretch=disabled，PixelPerfectRoot 自管整数缩放（当前实机 3x）
  3.【中】SaveData 用 public 字段 + System.Text.Json 只序列化属性 → 存档恒空、F9 读档置 (0,0) → 属性化
  4.【低】调试 HUD 常驻 → 默认隐藏 F1 切换（1:1 默认画面无 HUD）
- 遗留：对话框资产级对比（资产迁移路径后复跑 verify_box_asset.py）；实机几何对比（依赖 bug1 修复后）——下轮复验
- 方法论：实机截图客户区 1024x881（本机屏钳制）+ 实测渲染模型逐像素对比；早期 8.93% 不一致系采样模型错误（行列亮像素轮廓拟合定位）

"""
doc = doc.replace("## 三、关键文件", sec + "## 三、关键文件", 1)
open(P, 'w', encoding='utf-8').write(doc)
print("inserted")