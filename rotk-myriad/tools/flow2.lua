-- flow2.lua — 按用户指正流程: 标题→Start→登记记录→新记录→序章
-- 每步截图, 便于离线分析菜单布局
local OUT = "dump"
os.execute('mkdir "' .. OUT .. '" 2>nul')
local log = io.open(OUT .. "/flow2.log", "w")
local function logf(s) log:write(s.."\n"); log:flush() end
local seq = 0
local function snap(tag)
    seq = seq + 1
    local name = string.format("s%02d_%s", seq, tag)
    local shot = gui.gdscreenshot()
    local f = io.open(OUT .. "/" .. name .. ".gd", "wb"); f:write(shot); f:close()
    local d = ppu.readbyterange(0x0000, 0x2000)
    f = io.open(OUT .. "/" .. string.gsub(name, "s", "S", 1) .. ".chr", "wb"); f:write(d); f:close()
    logf("snap " .. name)
end
local function press(btn, hold, gap)
    joypad.set(1, {[btn]=true})
    for i=1,hold do emu.frameadvance() end
    joypad.set(1, {[btn]=false})
    for i=1,(gap or 20) do emu.frameadvance() end
end

-- 1. 标题等待
for i=1,600 do emu.frameadvance() end
snap("title")

-- 2. Start → 登记记录
press("start", 20, 150)
snap("record_menu")

-- 3. 记录菜单: 截图后按A(通常光标默认在第一项/新记录)
press("A", 15, 90)
snap("record_A1")

-- 4. 若仍有菜单: down+A 再确认
press("down", 12, 15)
press("A", 15, 90)
snap("record_downA")

-- 5. 可能出现确认框: A 确认
press("A", 15, 90)
snap("confirm1")

-- 6. 可能出现名字输入: Start 跳过默认名
press("start", 15, 90)
snap("name_done")

-- 7. 序章开始: A 连按 90 次, 每 15 次截图; 高亮场景自动多截
for k = 1, 6 do
    for j = 1, 15 do
        press("A", 18, 12)
    end
    snap("prologue_" .. k)
end

logf("DONE")
log:close()
emu.exit()
