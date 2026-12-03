# B9 收口：0x36 格 → bank0x38 运行时视图缺口确认（哪些 (0x38,block) 行在 CSV 缺失）
import csv
base = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

rom = open(romcfg.resolve_rom('original'),'rb').read()
cells36 = [(int(r['col_0D']),int(r['row_0F']),int(r['block_index']))
           for r in csv.DictReader(open(base+'world-grid.csv',encoding='utf-8'))
           if int(r['tile_bank_8kb'])==0x36]
blk = {(int(r['tile_bank_8kb']),int(r['block_index']))
       for r in csv.DictReader(open(base+'blocks-128B.csv',encoding='utf-8'))}
have38 = {b for (t,b) in blk if t==0x38}
need = sorted({b for _,_,b in cells36})
gap = [b for b in need if b not in have38]
print("0x36 格数:", len(cells36), "唯一 block:", len(need))
print("CSV 已有 0x38 行 block 数:", len(have38), sorted(have38)[:30])
print("0x36 格引用但 CSV 无 0x38 行的 block:", gap)
print("override 表 25/25 非零:", all(rom[0x65330+b]!=0 for b in need))
# 逐块比对：0x36 视图 vs 0x38 视图 是否不同
diff=0; same=0
for b in need:
    d36 = rom[0x36*0x2000+b*64+0x10: +128]
    d38 = rom[0x38*0x2000+b*64+0x10: +128]
    if d36==d38: same+=1
    else: diff+=1
print("0x36/0x38 视图: 相同", same, "不同", diff)
# 0x38 视图全零块数
z = [b for b in need if rom[0x38*0x2000+b*64+0x10:+128].strip(b'\x00')==b'']
print("0x38 视图全零块:", z)
