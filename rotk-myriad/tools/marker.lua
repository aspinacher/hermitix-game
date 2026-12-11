-- marker.lua — 唯一标记（防陈旧文件误导）
local n = "marker_" .. tostring(os.time()) .. ".txt"
local f = io.open(n, "w")
f:write("attached at " .. tostring(os.clock()))
f:close()