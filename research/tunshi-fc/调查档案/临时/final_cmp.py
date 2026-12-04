# -*- coding: utf-8 -*-
from PIL import Image, ImageDraw, ImageFont
import os, numpy as np, sys

D='D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时'
F='C:/Windows/Fonts/msjh.ttc'

def glyph_from_atlas(gid):
    f='AT_%03d_%03d.png'%((gid//12)*12,(gid//12)*12+11)
    base=int(f[3:6]); r=(gid-base)//6; c=(gid-base)%6
    im=Image.open(os.path.join(D,f)).convert('L')
    w,h=im.size; px=im.load(); cw=w/6.0; rh=h/2.0
    x0,x1=int(c*cw),int((c+1)*cw); y0,y1=int(r*rh),int((r+1)*rh)
    minx,miny,maxx,maxy=9999,9999,-1,-1
    for yy in range(y0,y1):
        for xx in range(x0,x1):
            if px[xx,yy]<100:
                if yy<y0+24 and xx<x0+58: continue
                minx=min(minx,xx);maxx=max(maxx,xx);miny=min(miny,yy);maxy=max(maxy,yy)
    cell=im.crop((minx,miny,maxx+1,maxy+1)).resize((16,16),Image.LANCZOS)
    return (np.array(cell)<128).astype(np.uint8)

def render_bin(ch, size=16):
    f=ImageFont.truetype(F,size)
    img=Image.new('L',(size*3,size*3),255)
    ImageDraw.Draw(img).text((size,size),ch,font=f,fill=0)
    a=np.array(img); ys,xs=np.where(a<128)
    if len(ys)==0: return np.zeros((16,16),dtype=np.uint8)
    crop=Image.fromarray(a[ys.min():ys.max()+1, xs.min():xs.max()+1]).resize((16,16),Image.LANCZOS)
    return (np.array(crop)<128).astype(np.uint8)

CAND={
72:'騅 騆 驚 驀 駱',
73:'絹 繯 纓 結 語',
74:'要 粟 賈 覈 畫 書',
75:'繼 續 繭 幾 劇',
76:'睡 瞑 監 覽 簿',
77:'繽 繁 纂 繙 績',
78:'霸 霧 電 靈 震',
79:'鳳 飄 颯 厭 咒',
80:'詗 詷 詔 詞 謂',
81:'陳 降 陪 際 陣',
82:'形 彬 彩 彪 珍',
83:'綿 緡 締 緒 練',
84:'賢 買 責 覽 瞽',
85:'聊 聰 耽 聃 職',
86:'顏 覽 懿 整 憨',
87:'醜 配 酣 醒 醉',
88:'巨 呂 區 臣 匠',
89:'進 過 遇 遠 逃 追',
90:'朝 乾 翰 韓 卓',
91:'黍 黎 艱 董 糧',
92:'醒 酸 醋 硝 酌',
93:'塵 麒 麟 麝 麋',
94:'章 竟 競 音 童',
95:'事 妻 童 睪 真',
96:'鄭 冀 臨 覽 覽',
97:'朋 育 青 胃 胄',
98:'拒 推 摧 握 拮',
99:'動 重 章 冀 看',
100:'維 織 緯 縷 纜',
101:'畫 書 晝 肅 庸',
102:'讀 譙 贖 買 師',
103:'留 卵 貿 卿 卵',
104:'元 亢 冗 无 京',
105:'農 貴 冑 衛 賀',
106:'驛 驕 騅 騙 睪',
107:'聞 間 問 開 閔',
108:'龍 蘭 藍 龐 童',
109:'黃 艱 燕 蕪 廣',
110:'時 晴 暗 暇 暢',
111:'際 隋 隆 障 陣',
112:'餓 盡 覽 監 盪',
113:'敘 敝 敬 教 敦',
114:'贏 嬴 羸 蠃 裹',
115:'善 士 喜 嘉 壴',
116:'甘 書 甚 某 邯',
117:'累 業 煽 數 虛',
118:'歌 東 束 敕 柬',
119:'冀 鄴 章 青 唐',
120:'荀 營 蒙 黃 萇',
121:'來 辛 未 束 宋',
122:'伍 矩 甘 俘 兵',
123:'干 于 十 士 米',
124:'動 塵 重 相 則',
125:'騅 前 背 石 百',
126:'菜 壁 直 望 霍 金',
127:'貶 偃 麻 股 將',
128:'范 杭 定 布 佗',
129:'命 備 黑 病 愈',
130:'謀 浮 性 泰 息',
131:'宣 看 青 農 蓄',
132:'章 秦 羅 青 泰',
133:'飢 靳 討 藍 繩',
134:'稟 矩 輔 弩 麴',
135:'霍 雪 寄 豐 霜',
136:'棗 芮 棘 毗 婁',
137:'霜 朋 翻 開 爽',
138:'直 閻 雪 雷 相',
139:'霍 童 星 里 勇',
140:'股 牁 獄 雁 庶',
141:'龐 難 韓 敗 龍',
142:'罵 嘉 蘇 戰 堅',
143:'菜 泰 高 知 前',
}

lo,hi=int(sys.argv[1]),int(sys.argv[2])
for gid in range(lo,hi+1):
    g=glyph_from_atlas(gid)
    cands=CAND.get(gid,'').split()
    rends=[]
    for ch in cands[:5]:
        try: rends.append((ch,render_bin(ch)))
        except Exception: pass
    print(f'### {gid}: glyph | '+' | '.join(f'{ch}' for ch,_ in rends))
    for r in range(16):
        print(''.join('#' if v else '.' for v in g[r])+' | '+' | '.join(''.join('#' if v else '.' for v in bb[r]) for _,bb in rends))
    print()
