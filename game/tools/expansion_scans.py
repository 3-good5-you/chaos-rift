"""Download the HD scans (813x1185, YGOPRODeck) for every card in game/tools/expansion_waves.json.

    python game/tools/expansion_scans.py            # all waves
    python game/tools/expansion_scans.py 1 2        # only these wave numbers

Saves to game/expansion_scans/<passcode>.jpg (outside the Godot project so it isn't imported; git-ignored).
Cards without a passcode are looked up by name and saved as name-<slug>.jpg. Already-downloaded files are skipped,
so it can be re-run. Failures are listed at the end and written to game/expansion_scans/failed.txt.
"""
import json, os, re, sys, time, urllib.parse, urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
OUT = os.path.join(ROOT, 'expansion_scans')
UA = {'User-Agent': 'chaos-rift-scan-fetch'}


def get(url):
    for wait in (0, 2, 5, 15):
        time.sleep(wait or 0.1)   # YGOPRODeck allows 20 req/s; stay far under it
        try:
            return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60).read()
        except urllib.error.HTTPError as e:
            if e.code == 404: raise
        except OSError:
            pass
    raise OSError('gave up: ' + url)


def main():
    waves = json.load(open(os.path.join(ROOT, 'tools', 'expansion_waves.json'), encoding='utf-8'))['waves']
    pick = {int(a) for a in sys.argv[1:]}
    os.makedirs(OUT, exist_ok=True)
    failed, done = [], 0
    for i, w in enumerate(waves, 1):
        if pick and i not in pick: continue
        for c in w['cards']:
            pid = c['passcode']
            name = f"{pid}.jpg" if pid else 'name-' + re.sub(r'[^a-z0-9]+', '-', c['name'].lower()).strip('-') + '.jpg'
            path = os.path.join(OUT, name)
            if os.path.exists(path): continue
            try:
                if not pid:
                    info = json.loads(get('https://db.ygoprodeck.com/api/v7/cardinfo.php?name=' + urllib.parse.quote(c['name'])))
                    pid = info['data'][0]['card_images'][0]['id']
                data = get(f'https://images.ygoprodeck.com/images/cards/{pid}.jpg')
                if data[:2] != b'\xff\xd8': raise OSError('not a JPEG (blocked or error page?)')
                open(path, 'wb').write(data)
                done += 1
            except Exception as e:
                failed.append(f"wave {i} {w['set']}: {c['name']} ({c['passcode']}): {e}")
        print(f"wave {i:2} {w['set']}: ok")
    open(os.path.join(OUT, 'failed.txt'), 'w', encoding='utf-8').write('\n'.join(failed))
    print(f'downloaded {done}, failed {len(failed)}')
    for f in failed: print('  ' + f)


if __name__ == '__main__':
    main()
