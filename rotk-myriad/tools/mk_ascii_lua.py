# -*- coding: utf-8 -*-
# 生成 ASCII+LF 版最小脚本（排除中文注释/CRLF 嫌疑）
import os
src = open("D:/WorkSpace/hermitix-game/rotk-myriad/tools/capture_min.lua", encoding="utf-8").read()
#  deleting the non-ASCII comment line
lines = [l for l in src.replace("\r\n", "\n").split("\n") if all(ord(c) < 128 for c in l)]
out = "\n".join(lines) + "\n"
open("D:/WorkSpace/hermitix-game/rotk-myriad/tools/capture_min2.lua", "w", encoding="ascii", newline="\n").write(out)
print("ascii+lf written, lines:", len(lines))