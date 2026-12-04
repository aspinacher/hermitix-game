# -*- coding: utf-8 -*-
# 全 PRG 汉字游程扫描 (font-map 反查) —— 找章节名/关卡名/剧情文本
import csv, io
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read()
prg=raw[0x10:]
fm=list(csv.DictReader(io.open(ROOT+'数据表/数值/font-map.csv',encoding='utf-8-sig')))
HZ={int(r['tile号dec']):r['推测汉字'] for r in fm}
CONF={int(r['tile号dec']):r['汉字证据'] for r in fm}
CTRL=set(range(0xB0,0xBB))
DISC=set('章關吴魏蜀劉備曹孫趙葛呂布軍城戰江東西南北中原')
HZSET=set(HZ.keys())

def runs(minlen, ban):
    out=[]
    i=0; n=len(prg)
    while i<n:
        b=prg[i]
        if b in HZSET and (not ban or b not in CTRL):
            j=i
            while j<n and prg[j] in HZSET and (not ban or prg[j] not in CTRL):
                j+=1
            L=j-i
            if L>=minlen:
                s=''.join(HZ[prg[k]] for k in range(i,j))
                out.append((i,L,s))
            i=j
        else:
            i+=1
    return out

all_r=runs(10, False)
print('runs>=10 (no ban):', len(all_r))
# 只保留含判别字的
dis=[(o,l,s) for (o,l,s) in all_r if len(set(s)&DISC)>=2]
print('containing>=2 discriminative chars:', len(dis))
dis.sort(key=lambda x:-x[1])
for o,l,s in dis[:120]:
    bank=(o)//0x4000; boff=o%0x4000
    print('f%06X b%02d+%04X L%3d  %s'%(o,bank,boff,l,s))
