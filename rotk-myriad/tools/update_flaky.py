# -*- coding: utf-8 -*-
# 阶段总结追加：FCEUX Lua 间歇性结论 + 可靠路径（幂等）。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "间歇性" in doc:
    print("already registered")
    raise SystemExit
add = """
- **FCEUX Lua 加载间歇性**（A/B 对照实测）：同参数时好时坏——14:12 成功（lua_test_ok 落盘）、14:37 重写成功、14:40 起连续 4 次失败（等号/空格/绝对/相对全灭）。疑似 ROM 加载与脚本加载竞态。可靠替代：FCEUX GUI 菜单挂载 Lua（wincu 驱动，下轮执行）；Mesen 2.1.1 Windows 版单文件无独立 Core DLL（DOTNET_BUNDLE_EXTRACT 亦无效，Mesen 启动即退 code 0）——C# 采集器待 DLL 获取后可用
"""
doc = doc.replace("## 四、陷阱记录（新增）", "## 四、陷阱记录（新增）\n" + add, 1)
open(P, 'w', encoding='utf-8').write(doc)
print("updated")