# -*- coding: utf-8 -*-
"""live_cmd: libretro_live_client 的免引号包装。
用法: python live_cmd.py <cmd> [key:value ...]
示例: python live_cmd.py shot
      python live_cmd.py keys buttons:RIGHT hold:2 repeat:6 gap:12
      python live_cmd.py run frames:120
      python live_cmd.py keys buttons:A hold:8
"""
import socket, struct, sys, json

port = 62117
args = sys.argv[1:]
cmd = args[0]
req = {"cmd": cmd}
for a in args[1:]:
    if ':' in a:
        k, v = a.split(':', 1)
        if k == 'buttons':
            req[k] = v.split(',')
        else:
            try:
                req[k] = int(v)
            except ValueError:
                req[k] = v
req_json = json.dumps(req)
s = socket.create_connection(('127.0.0.1', port), timeout=120)
s.sendall(struct.pack('>I', len(req_json.encode('utf-8'))) + req_json.encode('utf-8'))
hdr = b''
while len(hdr) < 4:
    hdr += s.recv(4 - len(hdr))
(n,) = struct.unpack('>I', hdr)
payload = b''
while len(payload) < n:
    payload += s.recv(n - len(payload))
s.close()
sys.stdout.write(payload.decode('utf-8'))
