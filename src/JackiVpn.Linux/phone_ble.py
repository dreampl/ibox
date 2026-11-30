"""Optional BlueZ ANCS client. stdout is bounded JSON events for the IBOX UI."""
import argparse
import asyncio
import datetime
import json
import struct
import subprocess

SOURCE = '9fbf120d-6301-42d9-8c58-25e699a21dbd'
CONTROL = '69d1d8f3-45e1-49a8-9821-9bbdfdaad9d9'
DATA = '22eac6e9-24d6-4bb5-be44-b36ace7c7bfb'

def emit(kind, **values):
    print(json.dumps(dict(kind=kind, **values), ensure_ascii=False), flush=True)

def devices():
    result = subprocess.run(['bluetoothctl', 'devices', 'Paired'], capture_output=True, text=True, timeout=10, check=True)
    for line in result.stdout.splitlines()[:64]:
        parts = line.split(' ', 2)
        if len(parts) == 3 and parts[0] == 'Device':
            emit('device', id=parts[1], name=parts[2][:100])

def parse(data, uid):
    if len(data) < 5 or len(data) > 8192 or data[0] != 0 or struct.unpack_from('<I', data, 1)[0] != uid:
        return None
    attrs, offset = {}, 5
    while offset + 3 <= len(data):
        attr, length = struct.unpack_from('<BH', data, offset)
        offset += 3
        if length > 4096 or offset + length > len(data):
            return None
        attrs[attr] = data[offset:offset+length].decode('utf-8', errors='replace')
        offset += length
    return attrs if offset == len(data) and all(key in attrs for key in (0, 1, 3)) else None

async def connect(address, include_text=False):
    try:
        from bleak import BleakClient
    except ImportError:
        emit('status', text='Install the optional python3-bleak package to use iPhone Bluetooth.'); return
    queue = asyncio.Queue(maxsize=16)
    response, buffer, current = asyncio.Event(), bytearray(), [None]
    disconnected = asyncio.Event()
    def source(_, value):
        if len(value) == 8 and value[0] <= 1 and not value[1] & 4 and not queue.full():
            queue.put_nowait(struct.unpack_from('<I', value, 4)[0])
    def data(_, value):
        if current[0] is None: return
        buffer.extend(value)
        if len(buffer) > 8192 or parse(buffer, current[0]) is not None: response.set()
    async with BleakClient(address, disconnected_callback=lambda _: disconnected.set()) as client:
        await client.start_notify(DATA, data)
        await client.start_notify(SOURCE, source)
        emit('status', text='iPhone connected. Allow Share System Notifications on the phone.')
        try:
            battery = await client.read_gatt_char('00002a19-0000-1000-8000-00805f9b34fb')
            if battery and battery[0] <= 100: emit('battery', level=battery[0])
        except Exception:
            pass
        while not disconnected.is_set():
            try: uid = await asyncio.wait_for(queue.get(), timeout=2)
            except asyncio.TimeoutError: continue
            current[0] = uid; buffer.clear(); response.clear()
            try:
                await client.write_gatt_char(CONTROL, b'\x00' + struct.pack('<I', uid) + b'\x00\x01\xa0\x00\x03\xf0\x00', response=True)
                await asyncio.wait_for(response.wait(), timeout=6)
                attrs = parse(buffer, uid)
                if attrs:
                    emit('notice', id=str(uid), app=attrs[0][:80], title=attrs[1][:160], text=attrs[3][:240] if include_text else None, at=datetime.datetime.now(datetime.timezone.utc).isoformat())
            except asyncio.TimeoutError:
                emit('status', text='Notification details timed out. Check iPhone notification sharing permission.')
            finally: current[0] = None
        emit('status', text='Phone disconnected. Reconnect from Phone settings.')

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--list', action='store_true')
    parser.add_argument('--connect')
    parser.add_argument('--include-text', action='store_true')
    args = parser.parse_args()
    try:
        if args.list: devices()
        elif args.connect: asyncio.run(connect(args.connect, args.include_text))
    except Exception:
        emit('status', text='Bluetooth unavailable or ANCS not exposed. Pair and trust the iPhone in system settings, unlock it and enable notification sharing, then retry.')
