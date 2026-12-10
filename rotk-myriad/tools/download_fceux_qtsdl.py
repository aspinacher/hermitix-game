# -*- coding: utf-8 -*-
"""下载 FCEUX Qt/SDL 版（含 ppu 库，可读 CHR-RAM）"""
import os, urllib.request, ssl

ASSET_ID = "774725008"  # fceux-2.8.0-win64-QtSDL.zip (112MB)
OUT = os.path.join(os.path.dirname(__file__), "fceux-qtsdl.zip")

ctx = ssl.create_default_context()
req = urllib.request.Request(
    f"https://api.github.com/repos/TASEmulators/fceux/releases/assets/{ASSET_ID}",
    headers={"Accept": "application/octet-stream", "User-Agent": "rotk-downloader"})
print("downloading QtSDL (112MB, may take a while)...", flush=True)
with urllib.request.urlopen(req, context=ctx, timeout=600) as resp, open(OUT, "wb") as f:
    total = 0
    while True:
        chunk = resp.read(1 << 20)
        if not chunk:
            break
        f.write(chunk)
        total += len(chunk)
        print(f"\r{total//1048576} MB ...", end="", flush=True)
print(f"\nOK {total} bytes -> {OUT}")
