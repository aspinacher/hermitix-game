-- playthrough.lua — 全流程采集：标题→开场→地图→战斗
-- 每个检查点: 存 gdscreenshot 帧 + CHR-RAM + 调色板
-- 按键策略: Start 进游戏; A 连按推进对话; 遇菜单按 A 选默认
local OUT = "dump"
os.execute('mkdir "' .. OUT .. '" 2>nul')
local log = io.open(OUT .. "/play.log", "w")
local function logf(s) log:write(s.."\n"); log:flush() end
local seq = 0

local function snap(tag)
    seq = seq + 1
    local name = string.format("%02d_%s", seq, tag)
    local shot = gui.gdscreenshot()
    local f = io.open(OUT .. "/f_" .. name .. ".gd", "wb"); f:write(shot); f:close()
    local chr = ppu.readbyterange(0x0000, 0x2000)
    f = io.open(OUT .. "/c_" .. name .. ".bin", "wb"); f:write(chr); f:close()
    local pal = ppu.readbyterange(0x3F00, 0x20)
    f = io.open(OUT .. "/p_" .. name .. ".bin", "wb"); f:write(pal); f:close()
    logf("snap " .. name)
    return name
end

local function press(btn, frames)
    joypad.set(1, {[btn]=true})
    for i=1,frames do emu.frameadvance() end
    joypad.set(1, {[btn]=false})
    for i=1,6 do emu.frameadvance() end
end

-- 标题屏
for i=1,600 do emu.frameadvance() end
snap("title")

-- Start 进入
press("start", 20)
for i=1,60 do emu.frameadvance() end
snap("after_start")

-- 开场剧情: A 连按 40 次, 每 8 次截一帧
for k=1,5 do
    for j=1,8 do press("A", 18) end
    snap("intro_" .. k)
end

-- 可能出现菜单: 再按 Start + A 组合推进
press("start", 20)
for j=1,10 do press("A", 18) end
snap("menu_probe")

-- 继续剧情推进 60 次
for k=1,6 do
    for j=1,10 do press("A", 18) end
    snap("story_" .. k)
end

logf("DONE")
log:close()
emu.exit()
