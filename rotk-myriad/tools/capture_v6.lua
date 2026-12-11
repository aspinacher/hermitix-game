-- capture_v6.lua — 协程包装 frameadvance（GUI Start 安全）
local OUT = "D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump"
local probe = io.open(OUT .. "/probe.txt", "w"); probe:write("v6 coroutine"); probe:close()

local function dump_nt(tag)
  local f = io.open(OUT .. "/nt_" .. tag .. ".bin", "wb")
  if f == nil then return end
  f:write(ppu.readbyterange(0x2000, 0x1000))
  f:write(ppu.readbyterange(0x2400, 0x1000))
  f:close()
  local c = io.open(OUT .. "/chr_" .. tag .. ".bin", "wb")
  c:write(ppu.readbyterange(0x0000, 0x2000)); c:close()
  local p = io.open(OUT .. "/pal_" .. tag .. ".bin", "wb")
  local pal = {}
  for i = 0, 31 do pal[#pal+1] = string.char(ppu.readbyte(0x3F00 + i) or 0) end
  p:write(table.concat(pal)); p:close()
end

local stages = {
  {frames=600, dump="boot600"},
  {frames=25, pad={start=true}},
  {frames=90},
  {frames=8320, pad={A=true}, cyc=26, hold=18, every=1040},
  {frames=14000, pad={down=true}, every=2000},
  {frames=120, dump="after_palace"},
  {frames=900, pad={down=true}},
  {frames=60, dump="walk_more"},
  {frames=900, pad={right=true}},
  {frames=60, dump="walk_right"},
}

local co = coroutine.create(function()
  local ok, err = pcall(function()
    emu.speedmode("maximum")
    for si, st in ipairs(stages) do
      local fi = 0
      while fi < st.frames do
        fi = fi + 1
        if st.pad then
          if st.cyc then
            local ph = fi % st.cyc
            if ph >= 1 and ph <= st.hold then joypad.set(1, st.pad) else joypad.set(1, {}) end
          else
            joypad.set(1, st.pad)
          end
        end
        emu.frameadvance()
        if st.every and fi % st.every == 0 then dump_nt(string.format("s%d_f%05d", si, fi)) end
      end
      joypad.set(1, {})
      if st.dump then dump_nt(st.dump) end
    end
  end)
  local lg = io.open(OUT .. "/done.txt", "w")
  lg:write("ok=" .. tostring(ok) .. " err=" .. tostring(err)); lg:close()
  emu.exit()
end)

gui.register(function()
  if coroutine.status(co) ~= "dead" then
    local ok, err = coroutine.resume(co)
    if not ok then
      local lg = io.open(OUT .. "/coerr.txt", "w")
      lg:write(tostring(err)); lg:close()
    end
  end
end)
