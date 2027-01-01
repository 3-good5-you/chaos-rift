"""Shrink an Android content .pck for download (2026-12-12): python game/tools/pck_shrink.py <in.pck> <out.pck>
  cards/hd|small/*.jpg   -> the same path as .webp (quality 80; CardArt prefers a .webp when there is one)
  imported .mp3str       -> the MP3 inside re-encoded at 96 kbps (ffmpeg), only when it is above that
  .godot/mono/*          -> dropped (the APK carries the code; the pack's copies are never loaded)
Everything else is copied as is. Needs Pillow and ffmpeg (libmp3lame). Also used on an art patch (patch-content.pck)
so a changed card's .webp overrides the shipped one."""
import concurrent.futures as cf, hashlib, io, re, struct, subprocess, sys

WEBP_Q, MP3_KBPS, ALIGN = 80, 96, 32
CARD = re.compile(r"^(res://)?cards/(hd|small)/[^/]+\.jpg$")


def read_dir(path):
    with open(path, "rb") as f:
        head = f.read(112)
        if head[:4] != b"GDPC": sys.exit("not a pck: " + path)
        fmt, _a, _b, _c, flags, base, diroff = struct.unpack_from("<IIIIIQQ", head, 4)
        if fmt < 3 or flags & 1 or not flags & 2: sys.exit(f"unsupported pck (format {fmt}, flags {flags})")
        f.seek(diroff)
        out = []
        for _ in range(struct.unpack("<I", f.read(4))[0]):
            name = f.read(struct.unpack("<I", f.read(4))[0]).rstrip(b"\0").decode()
            off, size = struct.unpack("<QQ", f.read(16))
            md5, fl = f.read(16), struct.unpack("<I", f.read(4))[0]
            out.append([name, base + off, size, md5, fl])
        return head, base, out


def blob(path, off, size):
    with open(path, "rb") as f:
        f.seek(off)
        return f.read(size)


def webp(path, off, size):
    from PIL import Image
    b = io.BytesIO()
    Image.open(io.BytesIO(blob(path, off, size))).convert("RGB").save(b, "WEBP", quality=WEBP_Q, method=4)
    return b.getvalue()


def mp3str(path, off, size):
    """AudioStreamMP3 binary resource: its `data` is a PackedByteArray (variant 31): u32 length, bytes, pad to 4."""
    d = blob(path, off, size)
    i = d.index(b"AudioStreamMP3\0", 0x100)   # the resource's own class name (the first is the header's)
    j = d.index(struct.pack("<I", 31), i)     # data's type, after the property count and name index
    n = struct.unpack_from("<I", d, j + 4)[0]
    old = d[j + 8:j + 8 + n]
    kbps = bitrate(old)
    if kbps and kbps <= MP3_KBPS: return d
    new = mp3(old)
    pad = lambda k: (4 - k % 4) % 4
    tail = d[j + 8 + n + pad(n):]
    return d[:j + 4] + struct.pack("<I", len(new)) + new + b"\0" * pad(len(new)) + tail


def mp3(data):
    """An .mp3 file's bytes at MP3_KBPS."""
    return subprocess.run(["ffmpeg", "-v", "error", "-i", "pipe:0", "-map_metadata", "-1", "-c:a", "libmp3lame",
                          "-b:a", f"{MP3_KBPS}k", "-f", "mp3", "pipe:1"], input=data, capture_output=True, check=True).stdout


def bitrate(mp3):
    """kbps of the first MPEG-1 Layer III frame header, or 0 if none found."""
    rates = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320]
    k = mp3.find(b"\xff\xfb")
    return rates[mp3[k + 2] >> 4] if k >= 0 and (mp3[k + 2] >> 4) < 15 else 0


def job(name):
    if CARD.match(name): return webp, name[:-4] + ".webp"
    if name.endswith(".mp3str"): return mp3str, name
    return None, name


def main(src, dst):
    head, base, ents = read_dir(src)
    ents = [e for e in ents if ".godot/mono/" not in e[0]]
    with cf.ProcessPoolExecutor() as pool:
        futs = {}
        for e in ents:
            fn, _ = job(e[0])
            if fn and e[2]: futs[e[0]] = pool.submit(fn, src, e[1], e[2])   # size 0 = a patch's removal: rename only
        with open(dst, "wb") as out:
            out.write(head[:base] if base <= len(head) else head + b"\0" * (base - len(head)))
            rows = []
            for name, off, size, md5, fl in ents:
                data = futs[name].result() if name in futs else blob(src, off, size)
                newname = job(name)[1]
                if name in futs: md5 = hashlib.md5(data).digest()
                out.write(b"\0" * ((ALIGN - (out.tell() - base) % ALIGN) % ALIGN))
                rows.append((newname, out.tell() - base, len(data), md5, fl))
                out.write(data)
            out.write(b"\0" * ((ALIGN - out.tell() % ALIGN) % ALIGN))
            diroff = out.tell()
            out.write(struct.pack("<I", len(rows)))
            for name, off, size, md5, fl in rows:
                p = name.encode()
                p += b"\0" * ((4 - len(p) % 4) % 4)
                out.write(struct.pack("<I", len(p)) + p + struct.pack("<QQ", off, size) + md5 + struct.pack("<I", fl))
            out.seek(32)
            out.write(struct.pack("<Q", diroff))
    print(f"{src}: {len(futs)} files re-encoded -> {dst}")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
