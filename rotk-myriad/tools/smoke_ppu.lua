-- smoke_ppu.lua — 测试 ppu 库是否存在（Qt/SDL 版）
local OUT_DIR = "dump"
os.execute('mkdir "' .. OUT_DIR .. '" 2>nul')
local log = io.open(OUT_DIR .. "/smoke.log", "w")
log:write("LUA STARTED\n")
log:write("ppu = " .. tostring(ppu) .. "\n")
log:write("emu = " .. tostring(emu) .. "\n")
log:write("memory = " .. tostring(memory) .. "\n")
log:flush()

-- 跑 10 帧
for i = 1, 10 do emu.frameadvance() end
log:write("frameadvance OK\n"); log:flush()

-- 测试 ppu 读
local ok, v = pcall(function() return ppu.readbyte(0x0000) end)
log:write("ppu.readbyte(0) = " .. tostring(v) .. " ok=" .. tostring(ok) .. "\n"); log:flush()

local ok2, s = pcall(function() return ppu.readbyterange(0x0000, 16) end)
log:write("ppu.readbyterange(0,16) len=" .. (ok2 and #s or "ERR:"..tostring(s)) .. "\n"); log:flush()

log:write("DONE\n")
log:close()
