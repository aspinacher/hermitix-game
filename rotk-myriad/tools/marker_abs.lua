-- marker_abs.lua -- absolute path write test
local OUT = "D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump"
local f = io.open(OUT .. "/abs_marker.txt", "w")
if f == nil then
  local g = io.open("abs_fail.txt", "w")
  g:write("open nil")
  g:close()
else
  f:write("abs ok")
  f:close()
  local h = io.open("abs_ok.txt", "w")
  h:write("abs ok")
  h:close()
end