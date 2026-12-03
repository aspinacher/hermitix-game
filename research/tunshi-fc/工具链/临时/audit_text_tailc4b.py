# C4 收口（二）：467 的原始口径复算 —— 复核 pg36_37_records.py 的 rec_ranges 计数规则
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

raw = open(romcfg.resolve_rom('original'),"rb").read()
cov = raw[0x6E0F0:0x6FD25]      # 原脚本口径 stream（STREAM_CPU_HI=0x9D15）
full = raw[0x6E0F0:0x6FD60]     # lead 口径整段
def parts(buf):
    ps = buf.split(b"\xff")
    ps.append  # noqa
    return ps
def stats(name, buf):
    ps = buf.split(b"\xff")
    nonempty = [p for p in ps if p.strip(b"\x00")]
    zerofill = [p for p in ps if not p.strip(b"\x00")]
    print(f"{name}: raw parts={len(ps)} (#FF={buf.count(0xFF)}), 非空={len(nonempty)}, 纯零填充={len(zerofill)}")
stats("指针覆盖段 0x6E0F0-0x6FD25（原脚本 stream）", cov)
stats("整段 0x6E0F0-0x6FD5F（lead 口径）", full)
# 24B 段计数口径：两种范围分别数
for name, buf in (("覆盖段", cov), ("整段", full)):
    c = sum(1 for p in buf.split(b"\xff") if len(p.strip(b"\x00")) == 24)
    print(f"{name}: 24B 非空段 = {c}")
# 尾部 5 段的身份
tail = raw[0x6FD25:0x6FD60]
print("尾部分段:", [(len(p), p.hex()) for p in tail.split(b"\xff")])
