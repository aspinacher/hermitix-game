#!/usr/bin/env python3
"""Reconstruct oam.bin for a world_probe capture from the OAM hex in its meta file.

world_probe.py stores the full 256-byte OAM as hex on the second line of
<tag>_meta.txt but never writes oam.bin, so tools/rom_extract/sprite_extract.py
(which expects <capture>/oam.bin) could not be used on those captures.

Usage: python oam_from_meta.py <capture_dir> [<tag> ...]
"""
import sys
from pathlib import Path


def main():
    root = Path(sys.argv[1])
    tags = sys.argv[2:]
    if not tags:
        tags = sorted(p.name.replace("_meta.txt", "") for p in root.glob("*_meta.txt"))
    made = 0
    for tag in tags:
        meta = root / (tag + "_meta.txt")
        if not meta.exists():
            print("[oam] 缺 meta:", tag)
            continue
        hexline = ""
        for line in meta.read_text(encoding="utf-8", errors="replace").splitlines():
            if line.startswith("oam="):
                hexline = line[4:].strip()
                break
        if not hexline:
            print("[oam] 无 OAM 字段:", tag)
            continue
        data = bytes.fromhex(hexline)
        if len(data) != 256:
            print("[oam] OAM 长度异常 %d:" % len(data), tag)
            continue
        out = root / (tag + "_oam.bin")
        out.write_bytes(data)
        made += 1
        print("[oam] %s -> %s (%d B)" % (tag, out.name, len(data)))
    print("[oam] 共写出 %d 个" % made)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
