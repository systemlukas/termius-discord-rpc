"""Pretends to be Discord on Linux or a Mac and prints what it is told to show: fake-discord.py SOCKET SECONDS"""
import json, os, socket, struct, sys
path = sys.argv[1]
if os.path.exists(path): os.remove(path)
s = socket.socket(socket.AF_UNIX); s.bind(path); s.listen(); s.settimeout(float(sys.argv[2]))
try:
    c, _ = s.accept(); c.settimeout(float(sys.argv[2]))
    while True:
        head = c.recv(8, socket.MSG_WAITALL)
        if len(head) < 8: print("closed", flush=True); break
        op, n = struct.unpack("<ii", head); body = json.loads(c.recv(n, socket.MSG_WAITALL))
        if op == 0:
            hello = json.dumps({"cmd": "DISPATCH", "evt": "READY", "data": {}}).encode()
            c.sendall(struct.pack("<ii", 1, len(hello)) + hello); print("hello", flush=True)
        else:
            a = body["args"].get("activity") or {}
            print("shows:", a.get("details"), "|", a.get("state"), flush=True)
except TimeoutError: print("end", flush=True)
