"""List a Godot 4 .pck's files (path, size): python game/tools/pck_list.py <file.pck> [--sum]
--sum: totals per top folder instead. Used to check what the Android packs carry (android_apk.ps1)."""
import collections, struct, sys


def files(path):
    with open(path, "rb") as f:
        if f.read(4) != b"GDPC": sys.exit("not a pck: " + path)
        fmt, _maj, _min, _pat, flags, base = struct.unpack("<IIIIIQ", f.read(28))
        if flags & 1: sys.exit("encrypted directory")
        if fmt >= 3: f.seek(struct.unpack("<Q", f.read(8))[0])
        else: f.read(64)
        for _ in range(struct.unpack("<I", f.read(4))[0]):
            name = f.read(struct.unpack("<I", f.read(4))[0]).rstrip(b"\0").decode()
            _off, size = struct.unpack("<QQ", f.read(16))
            f.read(16 + 4)   # md5, flags
            yield name, size


if __name__ == "__main__":
    out = list(files(sys.argv[1]))
    if "--sum" in sys.argv:
        s = collections.Counter()
        for n, z in out: s["/".join(n.replace("res://", "").split("/")[:2])] += z
        for k, v in s.most_common(): print(f"{v >> 20:6} MB  {k}")
        print(len(out), "files")
    else:
        for n, z in out: print(z, n)
