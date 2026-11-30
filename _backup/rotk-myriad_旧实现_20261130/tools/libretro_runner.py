# -*- coding: utf-8 -*-
"""libretro headless runner（复刻机制 M1 核心工具，2026-11-21）。
用 ctypes 直接驱动 mesen_libretro.dll：无头逐帧执行 + 读 CPU RAM + 捕获 framebuffer + 喂输入序列。
用法:
  python libretro_runner.py <core.dll> <rom.nes> [frames=600] [--script input.json] [--out dir]
  续跑（2026-11-21）: [--save-state file --state-at frame] 在第 frame 帧落 savestate;
  [--load-state file] 从 savestate 直接续跑, 帧计数归零, 输入脚本帧号相对续跑点
"""
import ctypes, sys, json, struct, os
from pathlib import Path

try:
    sys.stdout.reconfigure(encoding='utf-8')
except Exception:
    pass

VID = 0
SYS_DIR = ctypes.c_char_p(b'D:/workspace/hermitix-game/rotk-myriad/tools/vendor/system/')
SAVE_DIR = ctypes.c_char_p(b'D:/workspace/hermitix-game/rotk-myriad/tools/vendor/system/')

def cb_env(cmd, data):
    """libretro 环境回调：cmd 编号见 libretro.h"""
    if cmd == 9 or cmd == 10 or cmd == 30:   # GET_SYSTEM_DIRECTORY / GET_SAVE_DIRECTORY / GET_CORE_ASSETS_DIRECTORY
        # data 为 char**：把目录路径指针写进去
        cast = ctypes.cast(data, ctypes.POINTER(ctypes.c_char_p))
        cast[0] = SYS_DIR
        return True
    if cmd == 2:    # SET_PIXEL_FORMAT：data 指向 enum，XRGB8888=1
        global VID
        VID = ctypes.cast(data, ctypes.POINTER(ctypes.c_uint))[0]
        return True
    if cmd == 15:   # GET_VARIABLE：data 为 retro_variable*
        return False
    if cmd == 17:   # GET_LOG_INTERFACE
        return False
    if cmd == 26:   # SET_SUPPORT_NO_GAME
        return True
    if cmd == 37 or cmd == 38:  # SET_GEOMETRY/SET_SYSTEM_AV_INFO 由核心通过 video 回调
        return True
    if cmd == 51:   # GET_VARIABLE_UPDATE
        cast = ctypes.cast(data, ctypes.POINTER(ctypes.c_bool))
        cast[0] = False
        return True
    return False
ENV = ctypes.CFUNCTYPE(ctypes.c_bool, ctypes.c_uint, ctypes.c_void_p)
VIDEO = ctypes.CFUNCTYPE(None, ctypes.c_void_p, ctypes.c_uint, ctypes.c_uint, ctypes.c_size_t)
POLL = ctypes.CFUNCTYPE(None)
STATE = ctypes.CFUNCTYPE(ctypes.c_int16, ctypes.c_uint, ctypes.c_uint, ctypes.c_uint, ctypes.c_uint)
AUDIO = ctypes.CFUNCTYPE(None)
AUDIOBATCH = ctypes.CFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p, ctypes.c_size_t)

fb = {'w': 0, 'h': 0, 'px': None}
fb_lock = {'n': 0}
def video_cb(data, w, h, pitch):
    fb['w'], fb['h'] = w, h
    fb['n'] = fb_lock['n']
    fb_lock['n'] += 1
    if data:
        size = pitch * h
        fb['px'] = ctypes.string_at(data, min(size, 256 * 240 * 4 * 4))

_input = {'frame': -1, 'script': []}
_diag = {'poll': 0, 'state': 0}
def poll_cb():
    _diag['poll'] += 1   # 诊断：核心是否调用前端 poll
STATE_PORT_HOLD = {}
def state_cb(port, device, index, id):
    _diag['state'] += 1
    try:
        _input.setdefault('tuples', set()).add((int(port), int(device), int(index), int(id)))
    except Exception:
        pass
    if not _input.get('dumped'):
        _input['dumped'] = True
        emu_log('state_cb 四元组集合: ' + repr(sorted({(int(p2), int(d2), int(i2), int(j2)) for (p2, d2, i2, j2) in _input.get('tuples', set())})))
    btn = JOYPAD_REV.get(id, str(id))
    for s in _input['script']:
        f0 = s.get('frame')
        hold = s.get('hold', 6)
        if f0 is not None and f0 <= _input['frame'] < f0 + hold:
            keys = s.get('inputs', {}).get(str(port), [])
            if btn in keys:
                if not _input.get('hitOnce'):
                    _input['hitOnce'] = True
                    emu_log('输入命中: frame=%d btn=%s port=%d' % (_input['frame'], btn, port))
                return 1
    return 0
def emu_log(msg):
    try:
        print(msg)
    except Exception:
        pass

JOYPAD = {'B': 0, 'Y': 1, 'SELECT': 2, 'START': 3, 'UP': 4, 'DOWN': 5, 'LEFT': 6, 'RIGHT': 7, 'A': 8, 'X': 9, 'L': 10, 'R': 11}
JOYPAD_REV = {v: k for k, v in JOYPAD.items()}   # id(数字) → 名字

def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    core_path, rom_path = sys.argv[1], sys.argv[2]
    frames = 600
    out_dir = '.'
    script = []
    state_at = None
    save_state = None
    load_state = None
    shot_every = 60
    a = 3
    while a < len(sys.argv):
        if sys.argv[a] == '--out':
            out_dir = sys.argv[a + 1]; a += 2
        elif sys.argv[a] == '--script':
            script = json.loads(Path(sys.argv[a + 1]).read_text(encoding='utf-8')); a += 2
        elif sys.argv[a] == '--save-state':
            save_state = sys.argv[a + 1]; a += 2
        elif sys.argv[a] == '--state-at':
            state_at = int(sys.argv[a + 1]); a += 2
        elif sys.argv[a] == '--load-state':
            load_state = sys.argv[a + 1]; a += 2
        elif sys.argv[a] == '--shot-every':
            shot_every = int(sys.argv[a + 1]); a += 2
        else:
            frames = int(sys.argv[a]); a += 1
    _input['script'] = script
    out_dir = os.path.abspath(out_dir)
    os.makedirs(out_dir, exist_ok=True)
    print('输出目录(绝对): ' + out_dir)

    core = ctypes.CDLL(core_path)
    # 导出函数签名
    core.retro_set_environment.argtypes = [ENV]
    core.retro_set_video_refresh.argtypes = [VIDEO]
    core.retro_set_input_poll.argtypes = [POLL]
    core.retro_set_input_state.argtypes = [STATE]
    core.retro_set_audio_sample.argtypes = [AUDIO]
    core.retro_set_audio_sample_batch.argtypes = [AUDIOBATCH]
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
    global _KEEP
    _KEEP = {
        'env': ENV(cb_env),
        'video': VIDEO(video_cb),
        'poll': POLL(poll_cb),
        'state': STATE(state_cb),
        'audio': AUDIO(lambda *a: None),
        'audiob': AUDIOBATCH(lambda *a: 0),
    }
    core.retro_set_environment(_KEEP['env'])
    core.retro_set_video_refresh(_KEEP['video'])
    core.retro_set_input_poll(_KEEP['poll'])
    core.retro_set_input_state(_KEEP['state'])
    core.retro_set_audio_sample(_KEEP['audio'])
    core.retro_set_audio_sample_batch(_KEEP['audiob'])
    core.retro_init()

    data = Path(rom_path).read_bytes()
    game = ctypes.create_string_buffer(data, len(data))
    # retro_game_info {path, data, size, meta}
    class GameInfo(ctypes.Structure):
        _fields_ = [('path', ctypes.c_char_p), ('data', ctypes.c_void_p), ('size', ctypes.c_size_t), ('meta', ctypes.c_char_p)]
    gi = GameInfo(str(rom_path).encode('utf-8'), ctypes.cast(game, ctypes.c_void_p), len(data), None)
    ok = core.retro_load_game(ctypes.byref(gi))
    print('load_game =', ok)
    if not ok:
        return 3
    # 查询 RAM 段大小
    for mid in range(0, 8):
        try:
            sz = core.retro_get_memory_size(mid)
            ptr = core.retro_get_memory_data(mid)
            if sz and ptr:
                raw = ctypes.string_at(ptr, min(sz, 64))
                nz = sum(1 for b in raw if b)
                print('mem[%d] size=%d ptr=0x%X 非零(前64B)=%d' % (mid, sz, ptr, nz))
        except Exception as e:
            pass
    # 续跑：从 savestate 恢复（帧计数归零，输入脚本帧号相对续跑点）
    if load_state:
        blob = Path(load_state).read_bytes()
        sbuf = ctypes.create_string_buffer(blob, len(blob))
        okr = core.retro_unserialize(ctypes.cast(sbuf, ctypes.c_void_p), len(blob))
        print('load_state:', load_state, len(blob), 'bytes ok=', okr)
    # 前 30 帧（跳过初始化）；续跑时状态已被覆盖，直接进入主循环
    for f in range(0 if load_state else 30):
        _input['frame'] = f
        core.retro_run()
    # 逐帧：导 RAM + framebuffer
    saved = []
    for f in range(frames):
        _input['frame'] = f
        core.retro_run()
        if state_at is not None and f == state_at and save_state:
            ssz = core.retro_serialize_size()
            sbuf2 = ctypes.create_string_buffer(ssz)
            oks = core.retro_serialize(ctypes.cast(sbuf2, ctypes.c_void_p), ssz)
            Path(save_state).write_bytes(sbuf2.raw if oks else b'')
            print('save_state @f=%d: %s (%dB, ok=%s)' % (f, save_state, ssz, oks))
        if f % 60 == 0:
            # fceumm mem 映射：id2(RTC2,2048B)=NES 2KB CPU WRAM; id0=存档16KB
            for mid in (2, 0):
                ptr = core.retro_get_memory_data(mid)
                sz = core.retro_get_memory_size(mid)
                if f == 0:
                    emu_log('RAM diag f0 mid=%d ptr=%s sz=%s' % (mid, ptr, sz))
                if ptr and sz:
                    n = min(sz, 2048 if mid == 0 else sz)
                    raw = ctypes.string_at(ptr, n)
                    Path(out_dir + ('/ram_m%d_f%04d.bin' % (mid, f))).write_bytes(raw)
                    saved.append('ram_m%d_f%04d.bin (%dB)' % (mid, f, len(raw)))
                    if mid == 0:
                        break
        if fb['px'] and f % shot_every == 0:
            Path(out_dir + '/fb_f%04d.raw' % f).write_bytes(fb['px'])
            saved.append('fb_f%04d.raw (%dx%d)' % (f, fb['w'], fb['h']))
    print('已导出帧产物数: %d → %s' % (len(saved), out_dir))
    print('[诊断] poll_cb 调用=%d 次, state_cb 查询=%d 次' % (_diag['poll'], _diag['state']))
    _tuples = sorted({(int(p2), int(d2), int(i2), int(j2)) for (p2, d2, i2, j2) in _input.get('tuples', set())})
    print('[诊断] 完整轮询按钮集合: ' + repr(_tuples))
    for s in saved[:10]:
        print('  ' + s)
    return 0

if __name__ == '__main__':
    sys.exit(main())
