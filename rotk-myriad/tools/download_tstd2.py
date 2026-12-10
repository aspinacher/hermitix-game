# -*- coding: utf-8 -*-
"""下载 qiaohhgz/tstd2 地图工具的现成数据（map.png + data.js）作为 ground truth
用途：地图拼接参照 / 地图索引与坐标核对
"""
import os, urllib.request, base64, json

REF = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "reference", "tstd2"))
os.makedirs(REF, exist_ok=True)
REPO = "qiaohhgz/tstd2"

FILES = {
    "map.png":      "513455a2753d1a27269646d4d880aaeac5449001",
    "data.js":      "b0ffdcd840b612747a4ed8314cbf4b9a3aadb206",
    "lib.js":       "614acafdf43911c853e5e099c43e138c2afcaa5c",
    "CHANGELOG.md": "90a0a3bf5218b97f578b67c16a6198bfa737c635",
}

def fetch(sha):
    url = f"https://api.github.com/repos/{REPO}/git/blobs/{sha}"
    req = urllib.request.Request(url, headers={"User-Agent": "rotk-extract"})
    with urllib.request.urlopen(req, timeout=30) as r:
        j = json.loads(r.read().decode("utf-8"))
    return base64.b64decode(j["content"])

for name, sha in FILES.items():
    try:
        raw = fetch(sha)
        open(os.path.join(REF, name), "wb").write(raw)
        print(f"OK {name}: {len(raw)} bytes")
    except Exception as e:
        print(f"FAIL {name}: {e}")
