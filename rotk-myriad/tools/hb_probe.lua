-- hb_probe.lua — gui.register 钩子是否触发
local OUT = "D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump"
local n = 0
local f = io.open(OUT .. "/hb.txt", "w")
f:write("registered"); f:close()
gui.register(function()
  n = n + 1
  if n % 100 == 0 then
    local g = io.open(OUT .. "/hb.txt", "a")
    g:write("\nhook fired n=" .. n); g:close()
  end
  if n >= 500 then
    local g = io.open(OUT .. "/hb.txt", "a")
    g:write("\nHOOK-ALIVE"); g:close()
  end
end)
