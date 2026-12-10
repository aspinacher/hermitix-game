# -*- coding: utf-8 -*-
"""通过 GitHub API asset 端点下载 FCEUX（走 objects.githubusercontent.com，绕过 github.com TLS 中断）"""
import os, sys, urllib.request, json

ASSET_ID = "774732549"  # fceux-2.8.0-win64.zip
OUT = os.path.join(os.path.dirname(__file__), "fceux-win64.zip")

def get_redirect(url):
    req = urllib.request.Request(url, headers={
        "Accept": "application/octet-stream",
        "User-Agent": "rotk-myriad-downloader",
    })
    # 手动跟随重定向，避免 ssl 默认上下文问题
    import ssl
    ctx = ssl.create_default_context()
    resp = urllib.request.urlopen(req, context=ctx, timeout=180)
    return resp

url = f"https://api.github.com/repos/TASEmulators/fceux/releases/assets/{ASSET_ID}"
print("fetching asset...", flush=True)
resp = get_redirect(url)
data = resp.read()
with open(OUT, "wb") as f:
    f.write(data)
print(f"OK {len(data)} bytes -> {OUT}")
