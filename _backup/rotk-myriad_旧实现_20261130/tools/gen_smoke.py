# -*- coding: utf-8 -*-
"""生成系统实玩冒烟（G3/G4）：DebugServer(127.0.0.1:7777) 驱动——标题→新游戏→徐州城→BFS 寻路→天工阁掌柜→菜单链→状态断言。
用法：python tools/gen_smoke.py（前置：游戏已窗口化启动；输出 tee 到 tools/_smoke_run.log）
"""
import json, socket, sys, time, os

PORT = 7777

class Dbg:
    def __init__(self, port):
        self.sock = socket.create_connection(("127.0.0.1", port), timeout=5)
        self.sock.settimeout(10)
        self.f = self.sock.makefile("rwb")

    def cmd(self, obj):
        self.f.write((json.dumps(obj, ensure_ascii=False) + "\n").encode("utf-8"))
        self.f.flush()
        line = self.f.readline().decode("utf-8", "replace").strip()
        if not line:
            raise RuntimeError("empty reply")
        return json.loads(line)

    def key(self, act, n=1, gap=0.35):
        for _ in range(n):
            self.cmd({"cmd": "key", "act": act})
            time.sleep(gap)

    def walk(self, act, steps=1):
        self.cmd({"cmd": "walk", "act": act, "steps": steps})

    def state(self):
        self.cmd({"cmd": "state", "path": "user://smoke_state.json"})
        return json.loads(self.fetch_user("smoke_state.json").decode("utf-8"))

    def shot(self, dest):
        self.cmd({"cmd": "screenshot", "path": "user://" + os.path.basename(dest)})
        return self.fetch_user(os.path.basename(dest), dest)

    def fetch_user(self, name, dest=None):
        src = os.path.join(os.environ["APPDATA"], "Godot", "app_userdata",
                           "\u4e09\u56fd\u6f14\u4e49\u00b7\u4e07\u76f8\u4e66", name)
        for _ in range(20):
            if os.path.exists(src):
                time.sleep(0.2)
                with open(src, "rb") as f:
                    data = f.read()
                if dest:
                    with open(dest, "wb") as f:
                        f.write(data)
                return data
            time.sleep(0.3)
        raise FileNotFoundError(src)

    def quit(self):
        try:
            self.cmd({"cmd": "quit"})
        except Exception:
            pass


def bfs_path(map_json, start, goal):
    from collections import deque
    rows = map_json["Tiles"]
    walk = set()
    for y in range(len(rows)):
        for x in range(len(rows[y])):
            if rows[y][x] in ".D":
                walk.add((x, y))
    q = deque([start])
    prev = {start: None}
    while q:
        c = q.popleft()
        if c == goal:
            break
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + dx, c[1] + dy)
            if n in walk and n not in prev:
                prev[n] = c
                q.append(n)
    if goal not in prev:
        return None
    path = []
    c = goal
    while prev[c] is not None:
        path.append((c[0] - prev[c][0], c[1] - prev[c][1]))
        c = prev[c]
    return list(reversed(path))


def main():
    log = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "_smoke_run.log"), "w", encoding="utf-8")
    def P(*a):
        s = " ".join(str(x) for x in a)
        log.write(s + "\n")
        log.flush()
        try:
            sys.stdout.write(s + "\n")
            sys.stdout.flush()
        except Exception:
            pass
    shots = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "gen"))
    d = Dbg(PORT)
    P("[1] title confirm -> NewGame")
    d.key("Confirm")
    time.sleep(9.0)                    # 序章三卡 3x2.4s 自动推进
    P("[2] burn intro/chapter messages")
    d.key("Confirm", 10, 0.6)
    s = None
    prev = None
    for _ in range(14):                # 等待：入徐州城且坐标连续两次读数稳定
        s = d.state()
        cur = (s.get("x"), s.get("y"))
        if s.get("map") == "xuzhou" and cur == prev:
            break
        prev = cur
        d.key("Confirm", 1, 0.3)
        time.sleep(0.5)
    P("[3] settled at", s.get("x"), s.get("y"))
    sx, sy = s.get("x"), s.get("y")
    repo = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
    mj = json.load(open(os.path.join(repo, "game", "data", "maps", "xuzhou.json"), encoding="utf-8"))
    path = bfs_path(mj, (sx, sy), (7, 3))
    assert path is not None, "BFS 无路至 (7,3)"
    P("   path steps:", len(path))
    cur = (sx, sy)
    for dx, dy in path:
        act = "Right" if dx == 1 else "Left" if dx == -1 else "Down" if dy == 1 else "Up"
        ok = False
        for _try in range(3):
            d.walk(act, 1)
            time.sleep(0.45)
            s = d.state()
            if (s.get("x"), s.get("y")) == (cur[0] + dx, cur[1] + dy):
                ok = True
                break
        assert ok, "step %s 卡住 at %s" % (act, cur)
        cur = (cur[0] + dx, cur[1] + dy)
    for _try in range(3):                # 右行一步到 (8,3)，面向右=掌柜 (9,3)
        d.walk("Right", 1)
        time.sleep(0.45)
        s = d.state()
        if (s.get("x"), s.get("y")) == (cur[0] + 1, cur[1]):
            cur = (cur[0] + 1, cur[1])
            break
    P("[4] facing shopkeeper from", cur)
    d.key("Confirm")                   # 面朝上交互 -> 天工阁
    time.sleep(1.4)
    d.shot(os.path.join(shots, "shot_gen_smoke_workshop_menu.png"))
    P("[5] workshop menu shot saved")
    d.key("Confirm")                   # 召募新将
    time.sleep(0.9)
    d.key("Down")
    d.key("Confirm")                   # 军师
    time.sleep(0.9)
    d.key("Confirm")                   # 寻常(T1)
    time.sleep(0.9)
    d.key("Confirm", 6, 0.5)           # 生成卡逐条推进
    d.key("Confirm")                   # 聘入队伍（0 金 -> 拒绝分支）
    time.sleep(0.9)
    d.key("Confirm", 3, 0.5)           # 掌柜文案回主菜单
    d.shot(os.path.join(shots, "shot_gen_smoke_workshop_after.png"))
    s = d.state()
    P("[6] final state:", json.dumps(s, ensure_ascii=False)[:300])
    assert s.get("party") and len(s["party"]) == 1, "0 金聘将应走拒绝分支（队伍仍 1 人）"
    assert s.get("gold") == 0, "金未动"
    P("SMOKE_OK party=1 gold=0 menu-chain driven via DebugServer")
    d.quit()


if __name__ == "__main__":
    main()
