-- capture_lean.lua v4 — 非重入模式：registerafter 帧回调驱动 + 最大速度
local OUT = "D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump"
local probe = io.open(OUT .. "/probe.txt", "w"); probe:write("v4 registerafter"); probe:close()

local function dump_nt(tag)
  local f = io.open(OUT .. "/nt_" .. tag .. ".bin", "wb")
  if f == nil then emu.message("DUMP-FAIL " .. tag); return end
  f:write(ppu.readbyterange(0x2000, 0x1000))
  f:write(ppu.readbyterange(0x2400, 0x1000))
  f:close()
  local c = io.open(OUT .. "/chr_" .. tag .. ".bin", "wb")
  c:write(ppu.readbyterange(0x0000, 0x2000)); c:close()
  local p = io.open(OUT .. "/pal_" .. tag .. ".bin", "wb")
  local pal = {}
  for i = 0, 31 do pal[#pal+1] = string.char(ppu.readbyte(0x3F00 + i) or 0) end
  p:write(table.concat(pal)); p:close()
  emu.message("DUMP-OK " .. tag)
end

emu.speedmode("maximum")

-- 阶段表：frames=帧数；pad=按压；pressCycle=每 N 帧按前 M 帧；dumpEvery=周期 dump；dump=结束 dump
local stages = {
  {frames=600},                                    -- 0 启动
  {frames=25, pad={start=true}},                    -- 1 Start
  {frames=90},                                      -- 2
  {frames=8320, pad={A=true}, pressCycle=26, pressHold=18, dumpEvery=1040}, -- 3 A 冲对话（320 次）
  {frames=14000, pad={down=true}, dumpEvery=2000}, -- 4 走出宫殿
  {frames=120, dump="after_palace"},                -- 5
  {frames=900, pad={down=true}},                    -- 6
  {frames=60, dump="walk_more"},                    -- 7
  {frames=900, pad={right=true}},                   -- 8
  {frames=60, dump="walk_right"},                   -- 9
}

local si, fi = 0, 0
emu.registerafter(function()
  if si >= #stages then emu.message("LEAN-DONE"); emu.exit(); return end
  local st = stages[si + 1]
  fi = fi + 1
  if st.pad then
    if st.pressCycle then
      local ph = fi % st.pressCycle
      if ph >= 1 and ph <= st.pressHold then joypad.set(1, st.pad) else joypad.set(1, {}) end
    else
      joypad.set(1, st.pad)
    end
  end
  if st.dumpEvery and fi % st.dumpEvery == 0 then dump_nt(string.format("s%d_f%05d", si, fi)) end
  if fi >= st.frames then
    if st.dump then dump_nt(st.dump) end
    joypad.set(1, {})
    si = si + 1; fi = 0
  end
end)
