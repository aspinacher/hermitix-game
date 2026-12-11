-- final_probe.lua -- write which-arg marker
local which = "unknown"
for i = 1, #arg do
  if arg[i] then which = which .. ' ' .. tostring(arg[i]) end
end
local f = io.open("final_marker.txt", "w")
f:write("ran; arg=" .. which)
f:close()
local g = io.open("D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump/final_abs.txt", "w")
if g then g:write("abs ok"); g:close() end