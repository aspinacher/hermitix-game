# -*- coding: utf-8 -*-
# 阶段总结陷阱记录追加两条（幂等）：FCEUX Lua 调用 + 捕获管线。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "FCEUX Lua 调用" in doc:
    print("already registered")
    raise SystemExit
add = """
- **FCEUX Lua 调用**：--loadlua=<绝对路径> 等号形式可用（实测写入验证）；相对路径/空格分隔形式静默不执行（无报错无产物）——采样脚本要绝对路径
- **采集管线重启**：FCEUX Lua 通道修复（--loadlua= 绝对路径）；Mesen 2.1.1 Windows 版为单文件包无独立 MesenCore.dll（C# 采集器缺库暂不可用）；旧 nesemu.py 备有 6502 反汇编表可复用
"""
doc = doc.replace("## 四、陷阱记录（新增）", "## 四、陷阱记录（新增）\n" + add, 1)
open(P, 'w', encoding='utf-8').write(doc)
print("updated")