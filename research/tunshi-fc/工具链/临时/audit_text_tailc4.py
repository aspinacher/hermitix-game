# C4 收口：470 vs 467 切分口径核查 —— 尾部区间假设验证
# 文档口径：指针覆盖段（至 $BD15 = 文件 0x6FD25）切 467 条
# lead 口径：整段记录流（0x6E0F0-0x6FD5F）切 470 非空段
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

raw = open(romcfg.resolve_rom('original'),"rb").read()
region_full = raw[0x6E0F0:0x6FD60]
segs_full = [s for s in region_full.split(b"\xff") if s.strip(b"\x00")]
region_ptr = raw[0x6E0F0:0x6FD25]          # 文档口径：至最后指针 $BD15
segs_ptr = [s for s in region_ptr.split(b"\xff") if s.strip(b"\x00")]
print("整段(0x6E0F0-0x6FD5F) 非空段:", len(segs_full))
print("指针覆盖段(0x6E0F0-0x6FD25) 非空段:", len(segs_ptr))
tail = raw[0x6FD25:0x6FD60]
tail_segs = [s for s in tail.split(b"\xff") if s.strip(b"\x00")]
print("尾部 0x6FD25-0x6FD5F 非空段:", len(tail_segs), [len(s) for s in tail_segs])
print("尾部字节:", " ".join("%02X" % b for b in tail))
# 末指针 $BD15 之后的段首集合核对
print("整段末3段长:", [len(s) for s in segs_full[-3:]])
