"""Local-only API smoke test; uses a disposable pairing/session and never injects input.
Run against an isolated host: LocalDesk__Port=55443, then python scripts/smoke-extended-display.py.
The development certificate is accepted only inside this localhost test process.
"""
import base64
import hashlib
import json
import os
import socket
import ssl
import struct
import urllib.error
import urllib.request

PORT = 55443
CONTEXT = ssl._create_unverified_context()
OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPSHandler(context=CONTEXT))

def request(path, body=None, token=None, expected=200, origin=None):
    headers = {'Content-Type': 'application/json'}
    if origin:
        headers['Origin'] = origin
    if token:
        headers['Authorization'] = 'Bearer ' + token
    req = urllib.request.Request(f'https://localhost:{PORT}' + path,
        data=json.dumps(body).encode() if body is not None else None, headers=headers)
    try:
        response = OPENER.open(req, timeout=10)
    except urllib.error.HTTPError as error:
        response = error
    assert response.status == expected, (path, response.status, expected)
    data = response.read()
    return json.loads(data) if data else None

def exact(connection, count):
    data = b''
    while len(data) < count:
        part = connection.recv(count - len(data))
        if not part:
            raise EOFError('WebSocket closed')
        data += part
    return data

def send(connection, message, opcode=1):
    data = json.dumps(message).encode() if opcode == 1 else b''
    mask = os.urandom(4)
    size = len(data)
    header = bytes([0x80 | opcode, 0x80 | size]) if size < 126 else bytes([0x80 | opcode, 0xfe]) + struct.pack('!H', size)
    connection.sendall(header + mask + bytes(value ^ mask[i % 4] for i, value in enumerate(data)))

def receive(connection):
    header = exact(connection, 2)
    size = header[1] & 127
    if size == 126:
        size = struct.unpack('!H', exact(connection, 2))[0]
    elif size == 127:
        size = struct.unpack('!Q', exact(connection, 8))[0]
    return json.loads(exact(connection, size))

request('/api/pairing/code', origin='http://example.test', expected=403)
request('/api/settings/display-mode', {'mode': 'extend'}, expected=401)
request('/api/settings/profile', {'profile': 'ipad'}, expected=401)
request('/api/settings/display', {'displayIndex': 0}, token='invalid', expected=401)
displays = request('/api/displays')
assert displays and all('left' in display and 'adapterIndex' in display for display in displays)
mode = request('/api/display-mode')
assert mode['mode'] == 'mirror'
code = request('/api/pairing/code')['code']
connection = CONTEXT.wrap_socket(socket.create_connection(('localhost', PORT), timeout=10), server_hostname='localhost')
key = base64.b64encode(os.urandom(16)).decode()
connection.sendall((f'GET /signal HTTP/1.1\r\nHost: localhost:{PORT}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: {key}\r\n\r\n').encode())
header = b''
while not header.endswith(b'\r\n\r\n'):
    header += exact(connection, 1)
assert b'101 Switching Protocols' in header
assert base64.b64encode(hashlib.sha1((key + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').encode()).digest()) in header
try:
    send(connection, {'type': 'pair', 'code': code, 'deviceName': 'LocalDesk isolated smoke test'})
    paired = receive(connection)
    assert paired['type'] == 'paired'
    token = paired['token']
    request('/api/settings/display-mode', {'mode': 'invalid'}, token=token, expected=400)
    request('/api/settings/display', {'displayIndex': 99999}, token=token, expected=400)
    request('/api/settings/profile', {'profile': 'ipad'}, token=token)
    if not mode['driverInstalled']:
        failure = request('/api/settings/display-mode', {'mode': 'extend'}, token=token, expected=409)
        assert 'Install Virtual Display Driver' in failure['error']
        assert request('/api/display-mode')['mode'] == 'mirror'
    request('/api/pairing/revoke', {'token': token})
    request('/api/settings/profile', {'profile': 'ipad'}, token=token, expected=401)
    print('PASS: loopback pairing-origin restriction, authorization, monitor metadata, pairing, invalid mode/display, iPad profile, missing-driver recovery, revocation')
finally:
    connection.close()
