-- autopilot.lua — 自动推进 + 场景变化检测
-- 每轮: 按A推进 → 采样屏幕统计(非黑率+CHR校验和) → 变化大时存帧
local OUT = "dump"
os.execute('mkdir "' .. OUT .. '" 2>nul')
local log = io.open(OUT .. "/auto.log", "w")
local function logf(s) log:write(s.."\n"); log:flush() end

local function chr_sum()
    local d = ppu.readbyterange(0x0000, 0x2000)
    local s = 0
    for i = 1, #d, 7 do s = (s + string.byte(d, i) * i) % 0xFFFFFF end
    return s
end

local function screen_stat()
    -- 采样 16x15 网格共 240 点
    local nb, last = 0, 0
    for y = 0, 239, 16 do
        for x = 0, 255, 16 do
            local t = {gui.gdscreenshot()} -- 不行,太慢;改用像素直接读
            break
        end
        break
    end
    -- gdscreenshot 每次抓整帧太慢; 用 getscreenpixel 的 palette 索引(第4返回值)判断非黑
    -- 虽然 RGB 全 0, 但第4值是 palette 索引, 0x0F=黑
    local nonblack = 0
    for y = 0, 239, 12 do
        for x = 0, 255, 12 do
            local _, _, _, p = emu.getscreenpixel(x, y)
            if p ~= 15 and p ~= 0x0F then nonblack = nonblack + 1 end
        end
    end
    return nonblack
end

local function snap(tag)
    local shot = gui.gdscreenshot()
    local f = io.open(OUT .. "/a_" .. tag .. ".gd", "wb"); f:write(shot); f:close()
end

local function pressA(frames)
    joypad.set(1, {A=true})
    for i=1,frames do emu.frameadvance() end
    joypad.set(1, {A=false})
    for i=1,10 do emu.frameadvance() end
end

-- 初始化
for i=1,600 do emu.frameadvance() end
joypad.set(1, {start=true})
for i=1,20 do emu.frameadvance() end
joypad.set(1, {start=false})
for i=1,60 do emu.frameadvance() end

local prev_sum = chr_sum()
logf("initial chr_sum=" .. prev_sum)

local changes = 0
for k = 1, 260 do
    pressA(20)
    local s = chr_sum()
    local nb = screen_stat()
    if s ~= prev_sum then
        changes = changes + 1
        local tag = string.format("chg%03d_nb%03d", changes, nb)
        snap(tag)
        logf(string.format("iter=%d chr_sum %d->%d nb=%d SNAP %s", k, prev_sum, s, nb, tag))
        prev_sum = s
    end
    -- 地图/战斗场景特征: 非黑点占比高 (>60/240)
    if nb > 140 then
        local tag = string.format("bright_k%03d_nb%03d", k, nb)
        snap(tag)
        logf(string.format("iter=%d BRIGHT nb=%d SNAP %s", k, nb, tag))
    end
end
logf("DONE changes=" .. changes)
log:close()
emu.exit()
