# -*- coding: utf-8 -*-
"""配音素材清单提取器（复刻机制 M2 设置菜单/配音线，2026-11-21）。

扫描 game/data/{maps,story}/*.json 提取全部待配音台词，生成素材清单：
  game/data/voice_manifest.json —— 结构化清单（AI 语音统一生成的输入真源）

ID 规范: vo_{domain}_{scene}_{seq3}
  domain: dlg=地图对话(npc/trg) intro=章节引言 bat=战斗喊话(表内置)
speaker: 「说话人：内容」前缀解析；无前缀=narrator
样式:     默认包 style=default；风格包与 data/texts/zh-Hans.* 家族同构按需扩展

用法: python voice_extract.py [--out 相对或绝对路径]（默认 game/data/voice_manifest.json）
"""
import sys, json, re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SPEAKER_RE = re.compile(r'^([^：:]{1,8})[：:](.*)$', re.S)

# 战斗通用喊话条目（一期；与 BattleScene 演出事件对齐后可增）
BAT_LINES = [
    ('bat_atk', '攻击'), ('bat_atk_cri', '会心一击！'), ('bat_hurt', '受击'),
    ('bat_skill', '施放计策'), ('bat_flee_ok', '撤退成功'), ('bat_flee_fail', '撤退失败'),
    ('bat_win', '战斗胜利'), ('bat_lose', '战斗失败'), ('bat_levelup', '升级'),
    ('bat_join', '武将加入'),
]

def extract():
    out, seq = [], {}
    def add(domain, scene, text, speaker_hint=None, prio=2):
        key = (domain, scene)
        seq[key] = seq.get(key, 0) + 1
        sid = 'vo_%s_%s_%03d' % (domain, scene, seq[key])
        m = SPEAKER_RE.match(text)
        speaker = m.group(1) if m else (speaker_hint or 'narrator')
        body = m.group(2) if m else text
        out.append(dict(id=sid, style="default", domain=domain, scene=scene,
                        speaker=speaker, text=text, speech=body, priority=prio,
                        status="pending"))
    maps_dir = ROOT / "game" / "data" / "maps"
    for f in sorted(maps_dir.glob("*.json")):
        m = json.loads(f.read_text(encoding="utf-8"))
        scene = m.get("Id") or f.stem
        for n in m.get("Npcs", []):
            for s in n.get("Dialog", []) + n.get("DialogAfter", []):
                add('dlg', scene, s, speaker_hint=n.get('Name'), prio=1 if n.get('SetFlag') else 3)
        for t in m.get("Triggers", []):
            for s in t.get("Before", []) + t.get("After", []):
                add('dlg', scene, s, prio=1 if t.get('Battle') else 2)
    ch = ROOT / "game" / "data" / "story" / "chapters.json"
    for c in json.loads(ch.read_text(encoding="utf-8")):
        for s in c.get('Intro', []):
            add('intro', c.get('Id', 'ch'), s, prio=2)
    for sid, text in BAT_LINES:
        scene, kind = sid.split("_", 1)[1].split("_", 1)[0], "battle"
        out.append(dict(id='vo_default_' + sid, style='default', domain='bat',
                        scene='common', speaker='system', text=text, speech=text,
                        priority=1, status="pending"))
    return out

def main():
    a = sys.argv[1:]
    out = Path(a[a.index('--out') + 1]) if '--out' in a else ROOT / 'game' / 'data' / 'voice_manifest.json'
    items = extract()
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(dict(generated="", total=len(items), items=items),
                              ensure_ascii=False, indent=1), encoding="utf-8")
    from collections import Counter
    dom = Counter(i['domain'] for i in items)
    sp = Counter(i['speaker'] for i in items)
    print('manifest →', out, 'total=', len(items), 'byDomain=', dict(dom),
          'speakers=', len(sp))

if __name__ == '__main__':
    main()