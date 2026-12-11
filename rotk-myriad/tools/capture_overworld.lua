-- capture_overworld.lua v3 — 绝对路径输出 + 启动探针
local OUT = "D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump"
local seq = 0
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
  local s = io.open(OUT .. "/scroll_" .. tag .. ".txt", "w")
  s:write("frame=" .. emu.framecount()); s:close()
  emu.message("DUMP-OK " .. tag)
end

-- 启动探针：确认 io.open + 路径可用
local probe = io.open(OUT .. "/probe.txt", "w")
if probe == nil then emu.message("PROBE-FAIL"); emu.exit(); return end
probe:write("io ok at frame " .. emu.framecount()); probe:close()

for i = 1, 600 do emu.frameadvance() end
joypad.set(1, {start = true})
for i = 1, 30 do emu.frameadvance() end
joypad.set(1, {start = false})
for i = 1, 90 do emu.frameadvance() end
for k = 1, 320 do
  joypad.set(1, {A = true})
  for i = 1, 18 do emu.frameadvance() end
  joypad.set(1, {A = false})
  for i = 1, 8 do emu.frameadvance() end
end
joypad.set(1, {down = true})
for i = 1, 14000 do
  emu.frameadvance()
  if i % 2000 == 0 then
    seq = seq + 1
    dump_nt("walk_" .. string.format("%02d", seq))
  end
end
joypad.set(1, {down = false})
for i = 1, 120 do emu.frameadvance() end
dump_nt("after_palace")
joypad.set(1, {down = true})
for i = 1, 900 do emu.frameadvance() end
joypad.set(1, {down = false})
for i = 1, 60 do emu.frameadvance() end
dump_nt("walk_more")
joypad.set(1, {right = true})
for i = 1, 900 do emu.frameadvance() end
joypad.set(1, {right = false})
for i = 1, 60 do emu.frameadvance() end
dump_nt("walk_right")
emu.message("CAPTURE-DONE")
emu.exit()
