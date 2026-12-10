-- probe2.lua — 第二通道验证：gdscreenshot 抓真实画面 + getscreenpixel 交叉对比
-- 目的：判定"全0"是游戏真黑屏，还是 getscreenpixel 读错平面
local OUT_DIR = "dump"
os.execute('mkdir "' .. OUT_DIR .. '" 2>nul')
local log = io.open(OUT_DIR .. "/probe2.log", "w")
local function logf(s) log:write(s.."\n"); log:flush() end

-- 高速推进 900 帧
logf("init 900 frames...")
for i = 1, 900 do emu.frameadvance() end

-- 通道A: gdscreenshot (真实渲染输出, GD 格式字符串)
local shot = gui.gdscreenshot()
logf("gdscreenshot len=" .. #shot)
local sf = io.open(OUT_DIR .. "/shot900.gd", "wb"); sf:write(shot); sf:close()
-- GD 头部解析：前 10 字节通常是 \xFF\xFE width height ... 输出前 16 字节
local hex = ""
for i = 1, math.min(24, #shot) do hex = hex .. string.format("%02X ", string.byte(shot, i)) end
logf("gd header: " .. hex)

-- 通道B: getscreenpixel 采样
local nz = 0
for _, p in ipairs({{0,0},{64,64},{128,120},{200,200},{255,239},{10,10}}) do
    local t = {emu.getscreenpixel(p[1], p[2])}
    logf(string.format("px(%d,%d) n=%d r=%s g=%s b=%s p=%s",
        p[1],p[2],#t, tostring(t[1]), tostring(t[2]), tostring(t[3]), tostring(t[4])))
end

-- 通道C: PPU 调色板 + 一个 pattern tile 直接读，确认 PPU 有数据
local pal = ppu.readbyterange(0x3F00, 0x20)
local ph = ""
for i = 1, #pal do ph = ph .. string.format("%02X", string.byte(pal,i)) end
logf("palette = " .. ph)
local chr0 = ppu.readbyterange(0x0000, 16)
local ch = ""
for i = 1, #chr0 do ch = ch .. string.format("%02X", string.byte(chr0,i)) end
logf("chr[0..15] = " .. ch)
-- 统计 8KB CHR 非零字节
local allchr = ppu.readbyterange(0x0000, 0x2000)
local nz2 = 0
for i = 1, #allchr do if string.byte(allchr,i) ~= 0 then nz2 = nz2 + 1 end end
logf("CHR nonzero bytes = " .. nz2 .. " / 8192")

logf("DONE")
log:close()
emu.exit()
