"""
Read-only check: has RayCue or Mirabox published firmware (or an app update) for the CyberAxon D3 or D5?

    python tools/check_firmware.py

It reads the three small version lists the official app reads (addresses from docs/protocol.md, "Firmware and the
official software") and prints what they name. It never downloads a firmware image, never opens the device and never
runs FirmwareUpgradeTool.exe: if something shows up, follow "If a D3 firmware is ever published" in docs/protocol.md.
Standard library only.
"""
import json
import urllib.error
import urllib.request

LISTS = {
    'RayCue firmware list': 'https://cdn1.key123.vip/Custom/RayCue/firmware/firmware-version-check.json',
    'RayCue app updates': 'https://cdn1.key123.vip/Custom/RayCue/version/app-version-check-Windows.json',
    'Mirabox generic firmware list': 'https://cdn1.key123.vip/StreamDock/firmware/firmware-version-check.json',
}


def fetch(url):
    req = urllib.request.Request(url, headers={'User-Agent': 'firmware-list-check'})
    try:
        with urllib.request.urlopen(req, timeout=15) as r:
            return r.status, r.read(256 * 1024)  # these lists are a few hundred bytes
    except urllib.error.HTTPError as e:
        return e.code, b''
    except (urllib.error.URLError, TimeoutError) as e:
        return f'unreachable ({e})', b''


def main():
    found = False
    for name, url in LISTS.items():
        status, body = fetch(url)
        print(f'{name}: {status}')
        if status != 200:
            continue
        if name.startswith('RayCue'):
            found = True  # RayCue's own lists did not exist (404): any answer at all is news
        text = body.decode('utf-8', 'replace')
        try:
            data = json.loads(text)
        except json.JSONDecodeError:
            print('  (not JSON)', text[:200])
            continue
        models = data.get('CurrentVersion', data) if isinstance(data, dict) else data
        if not isinstance(models, dict):
            print('  ', json.dumps(models, ensure_ascii=False)[:300])
            continue
        for model, info in models.items():
            ours = any(w in model.lower() for w in ('cyberaxon', 'raycue')) or model.lower() in ('d3', 'd5')
            found |= ours
            print(f'  {"!!! " if ours else ""}{model}: {json.dumps(info, ensure_ascii=False)[:200]}')
    print()
    print('Something for RayCue / the CyberAxon is listed: do NOT flash it; follow docs/protocol.md.' if found
          else 'Nothing for the CyberAxon D3 or D5 is published.')


if __name__ == '__main__':
    main()
