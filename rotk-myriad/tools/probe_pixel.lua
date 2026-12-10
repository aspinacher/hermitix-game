-- probe_pixel.lua — 探测 getscreenpixel 返回签名（1个 packed 值 or 3个 r,g,b）
local OUT = "dump/probe_pixel.log"
os.execute('mkdir dump 2>nul')
local log = io.open(OUT, "w")
local function logf(s) log:write(s.."\n"); log:flush() end

for i = 1, 60 do emu.frameadvance() end

-- 采样 (128,120) 中心点
local ok, a, b, c = pcall(function() return emu.getscreenpixel(128, 120) end)
logf("pcall ok=" .. tostring(ok) .. " a=" .. tostring(a) .. " b=" .. tostring(b) .. " c=" .. tostring(c))

-- 用 table 捕获全部返回值
local t = {emu.getscreenpixel(128, 120)}
logf("nresults=" .. tostring(#t))
for i, v in ipairs(t) do
    logf(string.format("  [%d] = %s (0x%X)", i, tostring(v), v or 0))
end

-- 再采几个不同点
for _, p in ipairs({{0,0},{10,10},{100,200},{255,239}}) do
    local tt = {emu.getscreenpixel(p[1], p[2])}
    local s = "pixel("..p[1]..","..p[2]..") = "
    for i,v in ipairs(tt) do s = s .. tostring(v) .. "," end
    logf(s)
end

-- 试 gui.gdscreenshot 是否存在
local ok2, shot = pcall(gui.gdscreenshot)
logf("gdscreenshot ok=" .. tostring(ok2) .. " type=" .. type(shot) .. " len=" .. (type(shot)=="string" and #shot or "n/a"))

logf("DONE")
log:close()
emu.exit()
