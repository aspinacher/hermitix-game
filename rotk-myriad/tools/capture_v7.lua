-- capture_v7.lua -- 复刻旧 Mesen 验证启动链（A 6帧/55帧周期）+ 南行 interleave
local OUT = "D:/WorkSpace/hermitix-game/rotk-myriad/tools/overworld_dump"
local probe = io.open(OUT .. "/probe.txt", "w"); probe:write("v7"); probe:close()
local n = 0
local function dump_nt(tag)
  local f = io.open(OUT .. "/nt_" .. tag .. ".bin", "wb")
  if f == nil then return end
  f:write(ppu.readbyterange(0x2000, 0x1000)); f:write(ppu.readbyterange(0x2400, 0x1000)); f:close()
  local c = io.open(OUT .. "/chr_" .. tag .. ".bin", "wb")
  c:write(ppu.readbyterange(0x0000, 0x2000)); c:close()
  local p = io.open(OUT .. "/pal_" .. tag .. ".bin", "wb")
  local pal = {}
  for i = 0, 31 do pal[#pal+1] = string.char(ppu.readbyte(0x3F00 + i) or 0) end
  p:write(table.concat(pal)); p:close()
  local s = io.open(OUT .. "/frame_" .. tag .. ".txt", "w"); s:write(tostring(n)); s:close()
end

local function tap(key, frames)
  joypad.set(1, {[key] = true})
  for i = 1, frames do n = n + 1; emu.frameadvance() end
  joypad.set(1, {})
end
local function idle(frames)
  for i = 1, frames do n = n + 1; emu.frameadvance() end
end

-- 1) 启动 + Start
idle(600)
tap("start", 25)
idle(90)

-- 2) A 6帧 / 55帧周期 × 130（旧链 7200 帧）
for k = 1, 130 do
  tap("A", 6)
  idle(49)
end
dump_nt("after_intro")

-- 3) Start 确认（名字输入界面）
tap("start", 20)
idle(60)
dump_nt("after_name")

-- 4) 南行 + A 应答对话 interleave × 300 周期（A6 + Down49）
for k = 1, 300 do
  tap("A", 6)
  tap("down", 49)
  if n % 2000 < 55 then dump_nt(string.format("s%d_%05d", k, n)) end
end
dump_nt("south_end")

-- 5) 再向东走一段（出宫后市区/大地图）
for k = 1, 60 do
  tap("A", 6)
  tap("right", 49)
end
dump_nt("east_end")
local lg = io.open(OUT .. "/done.txt", "w"); lg:write("v7 done n=" .. n); lg:close()
emu.exit()