-- ipc_driver.lua — 交互式驱动: 每帧轮询 ipc_cmd.txt, 执行按键/截图/状态, 回写 ipc_ack.txt
-- 命令格式(每行一条):
--   KEY <btn> <frames>     按键(支持 up down left right A B start select)
--   WAIT <frames>          空转等待
--   SHOT <tag>             截图到 dump/i_<tag>.gd
--   STAT                   在 ack 里附加屏幕统计
--   QUIT                   退出模拟器
local OUT = "dump"
os.execute('mkdir "' .. OUT .. '" 2>nul')

local function screen_stat()
    local nb = 0
    for y = 0, 239, 12 do
        for x = 0, 255, 12 do
            local _, _, _, p = emu.getscreenpixel(x, y)
            if p ~= 15 then nb = nb + 1 end
        end
    end
    local d = ppu.readbyterange(0x0000, 0x2000)
    local s = 0
    for i = 1, #d, 7 do s = (s + string.byte(d, i) * i) % 0xFFFFFF end
    return nb, string.format("%06X", s)
end

local function shot(tag)
    local f = io.open(OUT .. "/i_" .. tag .. ".gd", "wb")
    f:write(gui.gdscreenshot())
    f:close()
end

local function press(btn, frames)
    joypad.set(1, {[btn]=true})
    for i=1,frames do emu.frameadvance() end
    joypad.set(1, {[btn]=false})
    for i=1,6 do emu.frameadvance() end
end

local function ack(text)
    local f = io.open("ipc_ack.txt", "w")
    f:write(text .. "\n")
    f:close()
end

ack("READY")

while true do
    emu.frameadvance()
    local cf = io.open("ipc_cmd.txt", "r")
    if cf then
        local cmds = cf:read("*a")
        cf:close()
        os.remove("ipc_cmd.txt")
        local out = {}
        for line in string.gmatch(cmds, "[^\r\n]+") do
            local op, a, b = string.match(line, "^(%S+)%s*(%S*)%s*(%S*)")
            if op == "KEY" then
                -- 注意: FCEUX joypad.set 按钮名区分大小写, A/B 必须大写, start/up 等小写
                local btnmap = {A="A", B="B", a="A", b="B",
                    up="up", down="down", left="left", right="right",
                    start="start", select="select"}
                press(btnmap[a] or a, tonumber(b) or 15)
                out[#out+1] = "KEY " .. a .. " ok"
            elseif op == "WAIT" then
                for i=1,tonumber(a) or 60 do emu.frameadvance() end
                out[#out+1] = "WAIT " .. a .. " ok"
            elseif op == "SHOT" then
                shot(a)
                out[#out+1] = "SHOT " .. a .. " ok"
            elseif op == "STAT" then
                local nb, cs = screen_stat()
                out[#out+1] = "STAT nb=" .. nb .. " chrsum=" .. cs
            elseif op == "QUIT" then
                ack(table.concat(out, "\n") .. "\nBYE")
                emu.exit()
                return
            end
        end
        ack(table.concat(out, "\n"))
    end
end
