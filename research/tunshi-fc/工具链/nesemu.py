#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""nesemu.py — 吞食复刻取证用最小 NES 模拟器（纯标准库）
能力：6502 全官方指令集（周期近似）+ MMC3 族分页/IRQ + 克隆机 $5000-$5FFF RAM
PPU 桩（$2007 写捕获到 CHR-RAM/NameTable 缓冲 + 写前 PRG 读地址追踪环）
用途：boot 地面真值（U1 固定窗口定谵 / NMI 向量 / bank 切换时序 / 地图与瓦片上传流）
"""
import sys, json
from collections import deque

# ---------- 6502 opcode 表: op -> (mnemonic, mode, cycles) ----------
# modes: imp imm zp zpx zpy abs abx aby ind izx izy rel acc
OPS = {
0x00:('BRK','imp',7),0x01:('ORA','izx',6),0x05:('ORA','zp',3),0x06:('ASL','zp',5),0x08:('PHP','imp',3),0x09:('ORA','imm',2),0x0A:('ASL','acc',2),0x0D:('ORA','abs',4),0x0E:('ASL','abs',6),
0x10:('BPL','rel',2),0x11:('ORA','izy',5),0x15:('ORA','zpx',4),0x16:('ASL','zpx',6),0x18:('CLC','imp',2),0x19:('ORA','aby',4),0x1D:('ORA','abx',4),0x1E:('ASL','abx',7),
0x20:('JSR','abs',6),0x21:('AND','izx',6),0x24:('BIT','zp',3),0x25:('AND','zp',3),0x26:('ROL','zp',5),0x28:('PLP','imp',4),0x29:('AND','imm',2),0x2A:('ROL','acc',2),0x2C:('BIT','abs',4),0x2D:('AND','abs',4),0x2E:('ROL','abs',6),
0x30:('BMI','rel',2),0x31:('AND','izy',5),0x35:('AND','zpx',4),0x36:('ROL','zpx',6),0x38:('SEC','imp',2),0x39:('AND','aby',4),0x3D:('AND','abx',4),0x3E:('ROL','abx',7),
0x40:('RTI','imp',6),0x41:('EOR','izx',5),0x45:('EOR','zp',3),0x46:('LSR','zp',5),0x48:('PHA','imp',3),0x49:('EOR','imm',2),0x4A:('LSR','acc',2),0x4C:('JMP','abs',3),0x4D:('EOR','abs',4),0x4E:('LSR','abs',6),
0x50:('BVC','rel',2),0x51:('EOR','izy',5),0x55:('EOR','zpx',4),0x56:('LSR','zpx',6),0x58:('CLI','imp',2),0x59:('EOR','aby',4),0x5D:('EOR','abx',4),0x5E:('LSR','abx',7),
0x60:('RTS','imp',6),0x61:('ADC','izx',6),0x65:('ADC','zp',3),0x66:('ROR','zp',5),0x68:('PLA','imp',4),0x69:('ADC','imm',2),0x6A:('ROR','acc',2),0x6C:('JMP','ind',5),0x6D:('ADC','abs',4),0x6E:('ROR','abs',6),
0x70:('BVS','rel',2),0x71:('ADC','izy',5),0x75:('ADC','zpx',4),0x76:('ROR','zpx',6),0x78:('SEI','imp',2),0x79:('ADC','aby',4),0x7D:('ADC','abx',4),0x7E:('ROR','abx',7),
0x81:('STA','izx',6),0x84:('STY','zp',3),0x85:('STA','zp',3),0x86:('STX','zp',3),0x88:('DEY','imp',2),0x8A:('TXA','imp',2),0x8C:('STY','abs',4),0x8D:('STA','abs',4),0x8E:('STX','abs',4),
0x90:('BCC','rel',2),0x91:('STA','izy',6),0x94:('STY','zpx',4),0x95:('STA','zpx',4),0x96:('STX','zpy',4),0x98:('TYA','imp',2),0x99:('STA','aby',5),0x9A:('TXS','imp',2),0x9D:('STA','abx',5),
0xA0:('LDY','imm',2),0xA1:('LDA','izx',6),0xA2:('LDX','imm',2),0xA4:('LDY','zp',3),0xA5:('LDA','zp',3),0xA6:('LDX','zp',3),0xA8:('TAY','imp',2),0xA9:('LDA','imm',2),0xAA:('TAX','imp',2),0xAC:('LDY','abs',4),0xAD:('LDA','abs',4),0xAE:('LDX','abs',4),
0xB0:('BCS','rel',2),0xB1:('LDA','izy',5),0xB4:('LDY','zpx',4),0xB5:('LDA','zpx',4),0xB6:('LDX','zpy',4),0xB8:('CLV','imp',2),0xB9:('LDA','aby',4),0xBA:('TSX','imp',2),0xBC:('LDY','abx',4),0xBD:('LDA','abx',4),0xBE:('LDX','aby',4),
0xC0:('CPY','imm',2),0xC1:('CMP','izx',6),0xC4:('CPY','zp',3),0xC5:('CMP','zp',3),0xC6:('DEC','zp',5),0xC8:('INY','imp',2),0xC9:('CMP','imm',2),0xCA:('DEX','imp',2),0xCC:('CPY','abs',4),0xCD:('CMP','abs',4),0xCE:('DEC','abs',6),
0xD0:('BNE','rel',2),0xD1:('CMP','izy',5),0xD5:('CMP','zpx',4),0xD6:('DEC','zpx',6),0xD8:('CLD','imp',2),0xD9:('CMP','aby',4),0xDD:('CMP','abx',4),0xDE:('DEC','abx',7),
0xE0:('CPX','imm',2),0xE1:('SBC','izx',6),0xE4:('CPX','zp',3),0xE5:('SBC','zp',3),0xE6:('INC','zp',5),0xE8:('INX','imp',2),0xE9:('SBC','imm',2),0xEA:('NOP','imp',2),0xEC:('CPX','abs',4),0xED:('SBC','abs',4),0xEE:('INC','abs',6),
0xF0:('BEQ','rel',2),0xF1:('SBC','izy',5),0xF5:('SBC','zpx',4),0xF6:('INC','zpx',6),0xF8:('SED','imp',2),0xF9:('SBC','aby',4),0xFD:('SBC','abx',4),0xFE:('INC','abx',7),
}
BRANCH = {'BPL','BMI','BVC','BVS','BCC','BCS','BNE','BEQ'}
CPU_CYC = 29780.5 / 262.0 * 3.0  # ≈ 340.6 PPU? 不用
SCANLINE_CYCLES = 113.667
FRAME_CYCLES = 29780.5

class NES:
    def __init__(self, rombytes, fixed_mode='A', trace=True):
        assert rombytes[0:4] == b'NES\x1a'
        prg_n, chr_n = rombytes[4], rombytes[5]
        f6, f7 = rombytes[6], rombytes[7]
        self.prg = rombytes[16:]
        self.n16 = len(self.prg) // 0x4000
        self.prg_n8 = len(self.prg) // 0x2000
        self.fixed_mode = fixed_mode
        self.ram = bytearray(0x800)        # $0000-$1FFF 2KB 镜像
        self.wram = bytearray(0x2000)      # $6000-$7FFF 电池 RAM
        self.sram5 = bytearray(0x1000)     # $5000-$5FFF 克隆 RAM（本 ROM 实证使用）
        self.chrram = bytearray(0x2000)    # CHR-RAM 8KB
        self.vram = bytearray(0x800)       # 2  NameTable
        self.pal = bytearray(0x20)
        self.oam = bytearray(0x100)
        self.mirror_vertical = bool(f6 & 0x01)
        # MMC3
        self.r = [0]*8
        self.bank_sel = 0
        self.irq_latch = 0
        self.irq_counter = 0
        self.irq_enable = False
        self.irq_line = False
        self.irq_reload_pending = False
        # PPU
        self.ctrl = 0; self.mask = 0; self.status = 0; self.oam_addr = 0
        self.ppu_addr = 0; self.ppu_toggle = 0; self.scroll_toggle = 0
        self.scroll_x = 0; self.scroll_y = 0
        self.vblank = False
        # CPU
        self.a=self.x=self.y=0; self.sp=0xFD; self.pc=0
        self.p = 0x24
        self.cycles = 0
        self.frame = 0
        self.halt = False
        self.halt_reason = ''
        self.last_bus = 0
        self.open_bus = 0
        self._last_sl = 0
        # 控制器
        self.strobe = 0; self.btn_state = 0; self.btn_shift = 0
        self.btn_script = []   # (frame, buttons)
        # 追踪
        self.trace = trace
        self.recent_reads = deque(maxlen=8)   # (addr, val, pc) from $8000-$FFFF
        self.log_bank = []
        self.log_vram = []
        self.log_irq = []
        self.log_nmi = []
        self.log_oam = []
        self.log_pc = deque(maxlen=20000)
        self.reset()

    # ---------- 总线 ----------
    def prg_off(self, addr):
        """CPU $8000-$FFFF → PRG 文件偏移"""
        if addr >= 0xC000:
            if self.fixed_mode == 'A':
                return (self.n16-1)*0x4000 + (addr-0xC000)
            return (self.prg_n8-1)*0x2000 + (addr-0xE000) + (0x2000 if addr < 0xE000 else 0)
        if addr >= 0xA000:
            return self.r[7]*0x2000 + (addr-0xA000)
        return self.r[6]*0x2000 + (addr-0x8000)
    def bank_of(self, addr):
        if addr >= 0xC000:
            return 39 if self.fixed_mode=='A' else 79
        if addr >= 0xA000:
            return self.r[7]*2
        return self.r[6]*2

    def read(self, addr):
        addr &= 0xFFFF
        v = None
        if addr < 0x2000:
            v = self.ram[addr & 0x7FF]
        elif addr < 0x4000:
            v = self.ppu_read(addr)
        elif addr < 0x4020:
            if addr == 0x4016 or addr == 0x4017:
                v = self.ctrl_read(addr)
            elif addr == 0x4015:
                v = 0x00
            else:
                v = self.open_bus
        elif addr < 0x5000:
            v = self.open_bus
        elif addr < 0x6000:
            v = self.sram5[addr-0x5000]
        elif addr < 0x8000:
            v = self.wram[addr-0x6000]
        else:
            off = self.prg_off(addr)
            v = self.prg[off % len(self.prg)]
            if self.trace and len(self.recent_reads) >= 0:
                self.recent_reads.append((addr, v, self.pc))
        self.open_bus = v
        return v
    def write(self, addr, val):
        addr &= 0xFFFF; val &= 0xFF
        self.open_bus = val
        if addr < 0x2000:
            self.ram[addr & 0x7FF] = val
        elif addr < 0x4000:
            self.ppu_write(addr, val)
        elif addr < 0x4020:
            if addr == 0x4014:
                self.oam_dma(val)
            elif addr == 0x4016:
                self.strobe = val & 1
                if self.strobe:
                    self.btn_shift = self.btn_state
            elif addr == 0x4017:
                pass
        elif addr < 0x5000:
            pass
        elif addr < 0x6000:
            self.sram5[addr-0x5000] = val
        elif addr < 0x8000:
            self.wram[addr-0x6000] = val
        else:
            self.mapper_write(addr, val)

    def mapper_write(self, addr, val):
        if 0x8000 <= addr <= 0x9FFF:
            if addr & 1:
                if self.bank_sel < 6:
                    self.r[self.bank_sel] = val
                elif self.bank_sel == 6 or self.bank_sel == 7:
                    self.r[self.bank_sel] = val
                if self.trace:
                    self.log_bank.append((self.frame, self.pc, self.bank_sel, val))
            else:
                self.bank_sel = val & 7
                if self.trace:
                    self.log_bank.append((self.frame, self.pc, 'sel', val & 7))
        elif 0xA000 <= addr <= 0xBFFF:
            if addr & 1:
                pass  # PRG-RAM protect
            else:
                mv = bool(val & 1)
                if mv != self.mirror_vertical and self.trace:
                    self.log_bank.append((self.frame, self.pc, 'mirror', val & 1))
                self.mirror_vertical = mv
        elif 0xC000 <= addr <= 0xDFFF:
            if addr & 1:
                self.irq_counter = 0; self.irq_reload_pending = True
            else:
                self.irq_latch = val
        elif 0xE000 <= addr <= 0xFFFF:
            if addr & 1:
                self.irq_enable = True
            else:
                self.irq_enable = False
                self.irq_line = False

    # ---------- PPU 桩 ----------
    def ppu_read(self, addr):
        r = addr & 7
        if r == 2:
            v = (self.vblank << 7) | (self.open_bus & 0x7F)
            self.vblank = False
            self.ppu_toggle = 0
            return v
        if r == 4:
            return self.oam[self.oam_addr]
        if r == 7:
            a = self.ppu_addr & 0x3FFF
            if a < 0x2000:
                v = self.chrram[a]
            elif a < 0x3F00:
                v = self.vram[self.nt_index(a)]
            else:
                v = self.pal[a & 0x1F]
            self.ppu_addr = (self.ppu_addr + (32 if (self.ctrl & 4) else 1)) & 0x3FFF
            return v
        return self.open_bus
    def nt_index(self, a):
        """修正为标准镜像语义（此前 True 分支为非标准对角排列，渲染前必须修正）：
        vertical:  $2000/$2800 = NT0, $2400/$2C00 = NT1（横向滚屏游戏）
        horizontal: $2000/$2400 = NT0, $2800/$2C00 = NT1（纵向滚屏游戏）
        返回 vram(2KB) 内偏移。"""
        page = (a >> 10) & 3
        if self.mirror_vertical:
            return (a & 0x3FF) | ((page & 1) << 10)
        return (a & 0x3FF) | ((page >> 1) << 10)
    def ppu_write(self, addr, val):
        r = addr & 7
        if r == 0:
            self.ctrl = val
        elif r == 1:
            self.mask = val
        elif r == 3:
            self.oam_addr = val
        elif r == 4:
            self.oam[self.oam_addr] = val; self.oam_addr = (self.oam_addr+1) & 0xFF
        elif r == 5:
            # 双写协议（首次 x、再次 y）；与 $2006 共用 toggle，$2002 读后复位
            if self.ppu_toggle:
                self.scroll_y = val
                self.ppu_toggle = 0
            else:
                self.scroll_x = val
                self.ppu_toggle = 1
        elif r == 6:
            if self.ppu_toggle:
                self.ppu_addr = (self.ppu_addr & 0xFF00) | val
                self.ppu_toggle = 0
            else:
                self.ppu_addr = (self.ppu_addr & 0x00FF) | ((val & 0x3F) << 8)
                self.ppu_toggle = 1
        elif r == 7:
            a = self.ppu_addr & 0x3FFF
            if a < 0x2000:
                self.chrram[a] = val
                if self.trace and len(self.log_vram) < 200000:
                    self.log_vram.append((self.frame, self.pc, a, val, list(self.recent_reads)))
            elif a < 0x3F00:
                self.vram[self.nt_index(a)] = val
                if self.trace and len(self.log_vram) < 200000:
                    self.log_vram.append((self.frame, self.pc, 0x2000+self.nt_index(a), val, list(self.recent_reads)))
            else:
                self.pal[a & 0x1F] = val
            self.ppu_addr = (self.ppu_addr + (32 if (self.ctrl & 4) else 1)) & 0x3FFF
    def ctrl_read(self, addr):
        bit = self.btn_shift & 1
        self.btn_shift = (self.btn_shift >> 1) | 0x80
        return 0x40 | bit
    def oam_dma(self, page):
        base = page << 8
        for i in range(256):
            self.oam[(self.oam_addr + i) & 0xFF] = self.read(base + i)
        self.cycles += 513
        if self.trace:
            self.log_oam.append((self.frame, self.pc, page))

    # ---------- 中断 ----------
    def reset(self):
        lo = self.read(0xFFFC); hi = self.read(0xFFFD)
        self.pc = lo | (hi << 8)
        self.sp = 0xFD; self.p = 0x24
    def nmi(self):
        self.push((self.pc >> 8) & 0xFF); self.push(self.pc & 0xFF)
        self.push((self.p & 0xEF) | 0x20)
        self.p |= 0x04
        lo = self.read(0xFFFA); hi = self.read(0xFFFB)
        self.pc = lo | (hi << 8)
        self.cycles += 7
        if self.trace:
            self.log_nmi.append((self.frame, self.pc, self.a, self.x, self.y))
    def irq(self):
        self.push((self.pc >> 8) & 0xFF); self.push(self.pc & 0xFF)
        self.push((self.p & 0xEF) | 0x20)
        self.p |= 0x04
        lo = self.read(0xFFFE); hi = self.read(0xFFFF)
        self.pc = lo | (hi << 8)
        self.cycles += 7
        if self.trace:
            self.log_irq.append((self.frame, self.pc))

    # ---------- 栈 ----------
    def push(self, v):
        self.write(0x100 | self.sp, v & 0xFF); self.sp = (self.sp-1) & 0xFF
    def pop(self):
        self.sp = (self.sp+1) & 0xFF; return self.read(0x100 | self.sp)

    # ---------- 寻址 ----------
    def addr_zp(self):  a = self.fetch(); return a
    def fetch(self):
        v = self.read(self.pc); self.pc = (self.pc+1) & 0xFFFF; return v
    def fetch16(self):
        lo = self.fetch(); hi = self.fetch(); return lo | (hi << 8)
    def ea(self, mode):
        """返回 (addr, page_crossed)"""
        if mode == 'imp' or mode == 'acc':
            return 0, False
        if mode == 'imm':
            a = self.pc; self.pc = (self.pc+1) & 0xFFFF; return a, False
        if mode == 'zp':
            return self.fetch(), False
        if mode == 'zpx':
            return (self.fetch() + self.x) & 0xFF, False
        if mode == 'zpy':
            return (self.fetch() + self.y) & 0xFF, False
        if mode == 'abs':
            return self.fetch16(), False
        if mode == 'abx':
            b = self.fetch16(); a = (b + self.x) & 0xFFFF; return a, (b & 0xFF00) != (a & 0xFF00)
        if mode == 'aby':
            b = self.fetch16(); a = (b + self.y) & 0xFFFF; return a, (b & 0xFF00) != (a & 0xFF00)
        if mode == 'ind':
            p = self.fetch16()
            lo = self.read(p); hi = self.read((p & 0xFF00) | ((p+1) & 0xFF))
            return lo | (hi << 8), False
        if mode == 'izx':
            z = (self.fetch() + self.x) & 0xFF
            lo = self.read(z); hi = self.read((z+1) & 0xFF)
            return lo | (hi << 8), False
        if mode == 'izy':
            z = self.fetch()
            lo = self.read(z); hi = self.read((z+1) & 0xFF)
            b = lo | (hi << 8); a = (b + self.y) & 0xFFFF
            return a, (b & 0xFF00) != (a & 0xFF00)
        if mode == 'rel':
            off = self.fetch()
            if off & 0x80: off -= 0x100
            return (self.pc + off) & 0xFFFF, False
        raise ValueError(mode)

    # ---------- 标志辅助 ----------
    def setzn(self, v):
        self.p = (self.p & ~0x82) | (v & 0x80) | (0x02 if (v & 0xFF) == 0 else 0)
    def setc(self, on):
        self.p = (self.p | 1) if on else (self.p & ~1)

    # ---------- 执行 ----------
    def step(self):
        op = self.fetch()
        ent = OPS.get(op)
        if ent is None:
            self.halt = True
            self.halt_reason = 'unknown opcode %02X @ %04X' % (op, (self.pc-1) & 0xFFFF)
            return
        mn, mode, base = ent
        extra = 0
        addr, crossed = self.ea(mode)
        if crossed: extra += 1
        pc_before = self.pc
        # ---- 分支 ----
        if mode == 'rel':
            cond = {'BPL': not (self.p & 0x80), 'BMI': bool(self.p & 0x80),
                    'BVC': not (self.p & 0x40), 'BVS': bool(self.p & 0x40),
                    'BCC': not (self.p & 1), 'BCS': bool(self.p & 1),
                    'BNE': not (self.p & 2), 'BEQ': bool(self.p & 2)}[mn]
            if cond:
                self.cycles += 1
                if (addr & 0xFF00) != (pc_before & 0xFF00): self.cycles += 1
                self.pc = addr
            self.cycles += base
            return
        # ---- 存取类 ----
        if mn == 'LDA': self.a = self.read(addr); self.setzn(self.a); self.cycles += base+extra
        elif mn == 'LDX': self.x = self.read(addr); self.setzn(self.x); self.cycles += base+extra
        elif mn == 'LDY': self.y = self.read(addr); self.setzn(self.y); self.cycles += base+extra
        elif mn == 'STA': self.write(addr, self.a); self.cycles += base
        elif mn == 'STX': self.write(addr, self.x); self.cycles += base
        elif mn == 'STY': self.write(addr, self.y); self.cycles += base
        elif mn == 'ORA':
            if mode != 'imm': self.a |= self.read(addr)
            else: self.a |= self.read(addr)
            self.setzn(self.a); self.cycles += base+extra
        elif mn == 'AND':
            self.a &= self.read(addr); self.setzn(self.a); self.cycles += base+extra
        elif mn == 'EOR':
            self.a ^= self.read(addr); self.setzn(self.a); self.cycles += base+extra
        elif mn == 'ADC':
            v = self.read(addr); s = self.a + v + (self.p & 1)
            self.p = (self.p & ~0x41) | (1 if s > 0xFF else 0)
            self.p = (self.p | 0x40) if (~(self.a ^ v) & (self.a ^ s) & 0x80) else (self.p & ~0x40)
            self.a = s & 0xFF; self.setzn(self.a); self.cycles += base+extra
        elif mn == 'SBC':
            v = self.read(addr) ^ 0xFF; s = self.a + v + (self.p & 1)
            self.p = (self.p & ~0x41) | (1 if s > 0xFF else 0)
            self.p = (self.p | 0x40) if ((self.a ^ v) & (self.a ^ s) & 0x80) else (self.p & ~0x40)
            self.a = s & 0xFF; self.setzn(self.a); self.cycles += base+extra
        elif mn == 'CMP':
            v = self.read(addr); s = self.a - v
            self.setc((s & 0x100) == 0); self.setzn(s & 0xFF); self.cycles += base+extra
        elif mn == 'CPX':
            v = self.read(addr); s = self.x - v
            self.setc((s & 0x100) == 0); self.setzn(s & 0xFF); self.cycles += base+extra
        elif mn == 'CPY':
            v = self.read(addr); s = self.y - v
            self.setc((s & 0x100) == 0); self.setzn(s & 0xFF); self.cycles += base+extra
        elif mn == 'BIT':
            v = self.read(addr)
            self.p = (self.p & ~0xC2) | (v & 0xC0) | (0x02 if (self.a & v) == 0 else 0)
            self.cycles += base
        # ---- 读写改 ----
        elif mn == 'ASL':
            v = (self.read(addr) << 1) & 0xFF if mode != 'acc' else (self.a << 1) & 0xFF
            self.setc(self.read(addr) & 0x80 if mode != 'acc' else self.a & 0x80)
            if mode == 'acc': self.a = v; self.setzn(v)
            else: self.write(addr, v); self.setzn(v)
            self.cycles += base
        elif mn == 'LSR':
            src = self.a if mode == 'acc' else self.read(addr)
            self.setc(src & 1); v = src >> 1
            if mode == 'acc': self.a = v; self.setzn(v)
            else: self.write(addr, v); self.setzn(v)
            self.cycles += base
        elif mn == 'ROL':
            src = self.a if mode == 'acc' else self.read(addr)
            c = self.p & 1; v = ((src << 1) | c) & 0xFF
            self.setc(src & 0x80)
            if mode == 'acc': self.a = v; self.setzn(v)
            else: self.write(addr, v); self.setzn(v)
            self.cycles += base
        elif mn == 'ROR':
            src = self.a if mode == 'acc' else self.read(addr)
            c = self.p & 1; v = (src >> 1) | (c << 7)
            self.setc(src & 1)
            if mode == 'acc': self.a = v; self.setzn(v)
            else: self.write(addr, v); self.setzn(v)
            self.cycles += base
        elif mn == 'INC':
            v = (self.read(addr)+1) & 0xFF; self.write(addr, v); self.setzn(v); self.cycles += base
        elif mn == 'DEC':
            v = (self.read(addr)-1) & 0xFF; self.write(addr, v); self.setzn(v); self.cycles += base
        elif mn == 'INX': self.x = (self.x+1) & 0xFF; self.setzn(self.x); self.cycles += base
        elif mn == 'INY': self.y = (self.y+1) & 0xFF; self.setzn(self.y); self.cycles += base
        elif mn == 'DEX': self.x = (self.x-1) & 0xFF; self.setzn(self.x); self.cycles += base
        elif mn == 'DEY': self.y = (self.y-1) & 0xFF; self.setzn(self.y); self.cycles += base
        # ---- 跳转 ----
        elif mn == 'JMP': self.pc = addr; self.cycles += base
        elif mn == 'JSR':
            r = (pc_before-1) & 0xFFFF
            self.push((r >> 8) & 0xFF); self.push(r & 0xFF); self.pc = addr; self.cycles += base
        elif mn == 'RTS':
            lo = self.pop(); hi = self.pop(); self.pc = ((lo | (hi << 8)) + 1) & 0xFFFF; self.cycles += base
        elif mn == 'RTI':
            self.p = (self.pop() | 0x20) & ~0x10
            lo = self.pop(); hi = self.pop(); self.pc = lo | (hi << 8); self.cycles += base
        elif mn == 'BRK':
            self.pc = (pc_before+1) & 0xFFFF
            self.push((self.pc >> 8) & 0xFF); self.push(self.pc & 0xFF)
            self.push(self.p | 0x30); self.p |= 0x04
            lo = self.read(0xFFFE); hi = self.read(0xFFFF); self.pc = lo | (hi << 8); self.cycles += base
        # ---- 标志/传输 ----
        elif mn == 'CLC': self.setc(0); self.cycles += base
        elif mn == 'SEC': self.setc(1); self.cycles += base
        elif mn == 'CLI': self.p &= ~0x04; self.cycles += base
        elif mn == 'SEI': self.p |= 0x04; self.cycles += base
        elif mn == 'CLV': self.p &= ~0x40; self.cycles += base
        elif mn == 'CLD': self.p &= ~0x08; self.cycles += base
        elif mn == 'SED': self.p |= 0x08; self.cycles += base
        elif mn == 'TAX': self.x = self.a; self.setzn(self.x); self.cycles += base
        elif mn == 'TAY': self.y = self.a; self.setzn(self.y); self.cycles += base
        elif mn == 'TXA': self.a = self.x; self.setzn(self.a); self.cycles += base
        elif mn == 'TYA': self.a = self.y; self.setzn(self.a); self.cycles += base
        elif mn == 'TSX': self.x = self.sp; self.setzn(self.x); self.cycles += base
        elif mn == 'TXS': self.sp = self.x; self.cycles += base
        elif mn == 'PHA': self.push(self.a); self.cycles += base
        elif mn == 'PLA': self.a = self.pop(); self.setzn(self.a); self.cycles += base
        elif mn == 'PHP': self.push(self.p | 0x30); self.cycles += base
        elif mn == 'PLP': self.p = (self.pop() | 0x20) & ~0x10; self.cycles += base
        elif mn == 'NOP': self.cycles += base
        else:
            self.halt = True; self.halt_reason = 'unimpl %s @ %04X' % (mn, pc_before)

    # ---------- 运行 ----------
    def apply_input(self):
        """脚本条目支持 (frame,buttons) 常按 或 (frame,buttons,hold) 点按 hold 帧。"""
        cur = 0
        for ent in self.btn_script:
            if len(ent) >= 3:
                f, b, hold = ent[0], ent[1], ent[2]
                if f <= self.frame < f + hold:
                    cur |= b
            else:
                f, b = ent
                if self.frame >= f:
                    cur |= b
        self.btn_state = cur
        if self.strobe:
            self.btn_shift = self.btn_state

    def run_frames(self, n, on_frame=None):
        for _ in range(n):
            self.apply_input()
            target = self.cycles + FRAME_CYCLES
            while self.cycles < target:
                if self.irq_line and not (self.p & 0x04) and not self.halt:
                    self.irq()
                if self.halt: return False
                pc0 = self.pc
                self.step()
                if self.halt: return False
                self.scanline_tick(pc0)
            # 帧边界：vblank
            self.vblank = True
            if (self.ctrl & 0x80) and not self.halt:
                self.nmi()
            self.frame += 1
            if on_frame: on_frame(self)
        return True

    def scanline_tick(self, pc0):
        sl = int(self.cycles // SCANLINE_CYCLES)
        if sl != self._last_sl:
            self._last_sl = sl
            if self.irq_enable or self.irq_counter or self.irq_reload_pending:
                if self.irq_reload_pending:
                    self.irq_counter = self.irq_latch
                    self.irq_reload_pending = False
                elif self.irq_counter > 0:
                    self.irq_counter -= 1
                    if self.irq_counter == 0 and self.irq_enable:
                        self.irq_line = True
                        if self.irq_latch == 0:
                            self.irq_reload_pending = True

def load_rom(path):
    raw = open(path, 'rb').read()
    return NES(raw)