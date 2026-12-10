# -*- coding: utf-8 -*-
"""程序化绘制 NES 风格像素武将（16x32），基于游戏原 10 色调色板。
注意：这是"风格化重绘"占位精灵，非 ROM 原始精灵。
ROM 原始精灵需运行时 dump CHR-RAM（本轮环境无 NES 模拟器，留待后续）。
三名武将用不同袍色区分：刘备=绿、关羽=深绿+长髯、张飞=黑。
"""
import os
from PIL import Image
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT = os.path.join(ROOT, "game", "assets")
os.makedirs(OUT, exist_ok=True)

P = {
    'blue':(64,96,248), 'lblue':(96,160,255), 'gray':(127,127,127),
    'green':(152,232,0), 'black':(0,0,0), 'dgreen':(80,160,0),
    'white':(255,255,255), 'skin':(255,216,160), 'brown':(192,112,0), 'orange':(255,160,0),
}

def draw(robe, has_beard=False):
    im = Image.new("RGB", (16,32), (0,0,0))
    px = im.load()
    def rect(x0,y0,x1,y1,c):
        for y in range(y0,y1):
            for x in range(x0,x1):
                if 0<=x<16 and 0<=y<32: px[x,y]=P[c]
    # 头盔
    rect(4,0,12,3,'brown'); rect(5,1,11,2,'orange')
    # 脸
    rect(5,3,11,10,'skin')
    # 眼睛
    px[6,6]=P['black']; px[9,6]=P['black']
    # 胡须（关羽/张飞）
    if has_beard:
        rect(5,9,11,13,'black')
    # 颈
    rect(7,10,9,12,'skin')
    # 身体铠甲
    rect(4,12,12,24,robe)
    # 铠甲纹（深色竖条）
    rect(7,13,9,23,'dgreen' if robe=='green' else 'black')
    # 腰带
    rect(4,20,12,22,'brown')
    # 手臂
    rect(2,13,4,20,'skin'); rect(12,13,14,20,'skin')
    # 腿
    rect(5,24,8,31,'blue'); rect(9,24,12,31,'blue')
    # 靴
    rect(5,29,8,32,'black'); rect(9,29,12,32,'black')
    return im

sprites = {
    'player_liubei.png': draw('green'),
    'player_guanyu.png': draw('dgreen', has_beard=True),
    'player_zhangfei.png': draw('black', has_beard=True),
}
for fn, im in sprites.items():
    im.save(os.path.join(OUT, fn))
    # 4x 放大预览
    im.resize((64,128), Image.NEAREST).save(os.path.join(OUT, fn.replace('.png','_4x.png')))
    print(fn, im.size)
print("done")
