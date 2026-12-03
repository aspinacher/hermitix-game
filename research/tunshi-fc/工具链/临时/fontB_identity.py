# -*- coding: utf-8 -*-
"""生成 数据表/角色/fontB-identity.csv —— 字库B(页66) 跨库精确匹配 + 位图判读"""
import csv, os, collections

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/fontB-identity.csv'
data = open(ROM, 'rb').read()

FB_BASE = 0x84210      # 字库B 记录块起点（页66 + 0x210）
MA_BASE = 0x1D811      # 主字库A 记录块真实起点（CSV 里的 0x1D810 是锚点偏移，实际记录 = +1）
PAGES = list(range(65, 76))          # 语料库(c) pages 65-75
EXT_PAGES = [76, 77]                 # 额外发现的相关页
TITLE = {0x3FA10:'請(标题)', 0x3FA30:'輸(标题)', 0x3FAF0:'入(标题)', 0x3FB10:'你(标题)',
         0x3FB30:'的(标题)', 0x3FB50:'記(标题)', 0x3FB70:'录(标题)', 0x3FB90:'碼(标题)',
         0x83370:'标题副本/请', 0x96650:'标题副本/输', 0x84390:'标题副本/入',
         0x88510:'标题副本/你', 0x82930:'标题副本/的', 0x84350:'标题副本/记', 0x84730:'标题副本/录'}

# ---------- 我的位图判读（页66, TL+BL+TR+BR → 显示 TL|TR / BL|BR） ----------
VIS = """无 货 可 事 吩 咐 调 查 那 登 記 加 入 更 离 开
就 容 纳 以 知 道 队 列 我 已 接 近 遭 偷 袭 象
提 高 档 尚 需 目 前 情 况 录 明 白 辛 见 建 役
所 之 附 河 计 策 谋 略 很 遗 憾 丢 始 决 定 文
字 速 度 刑 除 制 吧 保 管 物 非 常 抱 歉 训 练
场 费 呀 嘿 機 会 必 学 设 置 散 布 阵 正 功 足
未 特 殊 摆 脱 治 极 生 乱 东 汉 末 年 持 二 百
久 太 盛 世 终 于 纷 大 贤 良 角 率 领 黄 巾 各
地 时 间 灵 徐 炭 怨 声 载 王 朝 值 涌 三 英 雄
立 志 兴 室 他 们 山 靖 后 裔 玄 德 双 美 髯 公""".split()
assert len(VIS) == 160, len(VIS)
VIS[0x50] = '场'   # 0x50 复核：土+昜 → 场（非"回"）

# ---------- 页77 / 页76 的判读（用于跨库匹配推断链） ----------
P77 = {0x00:'炼',0x01:'火',0x02:'计',0x03:'业',0x04:'炎',0x05:'热',0x06:'大',0x07:'神',
       0x08:'水',0x09:'途',0x0A:'星',0x0B:'雷',0x0C:'洪',0x0D:'龙',0x0E:'落',0x0F:'木',
       0x10:'流',0x11:'石',0x12:'投',0x13:'激',0x14:'赤',0x15:'心',0x16:'铜',0x17:'仙',
       0x18:'银',0x19:'完',0x1A:'复',0x1B:'金',0x1C:'散',0x1D:'开',0x1E:'阵',0x1F:'雀',
       0x20:'翼',0x21:'白',0x22:'马',0x23:'冲',0x24:'方',0x25:'鱼',0x26:'鳞',0x27:'锋',
       0x28:'箭',0x29:'一',0x2A:'字',0x2B:'背',0x2C:'静',0x2D:'寂',0x2E:'八',0x2F:'卦',
       0x30:'减',0x31:'策',0x32:'免',0x33:'击',0x34:'解',0x35:'暗',0x36:'杀',0x37:'疑',
       0x38:'离',0x39:'间',0x3A:'叛',0x3B:'缚',0x3C:'排',0x3D:'嘲',0x3E:'骂',0x3F:'伪',
       0x40:'退',0x41:'血',0x42:'路',0x43:'乱',0x44:'智',0x45:'返',0x46:'陷',0x47:'井',
       0x48:'毒',0x49:'烟',0x4A:'遁',0x4B:'缩',0x4C:'地',0x4D:'招',0x4E:'魂',0x4F:'返',
       0x50:'回',0x51:'继',0x52:'续',0x53:'終',0x54:'止'}
P76 = {0x04:'于',0x09:'见',0x9A:'汉',0x9D:'定',0xA5:'建'}

# ---------- 语料库 ----------
index = collections.defaultdict(list)   # 32B -> [(offset, source, label)]
def add(off, src, lab):
    b = data[off:off+32]
    if len(b) == 32:
        index[b].append((off, src, lab))

for i in range(256):
    add(MA_BASE + i*32, 'A', 'mainA_id_0x%02X' % i)          # (a) 主字库A
for i in range(160):
    add(FB_BASE + i*32, 'B', 'fontB_id_0x%02X' % i)          # (b) 字库B自身（排除同址）
for P in PAGES:                                             # (c) pages 65-75 全 0x20 步长
    o = P*0x2000 + 0x10
    end = P*0x2000 + 0x2000
    while o + 32 <= end:
        add(o, 'C', 'page%d_block_0x%05X' % (P, o))
        o += 0x20
for off, lab in TITLE.items():                              # (d) 已知标题/对话记录
    add(off, 'D', lab)
for P in EXT_PAGES:                                         # 额外：页76/77
    o = P*0x2000 + 0x10
    end = P*0x2000 + 0x2000
    while o + 32 <= end:
        add(o, 'E', 'page%d_block_0x%05X' % (P, o))
        o += 0x20

GT = {0x09:'登',0x0A:'記',0x0B:'錄',0x0C:'入',0x29:'录',0x4F:'返',0x50:'回',
      0x51:'继',0x52:'续',0x53:'終',0x54:'止'}
P77_MATCH = {0x34:0x02,0x77:0x06,0x5A:0x1C,0x0F:0x1D,0x5C:0x1E,0x40:0x2A,0x35:0x31,
             0x0E:0x38,0x82:0x39,0x68:0x43,0x80:0x4C,0x2B:0x21}
P76_MATCH = {0x2D:0x09,0x75:0x04,0x6A:0x9A,0x3E:0x9D,0x2E:0xA5}

rows = []
for i in range(160):
    off = FB_BASE + i*32
    rec = data[off:off+32]
    others = [h for h in index.get(rec, []) if h[0] != off]
    a_ids  = [h[2].split('_')[-1] for h in others if h[2].startswith('mainA')]
    b_ids  = [h[2].split('_')[-1] for h in others if h[2].startswith('fontB')]
    def hpage(h):
        s = h[2].split('_')
        return int(s[0][4:]) if len(s) > 1 and s[0].startswith('page') else None
    c_hits = [h for h in others if h[2].startswith('page') and (hpage(h) or 0) in PAGES]
    e_hits = [h for h in others if h[2].startswith('page') and (hpage(h) or 0) in EXT_PAGES]
    d_hits = [h for h in others if h[2] in TITLE.values()]
    # 来源标注
    src = []
    if d_hits: src.append('标题记录:' + ';'.join('%s@0x%05X' % (h[2], h[0]) for h in d_hits))
    if e_hits:
        parts = []
        for h in e_hits:
            P = hpage(h); idx = (h[0] - (P*0x2000+0x210))//32
            if P == 77 and idx in P77:  parts.append('页77 id 0x%02X=%s' % (idx, P77[idx]))
            elif P == 76 and idx in P76: parts.append('页76 偏移0x%02X=%s' % (idx, P76[idx]))
            else: parts.append('页%d id 0x%02X' % (P, idx))
        src.append('其它页:' + ';'.join(parts))
    if not src: src.append('无')

    inferred = ''
    ev = 'U'
    note = []
    if d_hits:
        inferred = VIS[i]
        ev = 'O'
        note.append('与标题记录32B完全一致；且为已实证 ground truth')
    elif e_hits:
        inferred = VIS[i]
        ev = 'I'
        note.append('跨库精确匹配→页76/77 同位图为同一字')
    else:
        note.append('语料库内无任何32B完全一致记录')

    # ground truth 咬合
    gt_note = ''
    if i in GT:
        if GT[i] == VIS[i]:
            gt_note = 'GT=%s 一致' % GT[i]
        else:
            gt_note = 'GT=%s 与位图(%s)不符' % (GT[i], VIS[i])
            if i == 0x0B:
                note.append('GT称錄；页66 id0x0B位图为加(与0x0C组成"加入")')
            if 0x4F <= i <= 0x54:
                note.append('GT该id实为页77(法术/菜单字库) id 0x%02X=%s' % (i, P77[i]))
    if i == 0x29:
        gt_note = 'GT=录 一致'

    rows.append(dict(
        fontB_id_hex='0x%02X' % i,
        fontB_record_offset='0x%05X' % off,
        match_count=len(others),
        matched_offsets=';'.join(hex(h[0]) for h in others),
        matched_source=' | '.join(src),
        matched_mainA_ids=';'.join(a_ids),
        matched_other_fontB_ids=';'.join(b_ids),
        inferred_hanzi=inferred,
        evidence_level=ev,
        visual_hanzi=VIS[i],
        hanzi_final=VIS[i],
        gt_claim=GT.get(i, ''),
        gt_status=gt_note,
        note='；'.join(note),
    ))

cols = ['fontB_id_hex','fontB_record_offset','match_count','matched_offsets','matched_source',
        'matched_mainA_ids','matched_other_fontB_ids','inferred_hanzi','evidence_level',
        'visual_hanzi','hanzi_final','gt_claim','gt_status','note']
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, 'w', newline='', encoding='utf-8') as f:
    w = csv.DictWriter(f, fieldnames=cols)
    w.writeheader()
    for r in rows: w.writerow(r)
print('wrote', OUT, len(rows), 'rows')
print('evidence 分布:', collections.Counter(r['evidence_level'] for r in rows))
print('有跨库匹配的 id 数:', sum(1 for r in rows if r['match_count']))