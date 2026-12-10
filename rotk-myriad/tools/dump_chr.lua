-- dump_chr.lua — dump CHR-RAM + palette + nametable（FCEUX 2.8 Qt/SDL 权威 API）
-- CLI: fceux64.exe --loadlua dump_chr.lua <rom.nes>
-- 权威 API（documentation/qt-guide/pages/lua-api.html）:
--   emu.frameadvance(), emu.loadrom(path), emu.exit()
--   ppu.readbyte(0x0000..0x3FFF), ppu.readbyterange(addr, len)
--   memory.readbyte/readbyterange

local FRAMES = 900
local OUT_DIR = "dump"

os.execute('mkdir "' .. OUT_DIR .. '" 2>nul')

local log = io.open(OUT_DIR .. "/run.log", "w")
local function logf(s)
    log:write(s .. "\n"); log:flush()
end
logf("script start")

-- 跑帧让游戏把图块解压进 CHR-RAM
logf("running " .. FRAMES .. " frames...")
for i = 1, FRAMES do
    emu.frameadvance()
end
logf("frames done")

-- dump PPU 内存（用 readbyterange，返回 binary string）
local ok, chr = pcall(ppu.readbyterange, 0x0000, 0x2000)
if ok then
    local f = io.open(OUT_DIR .. "/chr_ram.bin", "wb"); f:write(chr); f:close()
    logf("chr_ram.bin " .. #chr .. " bytes")
else
    logf("chr readbyterange FAILED: " .. tostring(chr))
    -- 退而逐字节
    local f = io.open(OUT_DIR .. "/chr_ram.bin", "wb")
    for a = 0, 0x1FFF do f:write(string.char(ppu.readbyte(a))) end
    f:close(); logf("chr_ram.bin via readbyte loop")
end

local ok2, nt = pcall(ppu.readbyterange, 0x2000, 0x1000)
if ok2 then
    local f = io.open(OUT_DIR .. "/nt.bin", "wb"); f:write(nt); f:close()
    logf("nt.bin " .. #nt .. " bytes")
else
    logf("nt failed: " .. tostring(nt))
end

local ok3, pal = pcall(ppu.readbyterange, 0x3F00, 0x20)
if ok3 then
    local f = io.open(OUT_DIR .. "/palette.bin", "wb"); f:write(pal); f:close()
    logf("palette.bin " .. #pal .. " bytes")
else
    logf("palette failed: " .. tostring(pal))
end

-- OAM（真实 OAM 在 PPU 0x200-0x2FF 无法直接读，退而读 CPU $0200 页镜像）
local f = io.open(OUT_DIR .. "/oam_cpu.bin", "wb")
for i = 0, 255 do f:write(string.char(memory.readbyte(0x200 + i))) end
f:close()
logf("oam_cpu.bin 256 bytes")

logf("DONE")
log:close()
emu.exit()
