"""
Turns a USB capture (tools/capture.ps1) into the dock's conversation: every CRT command with its arguments, every
reply and touch, and the images and videos carried by BAT / LOG / M_V saved as files.

    python tools/decode_capture.py capture.pcap [--vid 0600 --pid 3002] [--out decoded]

Needs Wireshark's tshark (C:\\Program Files\\Wireshark\\tshark.exe or on PATH). The dock is found by its USB descriptor,
on every address it had during the capture (it gets a new one each time its screen restarts).
"""
import argparse, os, shutil, struct, subprocess, sys

TSHARK = shutil.which('tshark') or r'C:\Program Files\Wireshark\tshark.exe'


def tshark(pcap, filt, fields):
    args = [TSHARK, '-r', pcap, '-Y', filt, '-T', 'fields'] + sum((['-e', f] for f in fields), [])
    out = subprocess.run(args, capture_output=True, text=True, check=True).stdout
    return [line.split('\t') for line in out.splitlines() if line]


def jpeg_size(b):
    i = 2
    while i < len(b) - 9:
        if b[i] != 0xFF: i += 1; continue
        if b[i + 1] in (0xC0, 0xC1, 0xC2):
            h, w = struct.unpack('>HH', b[i + 5:i + 9]); return f'{w}x{h}'
        i += 2 + struct.unpack('>H', b[i + 2:i + 4])[0]
    return '?'


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('pcap')
    ap.add_argument('--vid', default='0600')
    ap.add_argument('--pid', default='3002')
    ap.add_argument('--out', default='decoded')
    ap.add_argument('--addr', action='append', help='USB address of the dock, when its descriptor is not in the capture')
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)

    addrs = a.addr or sorted({r[0] for r in tshark(a.pcap, f'usb.idVendor == 0x{a.vid} && usb.idProduct == 0x{a.pid}', ['usb.device_address'])})
    if not addrs:
        print('The dock\'s descriptor is not in the capture (it was not re-plugged while recording).')
        print('Pass the address shown by tools/capture.ps1 -List instead, e.g. --addr 22.')
        sys.exit(1)
    filt = ' || '.join(f'usb.device_address == {x}' for x in addrs)
    rows = tshark(a.pcap, f'({filt}) && usb.data_len > 0', ['frame.time_relative', 'usb.src', 'usb.endpoint_address', 'usb.capdata', 'usbhid.data'])
    print(f'dock addresses {addrs}, {len(rows)} data packets')

    pending = None  # (kind, size, arg, buffer, time)
    count = 0
    for t, src, ep, *data in rows:
        hexs = next((d for d in data if d), '').replace(':', '')
        if not hexs: continue
        b = bytes.fromhex(hexs); t = float(t)
        if src != 'host':
            if b.startswith(b'ACK'):
                print(f'{t:8.2f}  <- {b[5:7].decode("latin-1")} a={b[9]:#04x} b={b[10]}  {b[:16].hex(" ")}')
            continue
        if pending:
            kind, size, arg, buf, t0 = pending
            buf += b
            if len(buf) >= size:
                count += 1
                ext = 'mov' if kind == 'M_V' else 'jpg'
                name = os.path.join(a.out, f'{count:03d}_{kind}_{arg}.{ext}')
                open(name, 'wb').write(bytes(buf[:size]))
                extra = jpeg_size(buf) if ext == 'jpg' else ''
                print(f'{t0:8.2f}  {kind} payload {size} bytes {extra} -> {name}')
                pending = None
            continue
        if b.startswith(b'CRT\0\0'):
            name = b[5:8].decode('latin-1')
            if b[5:12] == b'CONNECT': continue  # keep-alive every 10 s
            if name in ('BAT', 'LOG'):
                pending = (name, int.from_bytes(b[8:12], 'big'), b[12], bytearray(), t)
            print(f'{t:8.2f}  {name:4} args {b[8:24].hex(" ")}')
        elif b.startswith(b'M_V'):
            if b[3] == 0xAA:
                print(f'{t:8.2f}  M_V start')
            else:
                size = int.from_bytes(b[4:12], 'big')
                print(f'{t:8.2f}  M_V length {size}')
                pending = ('M_V', size, 'gif', bytearray(), t)
        else:
            print(f'{t:8.2f}  raw {b[:16].hex(" ")}')


if __name__ == '__main__':
    main()
