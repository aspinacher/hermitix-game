-- bisect.lua -- rel + abs writes in one script
local a = io.open("bisect_rel.txt", "w")
if a then a:write("rel"); a:close() end
local b = io.open("D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump/bisect_abs.txt", "w")
if b then b:write("abs"); b:close() end