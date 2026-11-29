import sys,io
sys.path.insert(0,'工具链')
ROM=r'D:/Desktop/吞食天地2 诸葛孔明传.nes'
raw=io.open(ROM,'rb').read()
FONT=0x1D810
def rows(g):
    b=raw[FONT+g*32:FONT+g*32+32]
    TL,BL,TR,BR=b[0:8],b[8:16],b[16:24],b[24:32]
    out=[]
    for r in range(16):
        l=(TL if r<8 else BL)[r%8]; rt=(TR if r<8 else BR)[r%8]
        out.append(''.join('#' if (l>>c)&1 else '.' for c in range(7,-1,-1))+
                   ''.join('#' if (rt>>c)&1 else '.' for c in range(7,-1,-1)))
    return out
lo=int(sys.argv[1],0); hi=int(sys.argv[2],0)
per=int(sys.argv[3]) if len(sys.argv)>3 else 4
for s in range(lo,hi,per):
    ids=list(range(s,min(s+per,hi)))
    print(' | '.join('g%02X'%g for g in ids))
    g2=[rows(g) for g in ids]
    for r in range(16):
        print(' | '.join(g2[i][r] for i in range(len(ids))))
    print()
