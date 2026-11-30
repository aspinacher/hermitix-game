# -*- coding: utf-8 -*-
"""libretro_live 客户端：python libretro_live_client.py [--port 62117] '<json 指令>'
示例:
  python libretro_live_client.py {"cmd":"shot"}
  python libretro_live_client.py {"cmd":"keys","buttons":["A"],"hold":8}
  python libretro_live_client.py {"cmd":"keys","buttons":["RIGHT"],"hold":2,"repeat":6,"gap":12}
  python libretro_live_client.py {"cmd":"auto","every":30}
"""
import socket, struct, sys, json

port = 62117
args = sys.argv[1:]
if args and args[0] == '--port':
    port = int(args[1]); args = args[2:]
req = json.loads(args[0]) if args else {"cmd": "shot"}
s = socket.create_connection(('127.0.0.1', port), timeout=60)
raw = json.dumps(req).encode('utf-8')
s.sendall(struct.pack('>I', len(raw)) + raw)
hdr = b''
while len(hdr) < 4:
    hdr += s.recv(4 - len(hdr))
(n,) = struct.unpack('>I', hdr)
payload = b''
while len(payload) < n:
    payload += s.recv(n - len(payload))
s.close()
sys.stdout.write(payload.decode('utf-8'))
