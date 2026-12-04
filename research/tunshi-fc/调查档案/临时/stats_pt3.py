import io,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
A=0x6DE10  # cpu $9E00 page36
vals=[raw[A+2*i]|(raw[A+2*i+1]<<8) for i in range(256)]
inr=[v for v in vals if 0xA000<=v<=0xBFFF]
print('from $9E00: in-range %d/256 min=%s max=%s'%(len(inr),hex(min(inr)),hex(max(inr))))
print('first 24:', ' '.join('%04X'%v for v in vals[:24]))
print('bytes $9E00-$9E40:', ' '.join('%02X'%b for b in raw[A:A+0x40]))
print('bytes $9E40-$9E80:', ' '.join('%02X'%b for b in raw[A+0x40:A+0x80]))
print('bytes $9E80-$9EC0:', ' '.join('%02X'%b for b in raw[A+0x80:A+0xC0]))
print('bytes $9F00-$9F40:', ' '.join('%02X'%b for b in raw[A+0x100:A+0x140]))
B=0x6DF10
vals2=[raw[B+2*i]|(raw[B+2*i+1]<<8) for i in range(128)]
print('from $9F00: all 128:', ' '.join('%04X'%v for v in vals2))
