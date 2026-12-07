"""QA 驱动：通过 Godot 调试服务（127.0.0.1:7777）自动走位、按键、导出状态。
用途：把「玩家实测」类验收转成可重复的脚本化实测（CL-213）。
用法：python qa_drive.py <scenario>
  a2 = 关羽跑入演出（宫殿 (14,50)）
  a3 = 张飞跑入演出（市区 (16,11)）
"""
import json
import os
import socket
import sys
import time

HOST, PORT = "127.0.0.1", 7777
USER_DIR = os.path.join(os.environ.get("APPDATA", ""), "Godot", "app_userdata", "三国演义·万象书")
TILE_FRAMES = 9   # rules.json map.moveTime=0.15s ≈ 9 帧/格（60fps）


class Dbg:
    def __init__(self, host=HOST, port=PORT):
        self.s = socket.create_connection((host, port), timeout=10)
        self.f = self.s.makefile("rwb")

    def cmd(self, **kw):
        self.f.write((json.dumps(kw) + "\n").encode("utf-8"))
        self.f.flush()
        return self.f.readline().decode("utf-8", "replace").strip()

    def state(self, timeout=6.0):
        p = os.path.join(USER_DIR, "qa_state.json")
        if os.path.exists(p):
            os.remove(p)
        self.cmd(cmd="state", path="user://qa_state.json")
        t0 = time.time()
        while time.time() - t0 < timeout:
            if os.path.exists(p):
                try:
                    with open(p, "r", encoding="utf-8") as fh:
                        return json.load(fh)
                except Exception:
                    pass
            time.sleep(0.05)
        return {}

    def key(self, act, n=1, gap=0.18):
        for _ in range(n):
            self.cmd(cmd="key", act=act)
            time.sleep(gap)

    def walk(self, act, frames=TILE_FRAMES):
        self.cmd(cmd="walk", act=act, steps=frames)

    def flush(self):
        """丢弃残留保持按键（避免残留方向键被菜单当成上下选择）。"""
        self.cmd(cmd="flush")
        time.sleep(0.05)

    def entermap(self, map_id, x=-1, y=-1):
        self.cmd(cmd="entermap", map=map_id, x=x, y=y)
        time.sleep(0.8)
        self.dismiss()

    def flag(self, name):
        self.cmd(cmd="flag", name=name)
        time.sleep(0.1)

    def dismiss(self, max_press=30, gap=0.3):
        """有模态 UI 时按确认键推进（消息框翻页 / 菜单取默认项=是）。"""
        self.flush()
        st = self.state()
        for _ in range(max_press):
            if not st.get("uiBlocked"):
                return st
            self.key("Confirm", 1, gap)
            st = self.state()
        return st

    def close(self):
        try:
            self.s.close()
        except Exception:
            pass


def wait_port(timeout=60):
    t0 = time.time()
    while time.time() - t0 < timeout:
        try:
            s = socket.create_connection((HOST, PORT), timeout=2)
            s.close()
            return True
        except Exception:
            time.sleep(0.5)
    return False


def report(tag, st):
    print("[%s] map=%s pos=(%s,%s) party=%s flags=%s uiBlocked=%s" % (
        tag, st.get("map"), st.get("x"), st.get("y"), st.get("party"), st.get("flags"), st.get("uiBlocked")),
        flush=True)


def walk_until(d, act, pred, max_iters=200):
    """逐格走位：每轮只按 1 格帧数，位置变化后立即丢弃残留输入。"""
    st = d.state()
    for _ in range(max_iters):
        if pred(st):
            return st
        if st.get("uiBlocked"):
            st = d.dismiss()
            continue
        pos0 = (st.get("x"), st.get("y"))
        d.walk(act, TILE_FRAMES)
        t0 = time.time()
        while time.time() - t0 < 1.2:
            time.sleep(0.1)
            st = d.state()
            if st.get("uiBlocked"):
                break
            if (st.get("x"), st.get("y")) != pos0:
                break
        d.flush()
    return st


def walk_path(d, moves):
    """按 (方向, 格数) 序列走位；每格后丢弃残留输入。"""
    st = d.state()
    for act, tiles in moves:
        for _ in range(tiles):
            pos0 = (st.get("x"), st.get("y"))
            d.walk(act, TILE_FRAMES)
            t0 = time.time()
            while time.time() - t0 < 1.2:
                time.sleep(0.1)
                st = d.state()
                if st.get("uiBlocked"):
                    st = d.dismiss()
                    break
                if (st.get("x"), st.get("y")) != pos0:
                    break
            d.flush()
    return st


def wait_join(d, name, timeout=25):
    """等待入队：持续处理模态（是否框取默认=是）。"""
    t0 = time.time()
    st = d.state()
    while time.time() - t0 < timeout:
        if any(name in n for n in st.get("party", [])):
            return st
        st = d.dismiss(gap=0.35)
        time.sleep(0.25)
    return st


def scenario_a2(d):
    print("[A2] 进入宫殿", flush=True)
    d.entermap("xuzhou_palace", 14, 13)
    report("A2", d.state())
    print("[A2] 北上触发御前对话", flush=True)
    st = walk_until(d, "Up", lambda s: s.get("y") == 12, max_iters=10)
    report("A2", st)
    d.dismiss()
    print("[A2] 南下走向 (14,50)", flush=True)
    st = walk_until(d, "Down",
                    lambda s: s.get("y", 0) >= 50 or "palaceGuanYuRunIn" in s.get("flags", []),
                    max_iters=120)
    report("A2", st)
    time.sleep(1.0)
    st = wait_join(d, "关羽")
    report("A2", st)
    ok = "palaceGuanYuRunIn" in st.get("flags", []) and any("关羽" in n for n in st.get("party", []))
    print("[A2] RESULT " + ("PASS" if ok else "FAIL"), flush=True)
    return ok


def scenario_a3(d):
    print("[A3] 进入市区", flush=True)
    d.entermap("xuzhou", 16, 13)
    d.flag("joinGuanYu")
    report("A3", d.state())
    print("[A3] 南下走向 (16,11)", flush=True)
    # (16,12) 有布阵 NPC 占位 → 绕行：右 1 → 上 2 → 左 1 至 (16,11) 触发张飞跑入
    st = walk_path(d, [("Right", 1), ("Up", 2), ("Left", 1)])
    report("A3", st)
    time.sleep(1.0)
    st = wait_join(d, "张飞")
    report("A3", st)
    ok = "cityZhangFeiRunIn" in st.get("flags", []) and any("张飞" in n for n in st.get("party", []))
    print("[A3] RESULT " + ("PASS" if ok else "FAIL"), flush=True)
    return ok


def main():
    if not wait_port():
        print("[QA] 调试端口 7777 未就绪", flush=True)
        return 2
    d = Dbg()
    try:
        sc = sys.argv[1] if len(sys.argv) > 1 else "a2"
        if sc == "a2":
            return 0 if scenario_a2(d) else 1
        if sc == "a3":
            return 0 if scenario_a3(d) else 1
        print("[QA] 未知场景 " + sc, flush=True)
        return 2
    finally:
        d.close()


if __name__ == "__main__":
    sys.exit(main())
