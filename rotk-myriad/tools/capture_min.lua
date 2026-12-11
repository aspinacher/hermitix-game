-- capture_min.lua — 最小验证：附着 + frameadvance + dump + exit
local OUT = "D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump"
local probe = io.open(OUT .. "/probe.txt", "w")
probe:write("min start")
probe:close()

local function dump_nt(tag)
  local f = io.open(OUT .. "/nt_" .. tag .. ".bin", "wb")
  f:write(ppu.readbyterange(0x2000, 0x1000))
  f:write(ppu.readbyterange(0x2400, 0x1000))
  f:close()
  local c = io.open(OUT .. "/chr_" .. tag .. ".bin", "wb")
  c:write(ppu.readbyterange(0x0000, 0x2000))
  c:close()
end

for i = 1, 600 do
  emu.frameadvance()
end
dump_nt("boot600")
local lg = io.open(OUT .. "/done.txt", "w")
lg:write("min done")
lg:close()
emu.exit()