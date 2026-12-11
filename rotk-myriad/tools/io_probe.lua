-- io 路径能力探针
local r1 = io.open("probe_cwd.txt", "w")
if r1 then r1:write("ok"); r1:close() end
local r2 = io.open("overworld_dump/probe_sub.txt", "w")
if r2 then r2:write("ok"); r2:close() end
local r3 = io.open("D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump/probe_abs.txt", "w")
if r3 then r3:write("ok"); r3:close() end
emu.exit()
