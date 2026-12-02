import json
p = json.load(open(r'D:/workspace/hermitix-game/rotk-myriad/data/maps/xuzhou_palace.json'))
t = p['tiles']; W = p['w']; H = p['h']

def ck(name, cond):
    print(('OK  ' if cond else 'BAD ') + name)
    return cond

good = True
good &= ck('1 御座八分 A/E I/L M/N O/Q rows6-9 cols14-15 + 前毯条纹毯 J rows12-15 cols12-17',
           all(t[6+i][14] == p0 and t[6+i][15] == p1 for i, (p0, p1) in enumerate([('A','E'),('I','L'),('M','N'),('O','Q')]))
           and all(t[y][x] == 'J' for y in range(12, 16) for x in range(12, 18)))
ka = [(y, 0, 'W', '.') for y in range(0, 26)]
ka += [(6, 14, 'A', 'E'), (7, 14, 'I', 'L'), (8, 14, 'M', 'N'), (9, 14, 'O', 'Q')]   # T-5：御座中轴缝（FC 本体非对称，CL-38 八分直搬保留）
ka += [(5, 8, 'W', 'B'), (6, 8, 'W', 'B'), (7, 8, 'W', 'B'), (8, 8, 'W', 'B'), (9, 8, 'W', 'B'), (10, 8, 'W', 'B'), (11, 8, 'W', 'B'),
       (8, 3, 'P', 'C'), (16, 6, 'C', 'P'), (22, 9, 'P', 'C'),
       (28, 4, 'C', 'P'), (28, 5, 'P', 'C'), (36, 4, 'C', 'P'), (36, 5, 'P', 'C'),
       (44, 4, 'C', 'P'), (44, 5, 'P', 'C'), (52, 4, 'C', 'P'), (52, 5, 'P', 'C'),
       (56, 12, 'S', 'K'), (57, 12, 'S', 'K')]
white = {(a[0], a[1]) for a in ka}
asym = 0; bad = []
for y in range(H):
    for x in range(W // 2):
        if t[y][x] == t[y][W - 1 - x]:
            continue
        ok = (y, x) in white
        if ok:
            e = next(a for a in ka if a[0] == y and a[1] == x)
            ok = t[y][x] == e[2] and t[y][W - 1 - x] == e[3]
        if not ok:
            bad.append((y, x, t[y][x], t[y][W - 1 - x]))
        else:
            asym += 1
good &= ck('2 镜像白名单 asym=%d/%d' % (asym, len(ka)), asym == len(ka) and not bad)
if bad:
    print('   bad:', bad)
good &= ck('3 row17 cols10-19 全 K + col20 P（前阶落地带）', all(t[17][x] == 'K' for x in range(10, 20)) and t[17][20] == 'P')
good &= ck('4 廊柱対列', all(t[y][c] == 'C' for b in (24, 32, 40, 48) for y in range(b, b + 4) for c in (4, 5, 24, 25)))
good &= ck('5 檐柱+匾额 R', all(t[y][c] == 'C' for y in range(4, 8) for c in (2, 3, 26, 27)) and all(t[r][x] == 'R' for r in (4, 5) for x in range(12, 18)))
good &= ck('6 御座两侧竖柱', all(t[y][c] == 'C' for y in range(4, 16) for c in (6, 7, 22, 23)))
good &= ck('7 层次', t[0][13] == 'W' and t[1][13] == 'W'
           and all(t[r][x] == 'B' for r in (2, 3) for x in range(2, 28))
           and t[2][0] == 'W' and t[2][28] == 'W'
           and t[16][15] == 'S' and t[17][14] == 'K' and t[18][14] == 'K'
           and t[19][13] == 'K' and t[21][14] == 'K')
good &= ck('8 地坪分区', t[9][5] == 'P' and t[37][21] == 'P')
print('ALL:', good)