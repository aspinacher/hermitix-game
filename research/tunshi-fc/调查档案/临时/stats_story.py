# -*- coding: utf-8 -*-
# Deliverable: 数据表/文本/story-segments.csv
import io,csv
src=list(csv.DictReader(io.open('数据表/文本/text-records.csv',encoding='utf-8')))
with io.open('数据表/文本/story-segments.csv','w',encoding='utf-8',newline='') as f:
    w=csv.writer(f)
    w.writerow(['record_id','file_offset','map_zone_hint','segment_type','glyph_count','decoded_text','evidence'])
    for i,r in enumerate(src):
        gl=[g for g in r['glyph_ids'].split(',') if g]
        st=('glyph-string' if r['rtype']=='LONG' else 'control-opcode')
        w.writerow([i, r['file_offset'], 'UNRESOLVED', st, len(gl), r['decoded_text'],
                    'ptr-slot '+r['rec_index'] if r['rec_index'] not in ('','-1') else 'stream-only'])
print('story-segments.csv rows =',len(src)+1)
