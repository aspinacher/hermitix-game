# -*- coding: utf-8 -*-
"""游戏调试 API 客户端：经本地 TCP(127.0.0.1:7777) 驱动游戏——不占用真实键盘。

用法:
  python tools/game_api.py key Confirm            # 注入一次确认
  python tools/game_api.py key Confirm --times 3  # 连按 3 次（间隔 0.8s）
  python tools/game_api.py shot shot1.png         # 截屏 → user://shot1.png
  python tools/game_api.py state                  # 导出状态 → user://state.json（打印）
  python tools/game_api.py wait 2                 # 等待 2 秒
  python tools/game_api.py script probe.txt       # 批量执行脚本（每行一条命令）
"""
import socket, json, sys, time

HOST, PORT = "127.0.0.1", 7777

def send(cmd):
    with socket.create_connection((HOST, PORT), timeout=5) as s:
        s.sendall((json.dumps(cmd, ensure_ascii=False) + "\n").encode("utf-8"))
        data = s.recv(4096).decode("utf-8").strip()
    return data

def main():
    args = sys.argv[1:]
    if not args:
        print(__doc__); return
    op = args[0]
    if op == "key":
        act = args[1]; times = int(args[args.index("--times") + 1]) if "--times" in args else 1
        for i in range(times):
            print(i + 1, send({"cmd": "key", "act": act})); time.sleep(0.8)
    elif op == "shot":
        print(send({"cmd": "screenshot", "path": "user://" + args[1]}))
    elif op == "state":
        print(send({"cmd": "state", "path": "user://state.json"}))
    elif op == "quit":
        print(send({"cmd": "quit"}))
    elif op == "wait":
        time.sleep(float(args[1])); print("waited", args[1])
    elif op == "script":
        with open(args[1], encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if not line or line.startswith("#"): continue
                parts = line.split()
                print(">", line)
                if parts[0] == "key": print(" ", send({"cmd": "key", "act": parts[1]}))
                elif parts[0] == "shot": print(" ", send({"cmd": "screenshot", "path": "user://" + parts[1]}))
                elif parts[0] == "state": print(" ", send({"cmd": "state", "path": "user://state.json"}))
                elif parts[0] == "wait": time.sleep(float(parts[1]))
    else:
        print("未知操作:", op)

if __name__ == "__main__":
    main()
