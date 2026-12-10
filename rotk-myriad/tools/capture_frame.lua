-- capture_frame.lua — 游戏完全初始化后逐像素 dump 真实渲染帧（含 sprite 层）
-- 跑 900 帧初始化 → 采样确认 RGB 有效 → 逐像素读 256x240 落盘 raw RGB
local OUT_DIR = "dump"
os.execute('mkdir "' .. OUT_DIR .. '" 2>nul')
local log = io.open(OUT_DIR .. "/capture.log", "w")
local function logf(s) log:write(s.."\n"); log:flush() end

-- 900 帧初始化
logf("init 900 frames...")
for i = 1, 900 do emu.frameadvance() end
logf("init done, sampling...")

-- 采样确认签名
for _, p in ipairs({{64,64},{128,120},{200,200},{128,60}}) do
    local t = {emu.getscreenpixel(p[1], p[2])}
    local s = string.format("pixel(%d,%d): n=%d", p[1], p[2], #t)
    for i, v in ipairs(t) do s = s .. string.format(" [%d]=%d", i, v or 0) end
    logf(s)
end

-- 逐像素 dump 完整帧（256x240，每像素 r,g,b 3 字节）
local f = io.open(OUT_DIR .. "/frame_full.rgb", "wb")
local t0 = os.clock()
for y = 0, 239 do
    for x = 0, 255 do
        local r, g, b = emu.getscreenpixel(x, y)
        r = math.floor(r or 0) % 256
        g = math.floor(g or 0) % 256
        b = math.floor(b or 0) % 256
        f:write(string.char(r, g, b))
    end
end
f:close()
logf("full frame dump done, seconds=" .. tostring(os.clock() - t0))
logf("DONE")
log:close()
emu.exit()
