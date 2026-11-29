"""
Talks to a CyberAxon dock (D3 by default) over its vendor HID interface: the commands documented in docs/protocol.md.
Used to find and verify the protocol of a model before it goes into the app. Close CyberAxon Desk and the RayCue app first.

    pip install hidapi pillow
    python tools/d3tool.py info                         # lists the dock's HID interfaces and report sizes (read-only)
    python tools/d3tool.py listen [seconds]             # prints every report the device sends (touches, swipes, acks)
    python tools/d3tool.py brightness 50                # LIG, 0-100
    python tools/d3tool.py mode screensaver|keys|gif    # MOD '1' / '2' / '3'
    python tools/d3tool.py orientation left|right       # SET 1 / 0 (screen on the left = usual)
    python tools/d3tool.py keytest                      # numbered test icons on keys 1-12 (arrow = top of the image)
    python tools/d3tool.py screensaver picture.jpg 3    # LOG: picture fitted, turned and sent to slot 1-3
    python tools/d3tool.py gif video.mov                # M_V: an MJPEG .mov (240x320) to the GIF screen
    python tools/d3tool.py raw "CRT\\0\\0LIG" 10=80     # any command: text with \\0 escapes, then byte=value pairs
    python tools/d3tool.py unstick                      # STP, screensaver mode, STP: frees a device left mid-transfer

Every command takes --vid/--pid (hex) for another model, e.g. --pid 3003.
Nothing here touches firmware. If the screen freezes, `unstick`, or the dock's button twice off and twice on.
"""
import argparse, io, sys, time

PACKET = 1024


def open_device(vid, pid):
    import hid
    for d in hid.enumerate(vid, pid):
        if d['interface_number'] == 0:
            dev = hid.device()
            dev.open_path(d['path'])
            return dev
    sys.exit(f'No {vid:04x}:{pid:04x} interface 0 found. Is it plugged in and switched on?')


def send(dev, payload: bytes):
    dev.write(b'\0' + bytes(payload).ljust(PACKET, b'\0'))


def cmd(dev, name: bytes, *args: int):
    send(dev, b'CRT\0\0' + name + bytes(args))


def replies(dev, seconds, label=''):
    end = time.time() + seconds
    got = []
    while time.time() < end:
        try:
            r = dev.read(513, 100)
        except OSError:
            print('  device left the bus (restart or switched off)')
            break
        if r:
            b = bytes(r[:16])
            got.append(b)
            print(f'  <- {label} {b.hex(" ")}  kind={b[5:7]!r} a={b[9]:#04x} b={b[10]}')
    return got


def chunks(data):
    for i in range(0, len(data), PACKET):
        yield data[i:i + PACKET]


def fitted_jpeg(path, size=(320, 240)):
    """Crop to fill the screen, turn 90 degrees anticlockwise (as the panel expects), baseline JPEG."""
    from PIL import Image, ImageOps
    im = ImageOps.fit(Image.open(path).convert('RGB'), size)
    out = io.BytesIO()
    im.rotate(90, expand=True).save(out, 'JPEG', quality=88)
    return out.getvalue()


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--vid', default='0600')
    ap.add_argument('--pid', default='3002')
    ap.add_argument('action')
    ap.add_argument('args', nargs='*')
    a = ap.parse_args()
    vid, pid = int(a.vid, 16), int(a.pid, 16)

    if a.action == 'info':
        import hid
        for d in hid.enumerate(vid, pid):
            print(f"interface {d['interface_number']}  usage_page={d['usage_page']:#06x} usage={d['usage']:#06x}  {d['product_string']!r}  {d['path']!r}")
        print('Report sizes: python tools/hid_caps.py VVVV:PPPP')
        return

    dev = open_device(vid, pid)
    cmd(dev, b'CONNECT')
    act, args = a.action, a.args
    if act == 'listen':
        secs = float(args[0]) if args else 60
        print(f'Listening {secs:.0f} s: tap, hold, swipe on the device...')
        last = time.time()
        end = time.time() + secs
        while time.time() < end:
            if time.time() - last > 9:
                cmd(dev, b'CONNECT'); last = time.time()
            replies(dev, 1)
    elif act == 'brightness':
        cmd(dev, b'LIG', 0, 0, int(args[0]))
    elif act == 'mode':
        cmd(dev, b'MOD', 0, 0, {'screensaver': 0x31, 'keys': 0x32, 'gif': 0x33}[args[0]])
    elif act == 'orientation':
        cmd(dev, b'SET', 0, 0, 0, 1 if args[0] == 'left' else 0)
    elif act == 'keytest':
        from PIL import Image, ImageDraw, ImageFont
        try:
            font = ImageFont.truetype('segoeuib.ttf', 30)
        except OSError:
            font = ImageFont.load_default()
        cmd(dev, b'MOD', 0, 0, 0x32)
        cmd(dev, b'CLE', 0, 0, 0, 0xFF)
        for k in range(1, 13):
            im = Image.new('RGB', (64, 64)); d = ImageDraw.Draw(im)
            d.rounded_rectangle((2, 2, 61, 61), 10, fill=(20, 60, 140))
            d.polygon([(32, 4), (24, 16), (40, 16)], fill=(255, 220, 0))
            d.text((32, 40), str(k), font=font, fill='white', anchor='mm')
            buf = io.BytesIO(); im.rotate(90, expand=True).save(buf, 'JPEG', quality=92); img = buf.getvalue()
            cmd(dev, b'BAT', *len(img).to_bytes(4, 'big'), k)
            for c in chunks(img): send(dev, c)
        cmd(dev, b'STP')
        print('Keys 1-12 numbered; the yellow arrow must point up, numbers left to right, top to bottom.')
    elif act == 'screensaver':
        img, slot = fitted_jpeg(args[0]), int(args[1])
        cmd(dev, b'MOD', 0, 0, 0x31); time.sleep(0.5)
        cmd(dev, b'LOG', *len(img).to_bytes(4, 'big'), slot)
        time.sleep(3)                       # the device prepares the slot; data sent at once is lost
        for c in chunks(img): send(dev, c)
        t = time.time()
        ok = any(r[5:7] == b'OK' and r[9] == 0 for r in replies(dev, 10, 'data'))
        time.sleep(max(0, 8 - (time.time() - t)))   # still storing after the ack: STP too early corrupts the slot
        cmd(dev, b'STP')
        print('acknowledged' if ok else 'NO acknowledgement')
    elif act == 'gif':
        mov = open(args[0], 'rb').read()
        cmd(dev, b'MOD', 0, 0, 0x33); time.sleep(0.5)
        send(dev, b'M_V\xaa'); replies(dev, 2, 'start')
        send(dev, b'M_V\0' + len(mov).to_bytes(8, 'big'))
        ready = replies(dev, 3, 'length')
        window = ready[0][13] if ready and ready[0][13] else 8
        parts = list(chunks(mov))
        for i in range(0, len(parts), window):
            for c in parts[i:i + window]: send(dev, c)
            if any(r[5:7] == b'OK' and r[9] == 0 for r in replies(dev, 2)): break
        else:
            replies(dev, 60, 'end')
        cmd(dev, b'STP')
        print('sent; the device restarts on the new GIF')
    elif act == 'raw':
        head = args[0].encode().decode('unicode_escape').encode('latin-1')
        p = bytearray(PACKET); p[:len(head)] = head
        for pair in args[1:]:
            i, v = pair.split('='); p[int(i, 0)] = int(v, 0)
        send(dev, p); replies(dev, 2, 'raw')
    elif act == 'unstick':
        cmd(dev, b'STP'); cmd(dev, b'MOD', 0, 0, 0x31); cmd(dev, b'STP')
    else:
        sys.exit(f'Unknown action {act}')
    dev.close()


if __name__ == '__main__':
    main()
