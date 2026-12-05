from openpyxl import load_workbook
p = r'D:/WorkSpace/hermitix-game/data/素材生成配置_v1.xlsx'
wb = load_workbook(p)
ws = wb['生成参数']
for i, row in enumerate(ws.iter_rows(min_row=2), start=2):
    v = row[0].value
    if v and '方式' in str(v):
        print('row', i, 'key=', v, 'old=', row[1].value)
        row[1].value = 'ai_rmbg'
        print('  new =', row[1].value)
wb.save(p)
print('saved')