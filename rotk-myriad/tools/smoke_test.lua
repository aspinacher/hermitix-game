-- smoke test: 验证 FCEUX Lua 环境与 API
local OUT = "smoke_test.log"
local f = io.open(OUT, "w")
f:write("Lua OK\n")
f:write("emu=" .. tostring(emu) .. "\n")
f:write("ppu=" .. tostring(ppu) .. "\n")
f:write("memory=" .. tostring(memory) .. "\n")
f:write("rom=" .. tostring(rom) .. "\n")
f:write("FCEU=" .. tostring(FCEU) .. "\n")
f:close()
-- 跑 10 帧
for i=1,10 do emu.frameadvance() end
f = io.open(OUT, "a")
f:write("frameadvance OK\n")
-- 测试 ppu 读取
local ok, v = pcall(function() return ppu.readbyte(0) end)
f:write("ppu.readbyte(0): " .. tostring(v) .. " (ok=" .. tostring(ok) .. ")\n")
f:close()
os.exit(0)
