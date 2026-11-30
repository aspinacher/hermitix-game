# -*- coding: utf-8 -*-
"""libretro 常驻探索服务（复刻机制 M1 交互工具，2026-11-21）。

无头模拟器常驻后台，通过 TCP JSON 协议交互探索游戏：
  启动: python libretro_live.py <core.dll> <rom.nes> [--port 62117] [--load-state f]
        [--shots-dir dir]
  指令(每连接一条, 4字节大端长度+JSON):
    {"cmd":"keys","buttons":["RIGHT"],"hold":2,"repeat":6,"gap":12}
    {"cmd":"run","frames":120}         静默推进 N 帧
    {"cmd":"shot"}                     导出当前帧 PNG, 返回路径+帧号
    {"cmd":"auto","every":N}           周期截图开(每 N 帧一张); every=0 关(按需)
    {"cmd":"ram"}                      返回 2KB CPU WRAM(hex)
    {"cmd":"save","file":path}         落 savestate
    {"cmd":"load","file":path}         读 savestate
    {"cmd":"quit"}                     退出服务
  帧号从启动/续跑点起累计, 每个响应都带 frame。
"""
import ctypes, sys, json, socket, struct, os
from pathlib import Path

try:
    sys.stdout.reconfigure(encoding='utf-8')
except Exception:
    pass

JOYPAD = {'B': 0, 'Y': 1, 'SELECT': 2, 'START': 3, 'UP': 4, 'DOWN': 5, 'LEFT': 6, 'RIGHT': 7, 'A': 8, 'X': 9, 'L': 10, 'R': 11}
REV = {v: k for k, v in JOYPAD.items()}

fb = {'px': None, 'w': 0, 'h': 0}
live = {'frame': 0, 'buttons': set(), 'held': 0}
cfg = {'shots_dir': 'D:/workspace/hermitix-game/.rom-research/live', 'auto_every': 0, 'auto_last': 0}

ENV = ctypes.CFUNCTYPE(ctypes.c_bool, ctypes.c_uint, ctypes.c_void_p)
VIDEO = ctypes.CFUNCTYPE(None, ctypes.c_void_p, ctypes.c_uint, ctypes.c_uint, ctypes.c_size_t)
POLL = ctypes.CFUNCTYPE(None)
STATE = ctypes.CFUNCTYPE(ctypes.c_int16, ctypes.c_uint, ctypes.c_uint, ctypes.c_uint, ctypes.c_uint)
AUDIO = ctypes.CFUNCTYPE(None)
AUDIOB = ctypes.CFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p, ctypes.c_size_t)

SYS_DIR = ctypes.c_char_p(b'D:/workspace/hermitix-game/rotk-myriad/tools/vendor/system/')

def cb_env(cmd, data):
    if cmd in (9, 10, 30):
        cast = ctypes.cast(data, ctypes.POINTER(ctypes.c_char_p))
        cast[0] = SYS_DIR
        return True
    if cmd == 51:
        cast = ctypes.cast(data, ctypes.POINTER(ctypes.c_bool))
        cast[0] = False
        return True
    if cmd in (26, 37, 38):
        return True
    return False

def video_cb(data, w, h, pitch):
    fb['w'], fb['h'] = w, h
    if data:
        fb['px'] = ctypes.string_at(data, min(pitch * h, 256 * 240 * 4))

def poll_cb():
    if live['held'] > 0:
        live['held'] -= 1
        if live['held'] == 0:
            live['buttons'].clear()

def state_cb(port, device, index, bid):
    name = REV.get(bid, str(bid))
    if name in live['buttons'] and live['held'] > 0:
        return 1
    return 0

def save_shot():
    from PIL import Image
    fn = 'shot_%06d.png' % live['frame']
    p = os.path.join(cfg['shots_dir'], fn)
    if not fb['px']:
        return None
    im = Image.new('RGB', (256, 240))
    px = im.load()
    d = fb['px']
    for y in range(240):
        for x in range(256):
            o = (y * 256 + x) * 2
            v = d[o] | (d[o + 1] << 8)
            px[x, y] = (((v >> 10) & 31) * 8, ((v >> 5) & 31) * 8, (v & 31) * 8)
    im.save(p)
    return p

def step(core, n=1):
    for _ in range(n):
        core.retro_run()
        live['frame'] += 1
        if cfg['auto_every'] > 0 and live['frame'] - cfg['auto_last'] >= cfg['auto_every']:
            cfg['auto_last'] = live['frame']
            save_shot()

def main():
    core_path, rom_path = sys.argv[1], sys.argv[2]
    port = 62117
    load_state = None
    a = 3
    while a < len(sys.argv):
        if sys.argv[a] == '--port':
            port = int(sys.argv[a + 1]); a += 2
        elif sys.argv[a] == '--load-state':
            load_state = sys.argv[a + 1]; a += 2
        elif sys.argv[a] == '--shots-dir':
            cfg['shots_dir'] = sys.argv[a + 1]; a += 2
        else:
            a += 1
    os.makedirs(cfg['shots_dir'], exist_ok=True)
    core = ctypes.CDLL(core_path)
    core.retro_set_environment.argtypes = [ENV]
    core.retro_set_video_refresh.argtypes = [VIDEO]
    core.retro_set_input_poll.argtypes = [POLL]
    core.retro_set_input_state.argtypes = [STATE]
    core.retro_set_audio_sample.argtypes = [AUDIO]
    core.retro_set_audio_sample_batch.argtypes = [AUDIOB]
    core.retro_init.restype = None
    core.retro_run.restype = None
    core.retro_load_game.restype = ctypes.c_bool
    core.retro_get_memory_data.restype = ctypes.c_void_p
    core.retro_get_memory_size.argtypes = [ctypes.c_uint]
    core.retro_get_memory_size.restype = ctypes.c_size_t
    core.retro_serialize_size.restype = ctypes.c_size_t
    core.retro_serialize.argtypes = [ctypes.c_void_p, ctypes.c_size_t]
    core.retro_serialize.restype = ctypes.c_bool
    core.retro_unserialize.argtypes = [ctypes.c_void_p, ctypes.c_size_t]
    core.retro_unserialize.restype = ctypes.c_bool
    keep = {
        'env': ENV(cb_env), 'video': VIDEO(video_cb), 'poll': POLL(poll_cb),
        'state': STATE(state_cb), 'audio': AUDIO(lambda *x: None),
        'audiob': AUDIOB(lambda *x: 0),
    }
    core.retro_set_environment(keep['env'])
    core.retro_set_video_refresh(keep['video'])
    core.retro_set_input_poll(keep['poll'])
    core.retro_set_input_state(keep['state'])
    core.retro_set_audio_sample(keep['audio'])
    core.retro_set_audio_sample_batch(keep['audiob'])
    core.retro_init()
    data = Path(rom_path).read_bytes()
    buf = ctypes.create_string_buffer(data, len(data))
    class GameInfo(ctypes.Structure):
        _fields_ = [('path', ctypes.c_char_p), ('data', ctypes.c_void_p), ('size', ctypes.c_size_t), ('meta', ctypes.c_char_p)]
    gi = GameInfo(str(rom_path).encode('utf-8'), ctypes.cast(buf, ctypes.c_void_p), len(data), None)
    if not core.retro_load_game(ctypes.byref(gi)):
        print('load_game failed')
        return 3
    if load_state:
        blob = Path(load_state).read_bytes()
        sb = ctypes.create_string_buffer(blob, len(blob))
        ok = core.retro_unserialize(ctypes.cast(sb, ctypes.c_void_p), len(blob))
        print('load_state %s (%dB) ok=%s' % (load_state, len(blob), ok))
    srv = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    srv.bind(('127.0.0.1', port))
    srv.listen(4)
    print('READY port=%d frame=%d shots=%s' % (port, live['frame'], cfg['shots_dir']), flush=True)
    def respond(conn, obj):
        raw = json.dumps(obj, ensure_ascii=False).encode('utf-8')
        conn.sendall(struct.pack('>I', len(raw)) + raw)
    while True:
        conn, _ = srv.accept()
        try:
            hdr = b''
            while len(hdr) < 4:
                hdr += conn.recv(4 - len(hdr))
            (n,) = struct.unpack('>I', hdr)
            payload = b''
            while len(payload) < n:
                payload += conn.recv(n - len(payload))
            req = json.loads(payload.decode('utf-8'))
            cmd = req.get('cmd')
            if cmd == 'keys':
                btns = [b for b in req.get('buttons', []) if b in JOYPAD]
                hold = int(req.get('hold', 6))
                rep = int(req.get('repeat', 1))
                gap = int(req.get('gap', 12))
                for i in range(rep):
                    live['buttons'] = set(btns)
                    live['held'] = hold
                    step(core, hold)
                    live['buttons'].clear()
                    if i < rep - 1:
                        step(core, gap)
                respond(conn, {'ok': True, 'frame': live['frame'], 'pressed': btns, 'repeat': rep})
            elif cmd == 'run':
                n2 = int(req.get('frames', 60))
                step(core, n2)
                respond(conn, {'ok': True, 'frame': live['frame'], 'ran': n2})
            elif cmd == 'shot':
                live['buttons'].clear(); live['held'] = 0
                p = save_shot()
                if p:
                    respond(conn, {'ok': True, 'frame': live['frame'], 'file': p})
                else:
                    respond(conn, {'ok': False, 'err': 'no framebuffer yet', 'frame': live['frame']})
            elif cmd == 'auto':
                cfg['auto_every'] = int(req.get('every', 0))
                cfg['auto_last'] = live['frame']
                respond(conn, {'ok': True, 'frame': live['frame'], 'auto_every': cfg['auto_every']})
            elif cmd == 'ram':
                ptr = core.retro_get_memory_data(2)
                sz = core.retro_get_memory_size(2)
                raw = ctypes.string_at(ptr, sz) if ptr and sz else b''
                respond(conn, {'ok': True, 'frame': live['frame'], 'ram_hex': raw.hex()})
            elif cmd == 'save':
                ssz = core.retro_serialize_size()
                sb = ctypes.create_string_buffer(ssz)
                ok = core.retro_serialize(ctypes.cast(sb, ctypes.c_void_p), ssz)
                if ok:
                    Path(req['file']).write_bytes(sb.raw)
                respond(conn, {'ok': bool(ok), 'file': req.get('file'), 'bytes': ssz, 'frame': live['frame']})
            elif cmd == 'load':
                blob = Path(req['file']).read_bytes()
                sb = ctypes.create_string_buffer(blob, len(blob))
                ok = core.retro_unserialize(ctypes.cast(sb, ctypes.c_void_p), len(blob))
                respond(conn, {'ok': bool(ok), 'frame': live['frame'], 'bytes': len(blob)})
            elif cmd == 'quit':
                respond(conn, {'ok': True, 'bye': True, 'frame': live['frame']})
                conn.close()
                return 0
            else:
                respond(conn, {'ok': False, 'err': 'unknown cmd %s' % cmd})
        except Exception as ex:
            try:
                respond(conn, {'ok': False, 'err': repr(ex)})
            except Exception:
                pass
        finally:
            try:
                conn.close()
            except Exception:
                pass

if __name__ == '__main__':
    sys.exit(main())
