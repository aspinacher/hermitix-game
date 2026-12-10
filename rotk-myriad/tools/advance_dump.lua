-- advance_dump.lua — 自动推进游戏并分段 dump CHR-RAM
-- 策略：按 Start 跳过标题 → 反复按 A 推进 → 每 N 帧 dump 一次 CHR
-- 这样能捕获不同场景（标题/开场/地图/战斗）加载的不同图块集

local OUT_DIR = "dump"
os.execute('mkdir "' .. OUT_DIR .. '" 2>nul')

local log = io.open(OUT_DIR .. "/advance.log", "w")
local function logf(s) log:write(s .. "\n"); log:flush() end

local function dump_chr(tag)
    local data = ppu.readbyterange(0x0000, 0x2000)
    local f = io.open(OUT_DIR .. "/chr_" .. tag .. ".bin", "wb")
    f:write(data); f:close()
    -- 也 dump palette + nametable
    local p = ppu.readbyterange(0x3F00, 0x20)
    f = io.open(OUT_DIR .. "/pal_" .. tag .. ".bin", "wb"); f:write(p); f:close()
    local n = ppu.readbyterange(0x2000, 0x400)
    f = io.open(OUT_DIR .. "/nt_" .. tag .. ".bin", "wb"); f:write(n); f:close()
    logf("dumped " .. tag)
end

-- 初始（标题屏）
dump_chr("0_title")

-- 按 Start 进入游戏（可能是标题→主菜单）
logf("press start...")
joypad.set(1, {start=true})
for i=1,20 do emu.frameadvance() end
joypad.set(1, {start=false})
dump_chr("1_afterstart")

-- 反复按 A 推进对话/菜单，共多段
for stage = 2, 12 do
    logf("stage " .. stage .. ": press A")
    joypad.set(1, {A=true})
    for i=1,30 do emu.frameadvance() end
    joypad.set(1, {A=false})
    -- 也偶尔按 start
    for i=1,10 do emu.frameadvance() end
    dump_chr(tostring(stage))
end

logf("DONE")
log:close()
emu.exit()
