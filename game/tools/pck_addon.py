"""The Android add-on pack: only what a phone that already has an earlier content pack is missing.
  python game/tools/pck_addon.py <content-full.pck> <pack the phones have.pck> <addon.pck>
<content-full.pck> is today's "Android Content" export; the other is the SHIPPED pack (android-content-<n>). The add-on
holds the files that are new or changed, cards as .webp and music at 96 kbps like pck_shrink.py. The game mounts it over
the old pack (Updater.LoadPatch). Files the game no longer has stay in the phone's old pack, unused.
Left out too: pictures that are only compressed differently now (content pack 3 holds them lossless): the phone's copy is
pixel for pixel the project's source file."""
import concurrent.futures as cf, functools, glob, hashlib, io, os, re, struct, sys
import pck_shrink
from pck_shrink import ALIGN, blob, job, read_dir

CACHE = r"D:\Yu-Gi-Oh Extras\small-cache"   # package.py's: a card's .webp under its .jpg's md5
# the project's own files, in every Android pack: the APK's are the ones used
JUNK = re.compile(r"^(res://)?(\.godot/(mono/|uid_cache\.bin|global_script_class_cache\.cfg|extension_list\.cfg)|project\.binary|ui/)")
PROJ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Godot")


@functools.lru_cache(None)
def sources():
    """Imported picture (.ctex path) -> its source file in the project."""
    out = {}
    for p in glob.glob(os.path.join(PROJ, "assets", "**", "*.import"), recursive=True):
        with open(p, encoding="utf-8") as f: m = re.search(r'^path="res://(.+\.ctex)"', f.read(), re.M)
        if m: out[m[1]] = p[:-7]
    return out


def unchanged(name, old):
    """`old`, the phone's .ctex (GST2, a PNG or WebP inside), shows exactly what the source file does today."""
    from PIL import Image, ImageChops
    src = sources().get(name.replace("res://", ""))
    at = [i for i in (old.find(b"RIFF", 0, 128), old.find(b"\x89PNG", 0, 128)) if i >= 0]
    if not src or not at: return False
    a, b = Image.open(io.BytesIO(old[min(at):])).convert("RGBA"), Image.open(src).convert("RGBA")
    if a.size != b.size or a.getchannel("A").tobytes() != b.getchannel("A").tobytes(): return False
    black = Image.new("RGBA", a.size, (0, 0, 0, 255))   # the colour under clear pixels is the importer's own
    return not ImageChops.difference(Image.alpha_composite(black, a).convert("RGB"), Image.alpha_composite(black, b).convert("RGB")).getbbox()


def make(src, ent, base, old):
    """(name, data, reason) of one file for the add-on; data None = the phone's copy will do."""
    name, off, size, md5, _ = ent
    fn, new = job(name)
    if old and old[3] == md5: return new, None, "same"
    if fn is pck_shrink.webp:
        hit = os.path.join(CACHE, f"{md5.hex()}-{pck_shrink.WEBP_Q}.webp")
        if os.path.exists(hit): data = open(hit, "rb").read()
        else:
            data = fn(src, off, size)
            os.makedirs(CACHE, exist_ok=True)
            with open(f"{hit}.{os.getpid()}", "wb") as f: f.write(data)
            os.replace(f"{hit}.{os.getpid()}", hit)
    else: data = fn(src, off, size) if fn else blob(src, off, size)
    if not old: return new, data, "new"
    if hashlib.md5(data).digest() == old[3]: return new, None, "same"
    if name.endswith(".ctex") and unchanged(name, blob(base, old[1], old[2])): return new, None, "recompressed"
    return new, data, "changed"


def write(path, head, rows):
    """A pack of (name, data) in `head`'s format."""
    base = struct.unpack_from("<Q", head, 24)[0]
    with open(path, "wb") as out:
        out.write(head[:base] + b"\0" * (base - len(head)))
        dirs = []
        for name, data in rows:
            out.write(b"\0" * (-(out.tell() - base) % ALIGN))
            dirs.append((name, out.tell() - base, len(data), hashlib.md5(data).digest()))
            out.write(data)
        out.write(b"\0" * (-out.tell() % ALIGN))
        at = out.tell()
        out.write(struct.pack("<I", len(dirs)))
        for name, off, size, md5 in dirs:
            p = name.encode()
            p += b"\0" * (-len(p) % 4)
            out.write(struct.pack("<I", len(p)) + p + struct.pack("<QQ", off, size) + md5 + struct.pack("<I", 0))
        out.seek(32)
        out.write(struct.pack("<Q", at))


def check(full, base, addon):
    """Old pack + add-on must give every file of today's game: none missing, unchanged ones really unchanged."""
    have = {e[0]: e for e in read_dir(base)[2]}
    add = {e[0]: e for e in read_dir(addon)[2]}
    for e in add.values():
        if hashlib.md5(blob(addon, e[1], e[2])).digest() != e[3]: sys.exit(f"broken in the add-on: {e[0]}")
    want = [job(e[0])[1] for e in read_dir(full)[2] if not JUNK.match(e[0]) and e[2]]
    gone = [n for n in want if n not in have and n not in add]
    if gone: sys.exit(f"{len(gone)} files in neither pack: {gone[:5]}")
    return len(want)


def main(full, base, out):
    head, _, ents = read_dir(full)
    have = {e[0]: e for e in read_dir(base)[2]}
    ents = [e for e in ents if not JUNK.match(e[0]) and e[2]]
    rows, tally = [], {}
    with cf.ProcessPoolExecutor(max(1, (os.cpu_count() or 2) - 2)) as pool:
        for (name, data, why), e in zip(pool.map(make, *zip(*((full, e, base, have.get(job(e[0])[1])) for e in ents)), chunksize=8), ents):
            n, b = tally.get(why, (0, 0))
            tally[why] = (n + 1, b + (len(data) if data is not None else e[2]))
            if data is not None: rows.append((name, data))
    write(out, head, rows)
    n = check(full, base, out)
    for why, (k, b) in sorted(tally.items()): print(f"{why:13}{k:6} files {b / 1048576:8.1f} MB")
    print(f"{out}: {len(rows)} files, {os.path.getsize(out) / 1048576:.1f} MB; with the old pack: all {n} files there")


if __name__ == "__main__":
    main(*sys.argv[1:4])
